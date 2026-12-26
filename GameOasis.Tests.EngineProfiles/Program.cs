using System.Diagnostics;
using System.Text.Json;
using GameOasis.Shared.EngineProfiles;
using GameOasis.Shared.EngineSelector;
using GameOasis.Shared.Gui.UniversalForms;
using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;

if (args is ["--fixture", var mode, ..])
{
    if (args.Length > 2) File.WriteAllText(args[2], Environment.ProcessId.ToString());
    if (mode == "stall") { await Task.Delay(Timeout.Infinite); return; }
    while (Console.ReadLine() is { } line)
    {
        if (line == "quit") return;
        if (mode == "long") { Console.Write(new string('x', 70000)); Console.Out.Flush(); continue; }
        if (mode == "gtp") Console.WriteLine("= {\"version\":1,\"options\":[{\"id\":\"Flag\",\"label\":\"Flag\",\"type\":\"check\",\"default\":\"true\"},{\"id\":\"External\",\"label\":\"External\",\"type\":\"string\",\"default\":\"base\",\"value\":\"current\",\"externallyManaged\":true}]}\n");
        else if (mode == "gtp-form") Console.WriteLine("= " + Sample().ToJson() + "\n");
        else
        {
            if (mode == "stderr") Console.Error.Write(new string('e', 200000));
            Console.WriteLine("id name Test engine");
            Console.WriteLine("option name Multi Word Flag type check default false");
            Console.WriteLine("option name Depth type spin default 3 min 1 max 8");
            Console.WriteLine("option name Style type combo default normal var normal var very quiet");
            Console.WriteLine("option name Notes type string default hello world");
            Console.WriteLine("option name Model type filename default <empty>");
            Console.WriteLine("option name Reset type button");
            Console.WriteLine(mode == "uci" ? "uciok" : "usiok");
        }
        Console.Out.Flush();
    }
    return;
}
if (args is ["--engine", var engine])
{
    var definition = await EngineOptionDefinitions.ReadAsync(new(engine, Path.GetDirectoryName(engine), ""));
    Console.WriteLine("PASS real engine: " + definition.Fields.Count + " fields; " + string.Join(", ", definition.Fields.Select(f => f.Id)));
    return;
}

var temporaryBase = Path.GetFullPath(Path.GetTempPath());
var root = Path.Combine(temporaryBase, "oasis-engine-profile-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    foreach (var path in Directory.GetFiles(AppContext.BaseDirectory).Where(p => Path.GetExtension(p) is ".dll" or ".json"))
        File.Copy(path, Path.Combine(root, Path.GetFileName(path)));
    var executable = Path.Combine(root, Path.GetFileName(typeof(EngineProfile).Assembly.Location).Replace("GameOasis.Shared", "GameOasis.Tests.EngineProfiles"));
    var profilePath = Path.Combine(root, EngineProfile.FileName);
    var definitions = Path.Combine(root, "options.oasis.json");
    var marker = Path.Combine(root, "started.txt");
    EngineLaunchConfiguration Launch(string mode) => new(executable, root, "--fixture " + mode + " \"" + marker + "\"");
    void Profile(object value) => File.WriteAllText(profilePath, JsonSerializer.Serialize(value, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }));
    void Stdio(string format, string command, string? definitionFormat = null, int timeout = 3000) =>
        Profile(new { schemaVersion = 1, engineOptions = new { source = "stdio", format, command, definitionFormat, timeoutMilliseconds = timeout } });

    Check(EngineProfile.ReadForExecutable(executable) is null, "missing descriptor preserves legacy compatibility");
    File.WriteAllText(definitions, Sample().ToJson(), new System.Text.UTF8Encoding(true));
    Profile(new { schemaVersion = 1, engineOptions = new { source = "file", format = "universal-forms", path = "options.oasis.json" } });
    var file = await EngineOptionDefinitions.ReadAsync(Launch("usi"));
    Check(file.Fields.Single().Id == "Depth" && !File.Exists(marker), "file definitions read without starting engine, including UTF-8 BOM");
    Profile(new { schemaVersion = 1, engineOptions = new { source = "file", format = "universal-forms", path = "../outside.json" } });
    await Reject<InvalidDataException>(() => EngineOptionDefinitions.ReadAsync(Launch("usi")), "definition traversal rejected");
    Profile(new { schemaVersion = 2, engineOptions = new { source = "file", format = "universal-forms", path = "options.oasis.json" } });
    bool refused = false;
    try
    {
        using var child = EngineLaunchNotifications.Start(new ProcessStartInfo("dotnet", "\"" + executable + "\" --fixture usi \"" + marker + "\"") { UseShellExecute = false, CreateNoWindow = true }, executable);
    }
    catch (InvalidDataException) { refused = true; }
    Check(refused && !File.Exists(marker), "malformed profile blocks normal engine launch before process creation");
    foreach (var format in new[] { "usi", "uci" })
    {
        Stdio(format, format);
        var form = await EngineOptionDefinitions.ReadAsync(Launch(format));
        Check(form.Fields.Count == 6 && form.Field("Multi Word Flag").Type == "boolean" && form.Field("Depth").Minimum == 1 &&
              form.Field("Style").Choices!.Any(c => c.Value == "very quiet") && form.Field("Notes").DefaultValue == "hello world" &&
              form.Field("Model").Type == "file" && form.Field("Reset").Type == "action", format + " declarations adapt to shared typed form");
    }
    Stdio("gtp", "kfw-options", "gtp-options");
    var gtp = await EngineOptionDefinitions.ReadAsync(Launch("gtp"));
    Check(gtp.Field("External").ReadOnly && gtp.Field("External").DefaultValue == "current", "GTP external management remains read-only");
    Stdio("gtp", "get_options", "universal-forms");
    Check((await EngineOptionDefinitions.ReadAsync(Launch("gtp-form"))).Fields.Single().Id == "Depth", "GTP can return a universal form document");
    Stdio("usi", "usi");
    Check((await EngineOptionDefinitions.ReadAsync(Launch("stderr"))).Fields.Count == 6, "stderr is drained without blocking discovery");
    await Reject<InvalidDataException>(() => EngineOptionDefinitions.ReadAsync(Launch("long")), "unterminated long output is bounded");
    Stdio("usi", "usi", timeout: 200);
    await Reject<TimeoutException>(() => EngineOptionDefinitions.ReadAsync(Launch("stall")), "timeout kills a nonresponsive probe");
    int pid = int.Parse(File.ReadAllText(marker));
    bool stopped; try { using var p = Process.GetProcessById(pid); stopped = p.HasExited; } catch (ArgumentException) { stopped = true; }
    Check(stopped, "no probe process survives timeout");
    Stdio("usi", "usi");
    using var cancel = new CancellationTokenSource(200);
    await Reject<OperationCanceledException>(() => EngineOptionDefinitions.ReadAsync(Launch("stall"), cancel.Token), "caller cancellation propagates");
    var editorForm = new FormDefinition(1, "test", Enumerable.Range(0, 8).Select(i => new FormField("field" + i, "Field " + i, i == 0 ? "boolean" : "integer", i == 0 ? "false" : "3", i == 0 ? null : 1, i == 0 ? null : 8, ReadOnly: i == 1)).ToArray());
    var editor = new OptionPresetEditor("TEST", editorForm, new Dictionary<string, string>());
    bool applied = false; editor.ApplyRequested += () => applied = true;
    editor.Click(OptionPresetEditor.Field(0).Value.Center);
    Check(editor.Values()["field0"] == "true", "universal preset editor toggles boolean values");
    editor.SetValues(new Dictionary<string, string> { ["field1"] = "7", ["field2"] = "99" });
    Check(editor.Draft.Values[1] == "3", "read-only values cannot be replaced by an import");
    editor.Click(OptionPresetEditor.ApplyButton.Center);
    Check(!applied && editor.Message.Length > 0, "out-of-range draft cannot be applied");
    editor.SetValues(new Dictionary<string, string> { ["field2"] = "5" });
    editor.Click(OptionPresetEditor.NextButton.Center); Check(editor.Page == 1, "option editor pages past six fields");
    editor.Click(OptionPresetEditor.ApplyButton.Center); Check(applied, "valid preset applies after paging");
    Console.WriteLine("PASS: engine.oasis.json discovery, pre-launch checks, bounded processes, and universal preset editor");
}
finally
{
    var full = Path.GetFullPath(root);
    if (!full.StartsWith(temporaryBase.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar) || !Path.GetFileName(full).StartsWith("oasis-engine-profile-")) throw new IOException("Unexpected test directory.");
    Directory.Delete(full, true);
}

static FormDefinition Sample() => new(1, "test-options", [new("Depth", "Depth", "integer", "3", 1, 8)]);
static void Check(bool condition, string message)
{ if (!condition) throw new Exception(message); Console.WriteLine("PASS: " + message); }
static async Task Reject<T>(Func<Task<FormDefinition>> operation, string message) where T : Exception
{
    try { await operation(); } catch (T) { Console.WriteLine("PASS: " + message); return; }
    throw new Exception("Expected " + typeof(T).Name + ": " + message);
}
