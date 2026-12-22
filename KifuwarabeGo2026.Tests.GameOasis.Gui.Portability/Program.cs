namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Text.Json;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args is ["--host", CgosDisconnectChecks.FixtureHost, "--port", var port, ..])
            return CgosDisconnectChecks.RunFixture(port);
        if (args is ["--cgos-disconnect"]) { CgosDisconnectChecks.RunAsync().GetAwaiter().GetResult(); return 0; }
        if (args is ["--cgos-disconnect", var disconnectManifest])
        { CgosDisconnectChecks.RunAsync(disconnectManifest).GetAwaiter().GetResult(); return 0; }
        if (args is ["--local-applications"]) { LocalApplicationChecks.Run(); return 0; }
        if (args is ["--modal-windows"])
        {
            var stack = new global::GameOasis.Shared.Gui.ModalWindows.ModalWindowStack();
            var go = new KifuwarabeGo2026.GameOasis.Gui.Application.GoAppSession(stack);
            var engineSelection = KifuwarabeGo2026.GameOasis.Gui.Application.ActiveWindowId.GtpEngineSelection;
            stack.Activate("ApplicationSettings");
            go.ActivateModalWindow(engineSelection);
            stack.Activate("MessageDialog");
            if (stack.Current != "MessageDialog") throw new Exception("The top modal must own input.");
            stack.Deactivate("MessageDialog");
            if (go.ActiveWindowId != engineSelection) throw new Exception("Closing a lobby modal must restore the Go modal.");
            go.DeactivateModalWindow(engineSelection);
            if (stack.Current != "ApplicationSettings") throw new Exception("Closing the Go modal must restore the lobby modal.");
            stack.Activate("ApplicationSettings");
            stack.Deactivate("ApplicationSettings");
            if (stack.Current is not null) throw new Exception("Duplicate activation must not leave stale modals.");
            Console.WriteLine("PASS: shared lobby and play-room modal ordering.");
            return 0;
        }
        if (args is ["--lobby-boundary"]) { PortabilityChecks.VerifyLobbyGuiBoundary(); Console.WriteLine("PASS: independent lobby navigation, catalogs, and geometry."); return 0; }
        if (args is ["--lobby-presentation"]) { PortabilityChecks.VerifyLobbyPresentationBoundary(); Console.WriteLine("PASS: lobby presentation ownership, Go board input and disabled controls."); return 0; }
        if (args is ["--wifi-connection"]) { PortabilityChecks.VerifyCgosWifiCheck(); Console.WriteLine("PASS: shared Wi-Fi and CGOS compatibility."); return 0; }
        if (args is ["--play-space-composition"]) { PortabilityChecks.VerifyGameOasisGuiComposition(); PortabilityChecks.VerifyGameOasisPlayerParticipation(); Console.WriteLine("PASS: registered play-space composition, board operations and local matches."); return 0; }
        if (args is ["--lobby-catalogs"]) { PortabilityChecks.VerifyLobbyParticipationCatalogs(); Console.WriteLine("PASS: independent lobby participation catalogs and protocol confirmation."); return 0; }
        if (args is ["--record-storage"]) { RecordStorageChecks.Run(); return 0; }
        if (args is ["--connector-registration"]) { ConnectorRegistrationChecks.Run(); return 0; }
        if (args is ["--game-oasis-launch", var localAppRequestPath]) return LocalApplicationChecks.Fixture(localAppRequestPath);
        if (args is ["--switch-engine-fixture", var slot]) return EngineSwitchingChecks.Fixture(slot);
        if (args is ["--gtp-engine-switching", var gtpWrapperDirectory]) { EngineSwitchingChecks.RunGtp(gtpWrapperDirectory); return 0; }
        if (args is ["--engine-switching"]) { EngineSwitchingChecks.Run(); return 0; }
        if (args is ["--engine-switching", var wrapperDirectory]) { EngineSwitchingChecks.Run(wrapperDirectory); return 0; }
        if (args is ["--lobby-profile-fixture", var profileDirectory])
        {
            KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Configure(["--data-directory", profileDirectory]);
            Console.WriteLine(JsonSerializer.Serialize(new { pid = Environment.ProcessId, root = KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root }));
            Console.Out.Flush(); _ = Console.ReadLine(); return 0;
        }
        if (args is ["--engine-selector"]) { EngineSelectorChecks.Run(); return 0; }
        if (args is ["--engine-protocol"]) { EngineProtocolChecks.Run().GetAwaiter().GetResult(); return 0; }
        if (args is ["--engine-protocol-fixture", var protocolMarker, var reply]) return EngineProtocolChecks.Fixture(protocolMarker, reply);
        if (args is ["--game-server-selector"]) { GameServerSelectorChecks.Run(); return 0; }
        if (args is ["--common-forms"]) { CommonFormsChecks.Run(); return 0; }
        if (args is ["--universal-forms"]) { UniversalFormsChecks.Run(); return 0; }
        if (args is ["--connector-updates"]) { ConnectorUpdateChecks.Run().GetAwaiter().GetResult(); return 0; }
        if (args is ["--connector-updates-published"]) { ConnectorUpdateChecks.CheckPublished().GetAwaiter().GetResult(); return 0; }
        if (args is ["--remote-sessions"]) { RemoteSessionChecks.Run().GetAwaiter().GetResult(); return 0; }
        if (args is ["--registration-probe-fixture", var marker]) { File.WriteAllText(marker, "unexpected engine launch"); return 0; }
        if (args is ["--tournament-rules"]) { TournamentRuleChecks.Run(); return 0; }
        if (args is ["--connector-busy"]) { ConnectorBusyChecks.Run().GetAwaiter().GetResult(); return 0; }
        if (args is ["--connector-reload"]) { ConnectorReloadChecks.Run(); return 0; }
        if (args is ["--connector-reload", var manifest]) { ConnectorReloadChecks.Run(manifest); return 0; }
        if (args is ["--connector-modules"]) { ConnectorModuleChecks.Run(); return 0; }
        if (args is ["--connector-modules", var cgosManifest]) { ConnectorModuleChecks.Run(cgosManifest); return 0; }
        if (args is ["--engine-registration"]) { EngineRegistrationChecks.Run(); return 0; }
        if (args is ["--engine-registration-executable", var engineExecutable]) { EngineRegistrationChecks.Run(engineExecutable); return 0; }
        if (args is ["--externally-managed-options-fixture", var format])
            return RunExternallyManagedOptionsFixture(format == "modern");
        if (args.Length > 0 && args[0] == "--play-room-child-normal-exit")
        {
            var requestPath = args.Length == 3 && args[1] == "--launch-request" ? args[2] : "";
            var requestId = JsonDocument.Parse(File.ReadAllText(requestPath)).RootElement.GetProperty("requestId").GetString();
            Console.WriteLine(JsonSerializer.Serialize(new { ready = true, code = "ready", message = "test ready", requestId }));
            return 0;
        }
        if (args.Length > 0 && args[0] == "--play-room-child-invalid-ready")
        {
            Console.WriteLine(JsonSerializer.Serialize(new { ready = true, code = "ready", message = "wrong request", requestId = "wrong-request" }));
            return 0;
        }
        if (args.Length > 0 && args[0] == "--play-room-child-no-ready")
        {
            System.Threading.Thread.Sleep(TimeSpan.FromSeconds(5));
            return 0;
        }
        if (args.Length > 0 && args[0] == "--play-room-gtp-test-engine")
            return RunPlayRoomGtpTestEngine();
        if (args.Length > 0 && args[0] == "--play-room-child-fail-before-ready")
        {
            Console.Error.WriteLine("fixture failed before ready");
            return 23;
        }
        if (args.Length > 0 && args[0] == "--play-room-child-fail-after-ready")
        {
            var requestPath = args.Length == 3 && args[1] == "--launch-request" ? args[2] : "";
            var requestId = JsonDocument.Parse(File.ReadAllText(requestPath)).RootElement.GetProperty("requestId").GetString();
            Console.WriteLine(JsonSerializer.Serialize(new { ready = true, code = "ready", message = "test ready", requestId }));
            Console.Out.Flush();
            Console.Error.WriteLine("fixture failed after ready");
            return 24;
        }

        try
        {
            if (args is ["--externally-managed-options"])
            {
                PortabilityChecks.VerifyExternallyManagedEngineOptions();
                Console.WriteLine("PASS externally managed engine options: legacy and modern");
                return 0;
            }
            if (args is ["--optional-audio"])
            {
                var method = typeof(KifuwarabeGo2026.GameOasis.Gui.Game1).GetMethod("TryInitializeOptionalAudio",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
                bool disabled = false;
                object? result = method.Invoke(null, new object[] {
                    (Action)(() => throw new Microsoft.Xna.Framework.Audio.NoAudioHardwareException("No device: regression fixture")),
                    (Action)(() => disabled = true) });
                if (!disabled || result is not false) throw new Exception("Missing audio must continue silently.");
                disabled = false;
                result = method.Invoke(null, new object[] { (Action)(() => {}), (Action)(() => disabled = true) });
                if (disabled || result is not true) throw new Exception("Working audio must remain enabled.");
                try
                {
                    method.Invoke(null, new object[] { (Action)(() => throw new InvalidOperationException("unrelated")), (Action)(() => {}) });
                    throw new Exception("Unrelated initialization error was swallowed.");
                }
                catch (System.Reflection.TargetInvocationException error) when (error.InnerException is InvalidOperationException) { }
                Console.WriteLine("PASS optional audio: no-device fallback, working audio, unrelated errors preserved");
                return 0;
            }
            if (args is ["--engine-option-discovery", var executable])
            {
                PortabilityChecks.VerifyEngineOptionDiscovery(executable);
                Console.WriteLine("PASS common engine option discovery: direct/wrapped schema and fractional setting");
                return 0;
            }
            if (args is ["--engine-slot-options"])
            {
                PortabilityChecks.VerifyEngineSlotOptions();
                Console.WriteLine("PASS engine slot options: lobby dropdown, local launch, registration isolation");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--lobby-portal")
            {
                LobbyPortalChecks.Run();
                ConnectorRegistrationChecks.Run();
                Console.WriteLine("PASS: Lobby portal navigation, pagination and geometry checks.");
                return 0;
            }
            if (args.Length == 1 && args[0] == "--play-room-launch")
            {
                PlayRoomLaunchChecks.Run();
                Console.WriteLine("PASS: Play-room launch checks.");
                return 0;
            }
            EngineSwitchingChecks.Run();
            EngineProtocolChecks.Run().GetAwaiter().GetResult();
            PortabilityChecks.Run();
            LobbyPortalChecks.Run();
                ConnectorRegistrationChecks.Run();
            PlayRoomLaunchChecks.Run();
            FormalAdapterBaselineChecks.Run();
            Console.WriteLine(
                "PASS: Portability checks and GTP, CGOS, SGF pre-migration baseline vectors passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FAIL: {ex.Message}");
            return 1;
        }
    }

    private static int RunExternallyManagedOptionsFixture(bool modern)
    {
        while (Console.ReadLine() is { } command)
        {
            var response = command switch
            {
                "known_command kfw-options" => modern ? "false" : "true",
                "known_command kfw-describe-options" => modern ? "true" : "false",
                "known_command gui_options" => "false",
                "kfw-options" =>
                    """{"version":1,"options":[{"id":"Threads","label":"Threads","type":"spin","default":"1","value":"8","externallyManaged":true},{"id":"UseBook","label":"UseBook","type":"check","default":"false"}]}""",
                "kfw-describe-options play player" =>
                    """{"version":1,"app":"play","role":"player","options":[{"id":"Threads","label":"Threads","type":"integer","default":1,"externallyManaged":true},{"id":"UseBook","label":"UseBook","type":"boolean","default":false}]}""",
                "kfw-get-options play player" =>
                    """{"version":1,"app":"play","role":"player","values":{"Threads":8,"UseBook":true}}""",
                _ => "",
            };
            var attemptsManagedWrite = (command.StartsWith("kfw-set-option ", StringComparison.Ordinal) ||
                command.StartsWith("kfw-patch-options ", StringComparison.Ordinal)) && command.Contains("Threads", StringComparison.Ordinal);
            Console.WriteLine(attemptsManagedWrite ? "? externally managed\n" : $"= {response}\n");
            Console.Out.Flush();
            if (command == "quit") break;
        }
        return 0;
    }

    private static int RunPlayRoomGtpTestEngine()
    {
        string[] setupCommands = ["kfw-begin-position", "kfw-add-black", "kfw-add-white", "kfw-set-to-play", "kfw-commit-position", "kfw-abort-position"];
        while (Console.ReadLine() is { } command)
        {
            if (command == "quit")
            {
                Console.WriteLine("=\n");
                return 0;
            }
            var payload = command switch
            {
                "name" => "Kifuwarabe Test",
                "version" => "1",
                "list_commands" => "\n" + string.Join("\n", setupCommands),
                _ when command.StartsWith("genmove ", StringComparison.Ordinal) => "D4",
                _ when command.StartsWith("known_command ", StringComparison.Ordinal) =>
                    Array.IndexOf(setupCommands, command["known_command ".Length..]) >= 0 ? "true" : "false",
                _ => "",
            };
            Console.WriteLine($"= {payload}\n");
        }
        return 0;
    }
}
