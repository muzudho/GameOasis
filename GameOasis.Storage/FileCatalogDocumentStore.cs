namespace KifuwarabeGo2026.GameOasis.Storage;

using KifuwarabeGo2026.GameOasis.Application.Storage;
using System;
using System.IO;

/// <summary>UTF-8テキストとして常用カタログ文書を保存します。</summary>
public sealed class FileCatalogDocumentStore : ICatalogDocumentStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string?> _observed = new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    public bool Exists(string path)
    {
        var exists = File.Exists(path); if (!exists) _observed[Path.GetFullPath(path)] = null; return exists;
    }
    public string ReadAllText(string path)
    {
        var content = File.ReadAllText(path); _observed[Path.GetFullPath(path)] = content; return content;
    }

    public void WriteAllText(string path, string content) => WriteText(path, content, privateFile: false);

    public void WritePrivateText(string path, string content) => WriteText(path, content, privateFile: true);

    private void WriteText(string path, string content, bool privateFile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(content);
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path)));
        using var mutex = new System.Threading.Mutex(false, "GameOasis.Document." + hash);
        var acquired = false;
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(5)); } catch (System.Threading.AbandonedMutexException) { acquired = true; }
            if (!acquired) throw new IOException("別のロビーが設定を保存しています。しばらくしてから再試行してください。");
            var current = File.Exists(path) ? File.ReadAllText(path) : null;
            if (_observed.TryGetValue(path, out var previous) && previous != current)
                throw new IOException("別のロビーで設定が変更されています。再起動して読み直してから保存してください。");
            if (privateFile && !OperatingSystem.IsWindows())
            {
                using var stream = new FileStream(temporary, new FileStreamOptions
                {
                    Mode = FileMode.CreateNew,
                    Access = FileAccess.Write,
                    UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
                });
                using var writer = new StreamWriter(stream);
                writer.Write(content);
            }
            else
            {
                File.WriteAllText(temporary, content);
                if (privateFile && OperatingSystem.IsWindows())
                    File.SetAttributes(temporary, File.GetAttributes(temporary) | FileAttributes.Hidden);
            }
            File.Move(temporary, path, overwrite: true);
            _observed[path] = content;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            if (acquired) mutex.ReleaseMutex();
        }
    }
}

/// <summary>既存GUIから段階移行中に利用する既定のStorage構成点です。</summary>
public static class CatalogDocumentStorage
{
    public static ICatalogDocumentStore Default { get; } = new FileCatalogDocumentStore();
    public static ICatalogPathProvider Paths { get; } = new DefaultCatalogPathProvider();
}
