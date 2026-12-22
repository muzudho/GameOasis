namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Shared.EditEntryProfile;
using Microsoft.Xna.Framework;

public partial class Game1
{
    private bool HandleEntryOptionPresetClick(EntryProfile draft, EditEntryProfile editor, Point point)
    {
        if (editor.LeaguePresetButton.IsHit(point)) PickEntryOptionPreset(draft, remote: false);
        else if (editor.RemotePresetButton.IsHit(point)) PickEntryOptionPreset(draft, remote: true);
        else if (draft.LocalLeagueOptionPreset is not null && editor.ClearLeaguePresetButton.IsHit(point))
            draft.LocalLeagueOptionPreset = null;
        else if (draft.RemoteMatchOptionPreset is not null && editor.ClearRemotePresetButton.IsHit(point))
            draft.RemoteMatchOptionPreset = null;
        else return false;
        return true;
    }

    private void PickEntryOptionPreset(EntryProfile draft, bool remote)
    {
        var engine = _lobbyGuiController.GetEngineRegistrations().FirstOrDefault(e => e.Id == draft.EngineProfileId);
        var executable = engine?.GetLaunchConfiguration().ResolveExecutable();
        if (executable is null)
        {
            ShowMessage("Choose a registered engine first.", "Engine options");
            return;
        }

        var engineDirectory = new DirectoryInfo(Path.GetDirectoryName(executable)!);
        var purpose = remote ? "remote-match" : "local-league";
        var directory = engineDirectory.FullName;
        for (var parent = engineDirectory; parent is not null; parent = parent.Parent)
        {
            var direct = Path.Combine(parent.FullName, "engine-options", purpose);
            var sibling = Path.Combine(parent.Parent?.FullName ?? parent.FullName, parent.Name + "Bots", "engine-options", purpose);
            if (Directory.Exists(direct)) { directory = direct; break; }
            if (Directory.Exists(sibling)) { directory = sibling; break; }
        }

        var file = _fileDialogService.OpenFile(new OpenFileDialogOptions
        {
            CheckFileExists = true,
            DefaultExtension = "json",
            Filters = [new FileDialogFilter("Engine options", ["*.json"])],
            InitialDirectory = directory,
            Title = remote ? "Remote match engine options" : "Local league engine options",
        });
        if (file is null) return;
        try
        {
            var preset = EngineOptionPreset.Read(file);
            if (remote) draft.RemoteMatchOptionPreset = preset;
            else draft.LocalLeagueOptionPreset = preset;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            ShowMessage(error.Message, "Engine options");
        }
    }
}
