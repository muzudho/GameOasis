namespace KifuwarabeGo2026.GameOasis.Gui.Application;

using System;
using System.ComponentModel;
using System.IO;
using System.Text;

/// <summary>画面で省略されたメッセージを、利用者が選んだときだけ全文で開く。</summary>
public static class ErrorDetailsText
{
    public static string WriteFile(string directory, string caption, string message)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, $"GameOasis-message-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.txt");
        string text = (caption + "\r\n\r\n" + message)
            .Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal)
            .Replace("\n", "\r\n", StringComparison.Ordinal);
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(text);
        return path;
    }

    // OS連携はGUIから注入する。開けない場合も、元のエラーメッセージは保持する。
    public static string? Open(IDesktopLauncher desktop, string caption, string message)
    {
        string? path = null;
        try
        {
            path = WriteFile(Path.Combine(Path.GetTempPath(), "GameOasis-messages"), caption, message);
            desktop.OpenTextFile(path);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return path is null ? "メッセージを保存できませんでした。" + error.Message
                : "エディターを開けませんでした。" + error.Message + "\r\n" + path;
        }
    }
}