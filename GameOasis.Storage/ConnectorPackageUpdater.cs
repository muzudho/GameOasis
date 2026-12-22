namespace KifuwarabeGo2026.GameOasis.Storage;

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KifuwarabeGo2026.GameOasis.Application.Catalogs;

public sealed record ConnectorRelease(string Version, string ArchiveUrl, string HashUrl);

/// <summary>Downloads from the registered publisher and installs each version in its own directory.</summary>
public sealed class ConnectorPackageUpdater(HttpClient client)
{
    public static bool Supports(ConnectorRegistration registration) => ConnectorUpdateSources.ForRegistration(registration) is not null;
    public async Task<ConnectorRelease?> FindLatestAsync(ConnectorRegistration registration, CancellationToken cancellation = default)
    {
        var source = ConnectorUpdateSources.ForRegistration(registration) ?? throw new InvalidOperationException("このコネクターの自動更新元は未登録です。");
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{source.Repository}/releases?per_page=100");
        request.Headers.UserAgent.ParseAdd("GameOasis-ConnectorUpdater/1.0");
        using var response = await client.SendAsync(request, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
        if (json.Length > 8_000_000) throw new InvalidDataException("Release 情報が大きすぎます。");
        using var document = JsonDocument.Parse(json);
        ConnectorRelease? latest = null;
        foreach (var release in document.RootElement.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean() || release.GetProperty("prerelease").GetBoolean()) continue;
            var tag = release.GetProperty("tag_name").GetString() ?? "";
            if (!tag.StartsWith(source.TagPrefix, StringComparison.Ordinal) || !Version.TryParse(tag[source.TagPrefix.Length..], out var version)) continue;
            if (version <= Version.Parse(registration.Version) || latest is not null && version <= Version.Parse(latest.Version)) continue;
            var name = $"{source.PackageName}-v{version}-win-x64.zip";
            var assets = release.GetProperty("assets").EnumerateArray().ToArray();
            string? Url(string assetName) => assets.FirstOrDefault(a => a.GetProperty("name").GetString() == assetName) is { ValueKind: JsonValueKind.Object } asset
                ? asset.GetProperty("browser_download_url").GetString() : null;
            var archive = Url(name); var hash = Url(name + ".sha256");
            if (archive is not null && hash is not null && TrustedAsset(archive, source.Repository) && TrustedAsset(hash, source.Repository))
                latest = new(version.ToString(), archive, hash);
        }
        return latest;
    }
    private static bool TrustedAsset(string value, string repository) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.Host == "github.com" && uri.AbsolutePath.StartsWith("/" + repository + "/releases/download/", StringComparison.Ordinal);

    public async Task<ConnectorRegistration> InstallAsync(ConnectorRegistration previous, ConnectorRelease release, string packagesRoot, CancellationToken cancellation = default)
    {
        var source = ConnectorUpdateSources.ForRegistration(previous) ?? throw new InvalidOperationException("更新元がありません。");
        if (!TrustedAsset(release.ArchiveUrl, source.Repository) || !TrustedAsset(release.HashUrl, source.Repository) ||
            !Version.TryParse(release.Version, out var version) || version <= Version.Parse(previous.Version)) throw new InvalidDataException("更新情報が不正です。");
        if (!System.Text.RegularExpressions.Regex.IsMatch(previous.Id, @"\A[A-Za-z0-9._-]{1,160}\z") || previous.Id is "." or "..")
            throw new InvalidDataException("コネクター ID が不正です。");
        var directory = Path.Combine(Path.GetFullPath(packagesRoot), previous.Id, version + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        // A unique owned directory; remove it only if installation fails. Never modify the old package.
        var archive = Path.Combine(directory, "download.zip");
        var unpacked = Path.Combine(directory, "package");
        try
        {
            var checksum = await client.GetStringAsync(release.HashUrl, cancellation).ConfigureAwait(false);
            var expected = checksum.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
            if (expected.Length != 64 || !expected.All(Uri.IsHexDigit)) throw new InvalidDataException("SHA-256 ファイルが不正です。");
            using (var response = await client.GetAsync(release.ArchiveUrl, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 256L * 1024 * 1024) throw new InvalidDataException("更新 ZIP が大きすぎます。");
                await using var input = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
                await using var output = File.Create(archive);
                var buffer = new byte[81920]; long total = 0; int read;
                while ((read = await input.ReadAsync(buffer, cancellation).ConfigureAwait(false)) != 0)
                { total += read; if (total > 256L * 1024 * 1024) throw new InvalidDataException("更新 ZIP が大きすぎます。"); await output.WriteAsync(buffer.AsMemory(0, read), cancellation).ConfigureAwait(false); }
            }
            await using (var stream = File.OpenRead(archive))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellation).ConfigureAwait(false));
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-256 が一致しません。登録は変更しません。");
            }
            Directory.CreateDirectory(unpacked);
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Count > 5000 || zip.Entries.Sum(e => e.Length) > 1024L * 1024 * 1024) throw new InvalidDataException("更新 ZIP の展開サイズが大きすぎます。");
                var prefix = unpacked + Path.DirectorySeparatorChar;
                foreach (var entry in zip.Entries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var name = entry.FullName.Replace('\\', '/');
                    var target = Path.GetFullPath(Path.Combine(unpacked, name));
                    if (!target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || name.Contains(':') ||
                        ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000 || name.EndsWith(".local.json", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("更新 ZIP に不正なパスまたは個人設定が含まれています。");
                    if (name.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!); entry.ExtractToFile(target);
                }
            }
            var manifest = Path.Combine(unpacked, "connector.json");
            using var data = JsonDocument.Parse(File.ReadAllText(manifest));
            var executableName = data.RootElement.GetProperty("executable").GetString() ?? "";
            if (executableName != Path.GetFileName(executableName) || executableName.Contains('\\') || executableName.Contains(':')) throw new InvalidDataException("実行ファイル名が不正です。");
            var installed = ConnectorManifestFile.LoadForExecutable(Path.Combine(unpacked, executableName));
            if (installed.Id != previous.Id || installed.Protocol != previous.Protocol || installed.Transport != previous.Transport || installed.Version != release.Version)
                throw new InvalidDataException("更新パッケージの ID・バージョン・通信方式が一致しません。");
            if (installed.UpdateSource is not null && installed.UpdateSource != source)
                throw new InvalidDataException("更新元が変更されました。新しい配布元を使う場合は手動で登録してください。");
            File.Delete(archive); return installed with { UpdateSource = source };
        }
        catch { Directory.Delete(directory, recursive: true); throw; }
    }
}
