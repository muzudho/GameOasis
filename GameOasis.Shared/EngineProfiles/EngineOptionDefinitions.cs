namespace GameOasis.Shared.EngineProfiles;

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using GameOasis.Shared.EngineSelector;
using GameOasis.Shared.UniversalForms;

/// <summary>Resolves engine-owned definitions into the transport-neutral form contract.</summary>
public static class EngineOptionDefinitions
{
    public static async Task<FormDefinition> ReadAsync(EngineLaunchConfiguration launch, CancellationToken cancellation = default)
    {
        var executable = launch.ResolveExecutable() ?? throw new FileNotFoundException("Engine executable was not found.");
        var profile = EngineProfile.ReadForExecutable(executable)
            ?? throw new FileNotFoundException("Place engine.oasis.json beside the engine to describe its option definitions.");
        var source = profile.EngineOptions;
        if (source.Source == "file")
        {
            cancellation.ThrowIfCancellationRequested();
            var path = EngineProfile.ResolveDefinitionPath(Path.Combine(Path.GetDirectoryName(executable)!, EngineProfile.FileName), source.Path!);
            return ParseForm(EngineProfile.ReadText(path, 1048576));
        }

        var start = new ProcessStartInfo(executable, launch.Arguments)
        {
            WorkingDirectory = launch.GetWorkingDirectory(executable), UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = new UTF8Encoding(false, true),
        };
        if (Path.GetExtension(executable).Equals(".dll", StringComparison.OrdinalIgnoreCase))
        { start.FileName = "dotnet"; start.Arguments = "\"" + executable + "\" " + launch.Arguments; }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var token = deadline.Token;
        using var process = EngineLaunchNotifications.Start(start, executable) ?? throw new IOException("Engine could not be started.");
        deadline.CancelAfter(source.TimeoutMilliseconds);
        var errors = process.StandardError.BaseStream.CopyToAsync(Stream.Null, token);
        try
        {
            await process.StandardInput.WriteLineAsync(source.Command.AsMemory(), token);
            await process.StandardInput.FlushAsync(token);
            var lines = new List<string>();
            var total = 0;
            while (true)
            {
                // Bound output while reading, including an engine that never writes a newline.
                var line = await ReadLine(process.StandardOutput, token);
                if (line is null) throw new IOException("Engine closed output before completing its option definitions.");
                total += line.Length;
                if (total > 1048576 || lines.Count >= 4096) throw new InvalidDataException("Too much engine definition output.");
                if (source.Format == "gtp")
                {
                    if (lines.Count == 0 && line.Length == 0) continue;
                    if (line.Length == 0) break;
                }
                else if (line == (source.Format == "usi" ? "usiok" : "uciok")) break;
                lines.Add(line);
            }
            FormDefinition form;
            if (source.Format == "gtp")
            {
                if (lines.Count == 0 || !lines[0].StartsWith('=')) throw new InvalidDataException("Engine rejected the definition command.");
                var payload = string.Join('\n', new[] { lines[0][1..].TrimStart() }.Concat(lines.Skip(1)));
                form = source.DefinitionFormat == "universal-forms" ? ParseForm(payload) : ParseGtpOptions(payload);
            }
            else form = ParseUsiOptions(lines);
            form.Validate();
            return form;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        { throw new TimeoutException("Engine option discovery timed out."); }
        finally
        {
            try
            {
                if (!process.HasExited)
                {
                    using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                    try
                    {
                        await process.StandardInput.WriteLineAsync("quit".AsMemory(), grace.Token);
                        await process.StandardInput.FlushAsync(grace.Token);
                        await process.WaitForExitAsync(grace.Token);
                    }
                    catch (Exception error) when (error is IOException or OperationCanceledException or InvalidOperationException) { }
                    if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); }
                }
            }
            finally
            {
                deadline.Cancel();
                try { await errors; }
                catch (Exception error) when (error is OperationCanceledException or IOException) { }
            }
        }
    }

    private static async Task<string?> ReadLine(StreamReader reader, CancellationToken token)
    {
        var text = new StringBuilder(); var character = new char[1];
        while (await reader.ReadAsync(character.AsMemory(), token) != 0)
        {
            if (character[0] == '\n') return text.ToString().TrimEnd('\r');
            text.Append(character[0]);
            if (text.Length > 65536) throw new InvalidDataException("Engine definition line is too long.");
        }
        return text.Length == 0 ? null : text.ToString();
    }

    private static FormDefinition ParseForm(string json)
    {
        try { return FormDefinition.Parse(json); }
        catch (Exception error) when (error is JsonException or FormatException)
        { throw new InvalidDataException("Invalid option definition: " + error.Message, error); }
    }

    public static FormDefinition ParseUsiOptions(IEnumerable<string> lines)
    {
        var fields = new List<FormField>();
        foreach (var line in lines.Where(l => l.StartsWith("option ", StringComparison.Ordinal)))
        {
            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            int typeIndex = Array.IndexOf(words, "type", 2);
            if (words.Length < 5 || words[1] != "name" || typeIndex < 3 || typeIndex + 1 >= words.Length)
                throw new InvalidDataException("Malformed option declaration: " + line);
            string name = string.Join(' ', words[2..typeIndex]); var type = words[typeIndex + 1];
            string value = ""; int? min = null, max = null; var choices = new List<FormChoice>();
            for (var i = typeIndex + 2; i < words.Length;)
            {
                var key = words[i++]; int begin = i;
                while (i < words.Length && words[i] is not ("default" or "min" or "max" or "var")) i++;
                var part = string.Join(' ', words[begin..i]);
                if (key == "default") value = part == "<empty>" ? "" : part;
                else if (key == "var") choices.Add(new(part));
                else if (key is "min" or "max" && int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                { if (key == "min") min = number; else max = number; }
                else throw new InvalidDataException("Invalid option attribute: " + line);
            }
            var fieldType = type switch
            { "check" => "boolean", "spin" => "integer", "combo" => "enum", "string" => "string", "filename" => "file", "button" => "action", _ => throw new InvalidDataException("Unknown option type: " + type) };
            if (fieldType == "boolean") value = value.ToLowerInvariant();
            fields.Add(new(name, name, fieldType, value, min, max, choices.Count == 0 ? null : choices, Required: fieldType is "boolean" or "integer" or "enum"));
        }
        var form = new FormDefinition(1, "engine-options", fields);
        try { form.Validate(); }
        catch (FormatException error) { throw new InvalidDataException(error.Message, error); }
        return form;
    }

    private static FormDefinition ParseGtpOptions(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.GetProperty("version").GetInt32() != 1) throw new InvalidDataException("Unsupported GTP option schema.");
        var fields = new List<FormField>();
        foreach (var option in root.GetProperty("options").EnumerateArray())
        {
            string Text(string key, string fallback = "") => option.TryGetProperty(key, out var x) ? x.ValueKind == JsonValueKind.String ? x.GetString()! : x.GetRawText() : fallback;
            int? Number(string key) => option.TryGetProperty(key, out var x) && x.TryGetInt32(out var n) ? n : null;
            string type = Text("type") switch
            { "check" => "boolean", "spin" => "integer", "combo" => "enum", "filename" => "file", "button" => "action", "string" => "string", _ => throw new InvalidDataException("Unknown GTP option type.") };
            var choices = option.TryGetProperty("vars", out var vars) ? vars.EnumerateArray().Select(x => new FormChoice(x.GetString()!)).ToArray() : null;
            bool readOnly = option.TryGetProperty("externallyManaged", out var managed) && managed.GetBoolean();
            string value = readOnly ? Text("value", Text("default")) : Text("default");
            fields.Add(new(Text("id"), Text("label", Text("id")), type, value, Number("min"), Number("max"), choices, readOnly, Required: type is "boolean" or "integer" or "enum"));
        }
        var form = new FormDefinition(1, "engine-options", fields); form.Validate(); return form;
    }
}
