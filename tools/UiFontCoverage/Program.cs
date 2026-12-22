using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: UiFontCoverage <spritefont> <source directory or file> ... [--update]");
    return 2;
}

var fontPath = Path.GetFullPath(args[0]);
var uses = new SortedDictionary<Rune, (string File, int Line)>();
var parseOptions = new CSharpParseOptions(LanguageVersion.Preview);
foreach (var root in args.Skip(1).Where(arg => arg != "--update"))
{
    var source = Path.GetFullPath(root);
    IEnumerable<string> paths = File.Exists(source) ? [source] : EnumerateSources(source);
    foreach (var path in paths)
    {
        if (Path.GetExtension(path) == ".cs")
        {
            var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(path), parseOptions, path);
            Collect(tree.GetRoot(), path, 0);
        }
        else
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            CollectJson(document.RootElement, path);
        }
    }
}

var font = XDocument.Load(fontPath, LoadOptions.PreserveWhitespace);
var regions = font.Descendants("CharacterRegions").Single();
var ranges = regions.Elements("CharacterRegion")
    .Select(region => (Start: region.Element("Start")!.Value.Single(), End: region.Element("End")!.Value.Single()))
    .ToArray();
var missing = uses.Keys.Where(rune => !ranges.Any(range => rune.Value >= range.Start && rune.Value <= range.End)).ToArray();

if (args.Contains("--update"))
{
    var added = missing.Where(rune => rune.IsBmp).ToArray();
    if (added.Length > 0)
    {
        // Append numeric references and preserve existing hand-maintained ranges and formatting.
        var xml = File.ReadAllText(fontPath);
        var newline = xml.Contains("\r\n") ? "\r\n" : "\n";
        const string end = "    </CharacterRegions>";
        var offset = xml.IndexOf(end, StringComparison.Ordinal);
        if (offset < 0)
            throw new InvalidDataException("Cannot locate the closing CharacterRegions tag.");

        var additions = string.Concat(added.Select(rune =>
            $"      <CharacterRegion><Start>&#{rune.Value};</Start><End>&#{rune.Value};</End></CharacterRegion>{newline}"));
        File.WriteAllText(fontPath, xml.Insert(offset, additions));
        Console.WriteLine($"UiFontCoverage: registered {added.Length} characters in {Path.GetFileName(fontPath)}.");
    }

    missing = missing.Where(rune => !rune.IsBmp).ToArray();
}

foreach (var rune in missing)
{
    var (file, line) = uses[rune];
    var detail = rune.IsBmp
        ? $"{Path.GetFileName(fontPath)} is missing '{rune}' (U+{rune.Value:X4})."
        : $"'{rune}' (U+{rune.Value:X4}) cannot be stored in SpriteFont. Use the dynamic text renderer for this text.";
    Console.Error.WriteLine($"{file}({line}): error GOFONT001: {detail}");
}

if (missing.Length != 0)
    return 1;

Console.WriteLine($"UiFontCoverage: checked {uses.Count} characters against {Path.GetFileName(fontPath)}.");
return 0;

void Collect(SyntaxNode node, string path, int lineOffset)
{
    foreach (var token in node.DescendantTokens())
    {
        if ((token.Parent is LiteralExpressionSyntax literal &&
            (literal.IsKind(SyntaxKind.StringLiteralExpression) || literal.IsKind(SyntaxKind.CharacterLiteralExpression))) ||
            token.IsKind(SyntaxKind.InterpolatedStringTextToken))
        {
            AddText(token.ValueText, path, lineOffset + token.GetLocation().GetLineSpan().StartLinePosition.Line + 1);
        }
    }

    // Also check text in inactive preprocessor branches, as Debug and Release can render different messages.
    foreach (var trivia in node.DescendantTrivia().Where(trivia => trivia.IsKind(SyntaxKind.DisabledTextTrivia)))
    {
        var disabledTree = CSharpSyntaxTree.ParseText(trivia.ToFullString(), parseOptions);
        Collect(disabledTree.GetRoot(), path, lineOffset + trivia.GetLocation().GetLineSpan().StartLinePosition.Line);
    }
}

void CollectJson(JsonElement element, string path)
{
    switch (element.ValueKind)
    {
        case JsonValueKind.String:
            AddText(element.GetString()!, path, 1);
            break;
        case JsonValueKind.Array:
            foreach (var item in element.EnumerateArray())
                CollectJson(item, path);
            break;
        case JsonValueKind.Object:
            foreach (var property in element.EnumerateObject())
                CollectJson(property.Value, path);
            break;
    }
}

void AddText(string text, string path, int line)
{
    foreach (var rune in text.EnumerateRunes())
    {
        if (Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator))
            uses.TryAdd(rune, (path, line));
    }
}

static IEnumerable<string> EnumerateSources(string directory)
{
    foreach (var file in Directory.EnumerateFiles(directory, "*.cs").Order(StringComparer.Ordinal))
        yield return file;

    if (Path.GetFileName(directory) == "UniversalForms")
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.Ordinal))
            yield return file;
    }

    foreach (var child in Directory.EnumerateDirectories(directory).Order(StringComparer.Ordinal))
    {
        if (Path.GetFileName(child) is not ("bin" or "obj" or ".git"))
        {
            foreach (var file in EnumerateSources(child))
                yield return file;
        }
    }
}
