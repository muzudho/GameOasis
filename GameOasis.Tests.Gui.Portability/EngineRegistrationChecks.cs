namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using KifuwarabeGo2026.GameOasis.Application.Storage;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Storage;

internal static class EngineRegistrationChecks
{
    public static void Run(string? externalExecutable = null)
    {
        var marker = Path.Combine(Path.GetTempPath(), "engine-registration-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (!KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.IsIsolated)
            {
                var developmentCatalog = GoEngineCatalog.FindDevelopmentListPath();
                Check(developmentCatalog is not null && developmentCatalog.EndsWith(
                    Path.Combine("OasisGo", "Compatibility", "GameOasis.Gui", "Content", "GtpEngines", "gtp-engine-list.json"),
                    StringComparison.OrdinalIgnoreCase), "Development engine catalog must be discovered inside OasisGo");
            }
            var executable = externalExecutable is null ? Environment.ProcessPath! : Path.GetFullPath(externalExecutable);
            Check(File.Exists(executable), "Engine executable must exist");
            var args = executable.EndsWith("dotnet.exe", StringComparison.OrdinalIgnoreCase)
                ? "\"" + typeof(EngineRegistrationChecks).Assembly.Location + "\" " : "";
            var engine = new GtpEngineProfile { Id = "usi-engine", DisplayName = "Shogi Engine", ExecutablePath = executable,
                Arguments = externalExecutable is null ? args + "--registration-probe-fixture \"" + marker + "\"" : "" };
            var session = new GoAppSession(); session.SetGtpEngineProfiles([engine]);
            session.SetGtpEngineAppCompatibilities([new(GtpEngineAppCompatibilityKind.CheckFailed, "Not GTP")]);
            session.OpenGtpEngineManagementDialog(); session.OpenGtpEngineEditPanel();
            session.OpenGtpEngineGuiOptionsDialog();
            Check(!session.IsGtpEngineGuiOptionsDialogOpen && !File.Exists(marker), "Registration must not launch or negotiate with an executable");
            session.SetGtpEngineEditField(GtpEngineProfileEditField.DisplayName, "Registered USI", 0);
            session.SaveGtpEngineEditDraft(session.GtpEngineEditDraft); session.CloseGtpEngineEditPanel();
            Check(session.GtpEngineProfiles[0].GuiOptions.Count == 0 && !File.Exists(marker), "Saving must not attach Go defaults or execute an engine");
            session.OpenGtpEngineManagementDialog(); session.SelectGtpEngineDialogItem(0); session.OpenGtpEngineDuplicatePanel();
            Check(session.PendingEngineRegistrationCopy is { } copy && copy.SourceId == engine.Id && copy.TargetId == session.GtpEngineEditDraft.Id && copy.TargetId != copy.SourceId,
                "The duplicate editor must identify its source and new registration independently of Go settings.");
            session.CloseGtpEngineEditPanel();
            Check(session.PendingEngineRegistrationCopy is null, "Canceling duplication must clear the copy operation.");
            session.SetEntryProfiles([new EntryProfile { Id = "shogi-entry", Kind = EntryProfileKind.Computer, EngineProfileId = engine.Id }]);
            session.OpenEntryProfileManagementDialog(); Check(session.OpenSelectedPlayerEditPanel(), "Entry editor opens");
            session.OpenPlayerEditGtpEngineSelectionDialog(); session.SelectGtpEngineDialogItem(0);
            Check(session.CanCommitGtpEngineSelection, "Entry registration must allow USI engines without GTP compatibility");
            session.CommitGtpEngineSelectionDialog(); session.OpenEntryEngineOptionsDialog();
            Check(!session.IsGtpEngineGuiOptionsDialogOpen && !File.Exists(marker), "Entry registration must not negotiate engine options");

            var json = GtpEngineCatalogDocumentCodec.Serialize(session.GtpEngineProfiles, Path.GetTempPath());
            using var document = JsonDocument.Parse(json);
            var registration = document.RootElement.GetProperty("engines")[0];
            Check(registration.EnumerateObject().Select(p => p.Name).Order().SequenceEqual(
                new[] { "id", "displayName", "executablePath", "workingDirectory", "arguments" }.Order()), "Stored registration must contain only launch identity");
            Check(!document.RootElement.GetProperty("gtpParticipationDefaults").EnumerateObject().Any(), "A new engine must have no GTP participation defaults");

            var legacy = engine.Clone(); legacy.GuiOptions["Threads"] = "3"; legacy.EnableGtpLog = false;
            legacy.DefaultCgosLoginName = "fixture-login"; legacy.DefaultCgosPlainTextPassword = "fixture-only";
            legacy.InitialPositionProfileId = "gnugo";
            var old = JsonSerializer.Serialize(new { gtpEngines = new[] { legacy } });
            var store = new MemoryStore();
            var neutralPath = Path.Combine(Path.GetTempPath(), "neutral-engines.json");
            var neutral = EngineCatalog<EngineRegistration>.Load(store, neutralPath, EngineRegistrationCatalogFormat.Instance);
            neutral.Save([engine.ToRegistration()]);
            var neutralRestored = EngineCatalog<EngineRegistration>.Load(store, neutralPath, EngineRegistrationCatalogFormat.Instance).Profiles.Single();
            Check(neutralRestored.Id == engine.Id && neutralRestored.Arguments == engine.Arguments && !store.ReadAllText(neutralPath).Contains("gtpParticipationDefaults"),
                "A competition-independent catalog can store and restore generic engine registrations");
            store.WriteAllText(neutralPath, JsonSerializer.Serialize(new
            {
                engines = new[] { new { id = engine.Id, engine.DisplayName, engine.ExecutablePath, pluginOption = 42 } },
                pluginSettings = new { mode = "fixture" },
            }));
            var independent = EngineCatalog<EngineRegistration>.Load(store, neutralPath, EngineRegistrationCatalogFormat.Instance);
            var edited = independent.Registrations.Single();
            edited.DisplayName = "Edited";
            independent.SaveRegistrations([edited]);
            using (var preserved = JsonDocument.Parse(store.ReadAllText(neutralPath)))
            {
                Check(preserved.RootElement.GetProperty("pluginSettings").GetProperty("mode").GetString() == "fixture" &&
                    preserved.RootElement.GetProperty("engines")[0].GetProperty("pluginOption").GetInt32() == 42,
                    "The generic catalog must preserve metadata it does not manage.");
            }
            var unknownLegacyPath = Path.Combine(Path.GetTempPath(), "external-legacy-engines.json");
            store.WriteAllText(unknownLegacyPath, JsonSerializer.Serialize(new
            {
                externalEngines = new[] { new { id = engine.Id, engine.DisplayName, executablePath = engine.ExecutablePath, pluginOption = 3 } },
            }));
            var independentLegacy = EngineCatalog<EngineRegistration>.Load(store, unknownLegacyPath, EngineRegistrationCatalogFormat.Instance);
            Check(independentLegacy.Registrations.Single().Id == engine.Id, "A single legacy registration array can be read without a game-specific parser.");
            independentLegacy.SaveRegistrations(independentLegacy.Registrations);
            using (var preserved = JsonDocument.Parse(store.ReadAllText(unknownLegacyPath)))
                Check(preserved.RootElement.GetProperty("externalEngines")[0].GetProperty("pluginOption").GetInt32() == 3,
                    "The generic writer must retain the legacy array key and unknown item metadata.");

            var path = Path.Combine(Path.GetTempPath(), "engines.json");
            store.WriteAllText(path, old);
            var catalog = GoEngineCatalog.Load(store, path); catalog.Save(catalog.Profiles); catalog.Save(catalog.Profiles);
            var backup = store.ReadAllText(path + ".before-neutral-registration.bak");
            Check(!backup.Contains("fixture-only") && backup.Contains("fixture-login"), "Migration backup must preserve metadata and omit passwords");
            Check(!store.ReadAllText(path).Contains("fixture-only"), "Engine metadata must omit passwords");
            var roundtrip = GoEngineCatalog.Load(store, path).Profiles.Single();
            Check(roundtrip.Id == legacy.Id && roundtrip.Arguments == legacy.Arguments && roundtrip.GuiOptions["Threads"] == "3" &&
                !roundtrip.EnableGtpLog && roundtrip.InitialPositionProfileId == "gnugo" && roundtrip.DefaultCgosPlainTextPassword == "fixture-only",
                "Legacy Go defaults and stable IDs must survive the neutral catalog round trip");
            var identityPath = Path.Combine(Path.GetTempPath(), "targets.json");
            var identity = new ClientIdentityProfile { Id = "fixture-id", LoginName = "fixture-login", LoginPass = "fixture-only" };
            store.WriteAllText(identityPath, JsonSerializer.Serialize(new { Targets = new[] { identity } }));
            var identities = ClientIdentityCatalog.Load(store, identityPath);
            identities.Save(identities.Profiles);
            Check(!store.ReadAllText(identityPath).Contains("fixture-only"), "Identity metadata must omit passwords");
            Check(ClientIdentityCatalog.Load(store, identityPath).Profiles.Single().LoginPass == "fixture-only", "Identity password must survive migration");
            var secretsPath = Path.Combine(Path.GetTempPath(), ".targets.secrets.local.json");
            store.Delete(secretsPath);
            identities = ClientIdentityCatalog.Load(store, identityPath);
            Check(identities.Profiles.Single().LoginPass == "", "Missing sidecar must leave password empty");
            identities.Profiles.Single().LoginPass = "replacement#$\"";
            identities.Save(identities.Profiles);
            Check(ClientIdentityCatalog.Load(store, identityPath).Profiles.Single().LoginPass == "replacement#$\"", "Re-entered password must survive reload");
            Console.WriteLine("PASS: neutral executable registration, no process launch, USI entry selection, legacy settings migration");
        }
        finally { if (File.Exists(marker)) File.Delete(marker); }
    }

    private sealed class MemoryStore : ICatalogDocumentStore
    {
        private readonly Dictionary<string, string> _files = new();
        public bool Exists(string path) => _files.ContainsKey(path);
        public string ReadAllText(string path) => _files[path];
        public void WriteAllText(string path, string content) => _files[path] = content;
        public void Delete(string path) => _files.Remove(path);
    }

    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}
