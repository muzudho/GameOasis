namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;
using KifuwarabeGo2026.GameOasis.Storage;

internal static class ConnectorUpdateChecks
{
    public static async Task Run()
    {
        var root = Path.Combine(Path.GetTempPath(), "oasis-connector-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var oldExe = Path.Combine(root, "old.exe"); File.WriteAllText(oldExe, "old-package");
            var previous = ConnectorRegistrationCatalog.BundledCgos with { ExecutablePath = oldExe, UpdateSource = null };
            using var handler = new Fixture(); using var client = new HttpClient(handler);
            var updater = new ConnectorPackageUpdater(client);
            var release = await updater.FindLatestAsync(previous) ?? throw new Exception("Expected update");
            Require(release.Version == "1.1.0", "skip preview, draft, unrelated releases and missing assets");
            var installed = await updater.InstallAsync(previous, release, Path.Combine(root, "managed"));
            Require(installed.Version == "1.1.0" && File.Exists(installed.ExecutablePath), "download and validate immutable package");
            Require(File.ReadAllText(oldExe) == "old-package", "preserve original package");
            Require(await updater.FindLatestAsync(installed) is null, "already latest does not downgrade");
            Require(!ConnectorPackageUpdater.Supports(new ConnectorRegistration("third.party", "Other", "Other")), "unknown publisher has no automatic update");
            foreach (var (id, protocol, repository, prefix, package) in new[]
            {
                ("io.github.muzudho.oasisrenju.connectors.local", "RENJU", "muzudho/OasisRenju", "renju-local-connector-v", "Renju-Local-Connector"),
                ("io.github.muzudho.oasischess.connectors.local", "CHESS", "muzudho/OasisChess", "local-connector-v", "OasisChess-Local-Connector")
            })
            {
                var entry = new ConnectorRegistration(id, protocol, protocol)
                {
                    Version = "0.1.0",
                    Transport = $"game-oasis.{protocol.ToLowerInvariant()}-stdio.v1"
                };
                using var publisher = new Fixture(id, protocol, repository, prefix, package);
                using var publisherClient = new HttpClient(publisher);
                var publishedUpdater = new ConnectorPackageUpdater(publisherClient);
                Require(ConnectorPackageUpdater.Supports(entry), $"existing {protocol} registration supports updates");
                var publishedRelease = await publishedUpdater.FindLatestAsync(entry) ?? throw new Exception($"Expected {protocol} update");
                var publishedInstall = await publishedUpdater.InstallAsync(entry, publishedRelease, Path.Combine(root, protocol));
                Require(publishedInstall.Version == "1.1.0", $"{protocol} downloads and validates its own stable release");
            }
            var optedIn = Path.Combine(root, "opted-in");
            Directory.CreateDirectory(optedIn);
            var thirdPartyExe = Path.Combine(optedIn, "connector.exe");
            File.WriteAllText(thirdPartyExe, "fixture");
            File.WriteAllText(Path.Combine(optedIn, "connector.json"), JsonSerializer.Serialize(new
            {
                schemaVersion = 1, id = "third.party", displayName = "Third party", protocol = "Example",
                transport = "game-oasis.example-stdio.v1", version = "1.0.0", executable = "connector.exe",
                updateSource = new { repository = "publisher/ThirdParty", tagPrefix = "example-v", packageName = "Example" }
            }));
            var thirdParty = ConnectorManifestFile.LoadForExecutable(thirdPartyExe);
            using var thirdPartyHandler = new Fixture("third.party", "Example", "publisher/ThirdParty", "example-v", "Example");
            using var thirdPartyClient = new HttpClient(thirdPartyHandler);
            var thirdPartyUpdater = new ConnectorPackageUpdater(thirdPartyClient);
            Require(ConnectorPackageUpdater.Supports(thirdParty), "a new protocol can opt in through its manifest");
            var thirdPartyRelease = await thirdPartyUpdater.FindLatestAsync(thirdParty) ?? throw new Exception("Expected manifest-driven update");
            var thirdPartyInstalled = await thirdPartyUpdater.InstallAsync(thirdParty, thirdPartyRelease, Path.Combine(root, "third-party"));
            Require(thirdPartyInstalled.UpdateSource == thirdParty.UpdateSource, "an older manifest preserves the registered update publisher");
            thirdPartyHandler.ChangePublisher = true;
            await Reject(() => thirdPartyUpdater.InstallAsync(thirdParty, thirdPartyRelease, Path.Combine(root, "changed-source")), "reject publisher change in an update");
            handler.BadHash = true;
            await Reject(() => updater.InstallAsync(previous, release, Path.Combine(root, "bad-hash")), "reject damaged download");
            handler.BadHash = false; handler.Traversal = true;
            await Reject(() => updater.InstallAsync(previous, release, Path.Combine(root, "bad-zip")), "reject ZIP traversal");
            handler.Traversal = false; handler.WrongId = true;
            await Reject(() => updater.InstallAsync(previous, release, Path.Combine(root, "wrong-id")), "reject changed connector identity");
            handler.WrongId = false; handler.Failure = true;
            await Reject(() => updater.FindLatestAsync(previous), "report HTTP failure");
            Require(File.ReadAllText(oldExe) == "old-package" && File.Exists(installed.ExecutablePath), "failures preserve both working packages");
            Console.WriteLine("PASS: connector update discovery, immutable install, preview filtering, checksum, ZIP traversal, identity, and HTTP failures");
        }
        finally
        {
            var full = Path.GetFullPath(root);
            if (!full.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(full).StartsWith("oasis-connector-update-")) throw new Exception("Unexpected cleanup path");
            Directory.Delete(full, true);
        }
    }
    public static async Task CheckPublished()
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var updater = new ConnectorPackageUpdater(client);
        var root = Path.Combine(Path.GetTempPath(), "oasis-connector-update-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            foreach (var entry in new[] { ConnectorRegistrationCatalog.BundledCgos,
                new ConnectorRegistration("io.github.muzudho.oasisshogi.connectors.csa", "CSA", "CSA") { Transport = "game-oasis.csa-stdio.v1" } })
            {
                var release = await updater.FindLatestAsync(entry) ?? throw new Exception("Expected published update");
                var installed = await updater.InstallAsync(entry, release, root);
                Require(File.Exists(installed.ExecutablePath), "published package installed");
                Console.WriteLine($"PASS: published {installed.Protocol} v{installed.Version} downloaded and verified");
            }
        }
        finally { if (Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) && Path.GetFileName(root).StartsWith("oasis-connector-update-")) Directory.Delete(root, true); }
    }
    private static void Require(bool value, string name) { if (!value) throw new Exception("FAIL: " + name); }
    private static async Task Reject(Func<Task> operation, string name)
    { try { await operation(); } catch (Exception error) when (error is InvalidDataException or HttpRequestException) { return; } throw new Exception("FAIL: " + name); }
    private sealed class Fixture(
        string id = ConnectorRegistrationCatalog.CgosId, string protocol = "CGOS",
        string repository = "muzudho/KifuwarabeGo2026", string prefix = "cgos-connector-v", string package = "CGOS-Connector") : HttpMessageHandler
    {
        public bool BadHash, Traversal, WrongId, Failure, ChangePublisher;
        private string AssetBase => $"https://github.com/{repository}/releases/download/{prefix}1.1.0/";
        private string Zip => $"{package}-v1.1.0-win-x64.zip";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Failure) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            byte[] archive;
            using (var memory = new MemoryStream())
            {
                using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
                {
                    void Entry(string name, string content) { var entry = zip.CreateEntry(name); entry.LastWriteTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero); using var output = new StreamWriter(entry.Open()); output.Write(content); }
                    Entry("connector.exe", "fake executable never launched");
                    Entry("connector.json", JsonSerializer.Serialize(new
                    {
                        schemaVersion = 1, id = WrongId ? "different.id" : id, displayName = protocol, version = "1.1.0",
                        executable = "connector.exe", protocol, transport = $"game-oasis.{protocol.ToLowerInvariant()}-stdio.v1",
                        updateSource = ChangePublisher ? new { repository = "different/publisher", tagPrefix = prefix, packageName = package } : null
                    }));
                    if (Traversal) Entry("../escape.txt", "escape");
                }
                archive = memory.ToArray();
            }
            HttpContent content;
            if (request.RequestUri!.Host == "api.github.com")
            {
                Require(request.RequestUri.AbsolutePath == $"/repos/{repository}/releases", "discover releases at the registered repository");
                object Release(string tag, bool draft = false, bool preview = false, bool assets = true) => new { draft, prerelease = preview, tag_name = tag,
                    assets = assets ? new[] {new { name = Zip, browser_download_url = AssetBase + Zip }, new { name = Zip + ".sha256", browser_download_url = AssetBase + Zip + ".sha256" }} : [] };
                content = new StringContent(JsonSerializer.Serialize(new[] { Release("v4.4.0"), Release(prefix + "9.0.0", preview: true), Release(prefix + "8.0.0", draft: true), Release(prefix + "7.0.0", assets: false), Release(prefix + "1.1.0") }));
            }
            else if (request.RequestUri.AbsolutePath.EndsWith(".sha256")) content = new StringContent((BadHash ? new string('0', 64) : Convert.ToHexString(SHA256.HashData(archive))) + "  " + Zip);
            else content = new ByteArrayContent(archive);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
