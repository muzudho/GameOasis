namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Nodes;
using global::GameOasis.Shared.EngineSwitching;

internal static class EngineSwitchingChecks
{
    public static int Fixture(string label)
    {
        while (Console.ReadLine() is { } command)
        {
            if (command == "usi") Console.WriteLine("id name slot-" + label + "\nusiok");
            else if (command == "isready") Console.WriteLine("readyok");
            else if (command.StartsWith("go ", StringComparison.Ordinal)) Console.WriteLine("bestmove 7g7f");
            else if (command == "name") Console.WriteLine("= slot-" + label + "\n");
            else if (command.StartsWith("known_command ", StringComparison.Ordinal)) Console.WriteLine("= false\n");
            else if (command == "kfw-options") Console.WriteLine("= {\"version\":1,\"options\":[]}\n");
            else if (command == "quit") { Console.WriteLine("=\n"); Console.Out.Flush(); return 0; }
            else Console.WriteLine("=\n");
            Console.Out.Flush();
        }
        return 0;
    }

    public static void Run(string? wrapperDirectory = null)
    {
        var root = Path.Combine(Path.GetTempPath(), "oasis-engine-switching-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Configure(root);
            var diagnostics = new System.Collections.Generic.List<string>();
            var control = new EngineSwitchController(root, diagnostics.Add);
            var request = Path.Combine(root, "request-primary.json");
            Request(root, 2, "next-two");
            var pending = File.ReadAllText(request);
            Use(control.Start(consumeRequest: false), 1);
            Use(control.Start(fixedPrimary: 9), 9);
            Assert(File.ReadAllText(request) == pending && Primary(root) == 1, "preview and fixed slot preserve external request and shared primary");
            Use(control.Start(), 2);
            var receipt = Read(root, "request-primary-result.json");
            Assert(!File.Exists(request) && Primary(root) == 2 && receipt["status"]!.GetValue<string>() == "accepted" && receipt["requestId"]!.GetValue<string>() == "next-two", "external request applied on next launch with matching receipt");
            Assert(Read(root, "engine-switch.json")["extension"]!["keep"]!.GetValue<bool>(), "unknown configuration fields survive primary update");
            var status = Read(root, Path.Combine("engine-status", Environment.ProcessId + ".json"));
            Assert(status["state"]!.GetValue<string>() == "stopped" && status["runningPrimary"]!.GetValue<int>() == 2, "engine status records selected slot and clean stop");
            File.WriteAllText(request, "broken json");
            Use(control.Start(), 2);
            Assert(Read(root, "request-primary-result.json")["status"]!.GetValue<string>() == "rejected", "invalid JSON preserves previous primary");
            Request(root, 10, "invalid-ten");
            Use(control.Start(), 2);
            Assert(Primary(root) == 2 && Read(root, "request-primary-result.json")["status"]!.GetValue<string>() == "rejected", "out of range request rejected");
            Request(root, 8, "missing-eight");
            Use(control.Start(), 2);
            bool rejected = false;
            try { control.Start(fixedPrimary: 8); }
            catch (FileNotFoundException) { rejected = true; }
            Assert(rejected && File.Exists(request) == false && Primary(root) == 2, "missing runtime files fall back only for external requests; fixed selection fails");
            using (var gate = new FileStream(Path.Combine(root, "engine-switch.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                bool locked = false;
                try { control.Start(); } catch (IOException) { locked = true; }
                Assert(locked, "exclusive lock prevents conflicting selection");
            }
            Assert(diagnostics.Count >= 3 && Directory.GetFiles(Path.Combine(root, "switch-requests"), "*.result.json").Length == 4, "request failures have diagnostics and archived receipts");
            if (wrapperDirectory is not null) CheckGtp(root, wrapperDirectory);
            Console.WriteLine("PASS: protocol-neutral engine switching, slots 1/2/9, request receipts, preview/fixed isolation, failure fallback, status and lock");
        }
        finally
        {
            var full = Path.GetFullPath(root);
            if (!full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(full).StartsWith("oasis-engine-switching-", StringComparison.Ordinal)) throw new IOException("Unexpected test directory");
            Directory.Delete(full, recursive: true);
        }
    }

    private static void Use(EngineLaunch engine, int expected)
    {
        using var process = engine.Process;
        try
        {
            Assert(engine.Primary == expected, "selected expected slot");
            process.StandardInput.WriteLine("usi"); process.StandardInput.Flush();
            Assert(Line(process) == "id name slot-" + expected && Line(process) == "usiok", "shared controller supports a USI-speaking child without interpreting its protocol");
            process.StandardInput.WriteLine("quit"); process.StandardInput.Flush();
            if (!process.WaitForExit(10000)) throw new Exception("Fixture did not exit");
            engine.WriteStatus("stopped", process.ExitCode);
        }
        finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); process.WaitForExit(); } }
    }

    public static void RunGtp(string directory)
    {
        var root = Path.Combine(Path.GetTempPath(), "oasis-engine-switching-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try { CheckGtp(root, directory); }
        finally
        {
            var full = Path.GetFullPath(root);
            if (!full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(full).StartsWith("oasis-engine-switching-", StringComparison.Ordinal)) throw new IOException("Unexpected test directory");
            Directory.Delete(full, recursive: true);
        }
    }
    private static void CheckGtp(string root, string directory)
    {
        var wrapper = Path.Combine(root, "wrapper"); Directory.CreateDirectory(wrapper);
        CopyRuntime(directory, wrapper); Configure(wrapper);
        var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, StandardInputEncoding = new System.Text.UTF8Encoding(false), StandardOutputEncoding = new System.Text.UTF8Encoding(false) };
        start.ArgumentList.Add(Path.Combine(wrapper, "KifuwarabeGo2026.Tools.GtpEngineSwitch.dll"));
        using var process = Process.Start(start)!;
        try
        {
            string Exchange(string command)
            {
                process.StandardInput.WriteLine(command); process.StandardInput.Flush();
                var response = Line(process); Assert(Line(process) == "", "GTP response delimiter"); return response;
            }
            var options = JsonNode.Parse(Exchange("kfw-options")[2..])!; Assert(options["options"]![0]!["vars"]!.AsArray().Any(value => value!.GetValue<string>() == "９系"), "GTP wrapper exposes slot option");
            Assert(Exchange("kfw-set-option EngineSlot ９系") == "=", "GTP fixed slot selection");
            Request(wrapper, 2, "keep-pending");
            Assert(Exchange("name") == "= slot-9", "GTP preview forwards to fixed slot");
            Assert(Exchange("clear_board") == "=", "GTP game initialization forwards after shared selection");
            Assert(Exchange("kfw-set-option EngineSlot １系").StartsWith("?", StringComparison.Ordinal), "GTP slot change blocked during game");
            Assert(File.Exists(Path.Combine(wrapper, "request-primary.json")) && Primary(wrapper) == 1, "GTP fixed game preserves external request");
            process.StandardInput.WriteLine("quit"); process.StandardInput.Flush();
            if (!process.WaitForExit(10000) || process.ExitCode != 0) throw new Exception("GTP wrapper did not exit cleanly");
            Console.WriteLine("PASS: OasisGo GTP wrapper option discovery, fixed slot, forwarding and pending request compatibility");
        }
        finally { if (!process.HasExited) { process.Kill(entireProcessTree: true); process.WaitForExit(); } }
    }

    private static void Configure(string root)
    {
        var engines = new JsonArray();
        for (int slot = 1; slot <= 9; slot++)
        {
            var folder = Path.Combine(root, slot + "系");
            if (slot is 1 or 2 or 9) CopyRuntime(AppContext.BaseDirectory, folder);
            engines.Add(new JsonObject { ["path"] = slot + "系/" + FixtureExecutableName, ["arguments"] = new JsonArray("--switch-engine-fixture", slot.ToString()) });
        }
        File.WriteAllText(Path.Combine(root, "engine-switch.json"), new JsonObject { ["primary"] = 1, ["engines"] = engines, ["extension"] = new JsonObject { ["keep"] = true } }.ToJsonString());
    }
    private static string FixtureExecutableName => Path.GetFileNameWithoutExtension(typeof(EngineSwitchingChecks).Assembly.Location) +
        (OperatingSystem.IsWindows() ? ".exe" : "");

    private static void CopyRuntime(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source).Where(file => Path.GetExtension(file) is ".exe" or ".dll" or ".json" || Path.GetFileName(file) == FixtureExecutableName)) File.Copy(file, Path.Combine(destination, Path.GetFileName(file)));
    }
    private static string Line(Process process) => process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(120)).GetAwaiter().GetResult() ?? throw new Exception("Engine output closed");
    private static JsonObject Read(string root, string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(root, name)))!.AsObject();
    private static int Primary(string root) => Read(root, "engine-switch.json")["primary"]!.GetValue<int>();
    private static void Request(string root, int primary, string id) => File.WriteAllText(Path.Combine(root, "request-primary.json"), new JsonObject { ["request-primary"] = primary, ["request-id"] = id }.ToJsonString());
    private static void Assert(bool condition, string message) { if (!condition) throw new Exception(message); }
}
