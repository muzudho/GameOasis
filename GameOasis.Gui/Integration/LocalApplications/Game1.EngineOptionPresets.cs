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
        if (editor.EngineOptionsButton.IsHit(point)) EditEntryOptionPreset(draft);
        else if (draft.OptionPreset is not null && editor.ClearOptionsButton.IsHit(point))
            draft.OptionPreset = null;
        else return false;
        return true;
    }

    private void PickEntryOptionPreset(EntryProfile draft)
    {
        var engine = _lobbyGuiController.GetEngineRegistrations().FirstOrDefault(e => e.Id == draft.EngineProfileId);
        var executable = engine?.GetLaunchConfiguration().ResolveExecutable();
        if (executable is null)
        {
            ShowMessage("Choose a registered engine first.", "Engine options");
            return;
        }

        var engineDirectory = new DirectoryInfo(Path.GetDirectoryName(executable)!);
        var directory = engineDirectory.FullName;
        for (var parent = engineDirectory; parent is not null; parent = parent.Parent)
        {
            var direct = Path.Combine(parent.FullName, "engine-options");
            var sibling = Path.Combine(parent.Parent?.FullName ?? parent.FullName, parent.Name + "Bots", "engine-options");
            if (Directory.Exists(direct)) { directory = direct; break; }
            if (Directory.Exists(sibling)) { directory = sibling; break; }
        }

        var file = _fileDialogService.OpenFile(new OpenFileDialogOptions
        {
            CheckFileExists = true,
            DefaultExtension = "json",
            Filters = [new FileDialogFilter("Engine options", ["*.json"])],
            InitialDirectory = directory,
            Title = "Engine options",
        });
        if (file is null) return;
        try
        {
            var preset = EngineOptionPreset.Read(file);
            draft.OptionPreset = preset;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            ShowMessage(error.Message, "Engine options");
        }
    }
}
