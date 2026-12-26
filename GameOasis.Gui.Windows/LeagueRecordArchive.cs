namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using global::GameOasis.Shared.GameRecords;
using global::GameOasis.Shared.LocalApplications;
using KifuwarabeGo2026.GameOasis.Application.Runtime;

/// <summary>Keep the round identity across volumes, but resolve the destination for each write.</summary>
internal sealed class LeagueRecordArchive(string game, string? previousArchive, DateTimeOffset now)
{
    private readonly string roomId = "local-league:" + game.ToLowerInvariant();
    private readonly string round = previousArchive is null
        ? now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")
        : Path.GetFileName(Path.TrimEndingDirectorySeparator(previousArchive));

    internal string Prepare() => Save(directory =>
    {
        var probe = Path.Combine(directory, ".probe-" + Guid.NewGuid().ToString("N"));
        using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        stream.WriteByte(0);
        stream.Flush();
    });

    internal string SaveSummary<T>(T summary) =>
        Save(directory => LocalLeague.Write(Path.Combine(directory, "league.json"), summary));

    private string Save(Action<string> write, bool reportRecord = false)
    {
        if (string.IsNullOrWhiteSpace(round) || round is "." or "..")
            throw new InvalidDataException("リーグの保存フォルダー名が不正です。");
        var storage = GameRecordStorage.Read(roomId, game);
        var secondary = Path.Combine(LobbyDataDirectory.Root, "Kifu", game);
        Exception? failure = null;
        foreach (var root in storage.Candidates(secondary))
        {
            try
            {
                var directory = Path.Combine(root, "LocalLeague", round);
                Directory.CreateDirectory(directory);
                write(directory);
                if (reportRecord) GameRecordStorage.ReportUsedDirectory(roomId, root);
                return directory;
            }
            catch (Exception error) when (IsStorageError(error)) { failure = error; }
        }
        throw new IOException(failure?.Message ?? "棋譜の保存先が未設定です。", failure);
    }

    internal string Publish(string source, string recordPath)
    {
        var relative = Path.GetRelativePath(source, recordPath);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new IOException("棋譜が対局用フォルダーの外にあります。");
        var name = Path.GetFileName(source);
        var archive = Save(directory =>
        {
            var pending = Path.Combine(directory, "." + name + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                // Some play rooms store shared option definitions one level above the game.
                var options = Path.Combine(Path.GetDirectoryName(source)!, "engine-options");
                if (Directory.Exists(options)) CopyFiles(options, Path.Combine(directory, "engine-options"), shared: true);
                CopyFiles(source, pending, shared: false);
                if (!File.Exists(Path.Combine(pending, relative))) throw new IOException("棋譜が見つかりません。");
                Directory.Move(pending, Path.Combine(directory, name));
            }
            catch (Exception error) when (IsStorageError(error))
            {
                TryCleanUp(pending);
                throw;
            }
        }, reportRecord: true);
        return Path.Combine(archive, name, relative);
    }

    private static void CopyFiles(string source, string target, bool shared)
    {
        var directory = new DirectoryInfo(source);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("棋譜フォルダーのリンクは保存できません。");
        Directory.CreateDirectory(target);
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("棋譜フォルダーのリンクは保存できません。");
            var destination = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo) CopyFiles(entry.FullName, destination, shared);
            else if (shared) CopyDefinition(entry.FullName, destination);
            else File.Copy(entry.FullName, destination);
        }
    }

    private static void CopyDefinition(string source, string destination)
    {
        // Never expose a partially copied definition to a later game in this round.
        if (!File.Exists(destination))
        {
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(source, temporary);
                try { File.Move(temporary, destination); }
                catch (IOException) when (File.Exists(destination)) { }
            }
            finally { LocalLeagueRun.DeleteTemporary(temporary); }
        }
        if (!File.ReadAllBytes(source).AsSpan().SequenceEqual(File.ReadAllBytes(destination)))
            throw new IOException("棋譜のエンジン設定が保存済みの内容と合いません。");
    }

    internal static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException;

    internal static string? TryCleanUp(string path)
    {
        try { Directory.Delete(path, recursive: true); }
        catch (DirectoryNotFoundException) { }
        catch (Exception error) when (IsStorageError(error)) { return error.Message; }
        return null;
    }
}
