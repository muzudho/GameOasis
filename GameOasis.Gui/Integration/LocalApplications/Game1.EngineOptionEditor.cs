namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using global::GameOasis.Shared.EngineProfiles;
using global::GameOasis.Shared.Gui.UniversalForms;
using global::GameOasis.Shared.UniversalForms;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

public partial class Game1
{
    private sealed class EntryOptionLoad(EntryProfile entry, bool remote, string name)
    {
        public EntryProfile Entry { get; } = entry;
        public bool Remote { get; } = remote;
        public string Name { get; } = name;
        public CancellationTokenSource Cancel { get; } = new();
        public Task<FormDefinition>? Loading;
        public OptionPresetEditor? Editor;
        public FormDefinition? EngineForm;
        public string Error = "Loading engine option definitions...";
    }
    private EntryOptionLoad? _entryOptionLoad;
    private const string EntryOptionWindow = "EntryEngineOptions";

    private void EditEntryOptionPreset(EntryProfile entry, bool remote)
    {
        var engine = _lobbyGuiController.GetEngineRegistrations().FirstOrDefault(e => e.Id == entry.EngineProfileId);
        var launch = engine?.GetLaunchConfiguration(); var executable = launch?.ResolveExecutable();
        if (executable is null) { ShowMessage("Choose an existing registered engine first.", "Engine options"); return; }
        try
        {
            // Metadata can be read without starting an engine. Legacy engines keep the import path.
            if (EngineProfile.ReadForExecutable(executable) is null) { PickEntryOptionPreset(entry, remote); return; }
            var state = new EntryOptionLoad(entry, remote, engine!.DisplayName);
            _entryOptionLoad = state;
            _modalWindows.Activate(EntryOptionWindow);
            state.Loading = Task.Run(() => EngineOptionDefinitions.ReadAsync(launch!, state.Cancel.Token), state.Cancel.Token);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        { ShowMessage(error.Message, "Engine options"); }
    }

    private void CompleteEntryOptions(EntryOptionLoad state)
    {
        if (state.Loading is not { IsCompleted: true } task) return;
        state.Loading = null;
        try
        {
            state.EngineForm = task.GetAwaiter().GetResult();
            var fields = state.EngineForm.Fields.Where(f => f.Type != "action").ToArray();
            if (fields.Length > 254) throw new InvalidDataException("The preset editor supports at most 254 option fields.");
            var preset = state.Remote ? state.Entry.RemoteMatchOptionPreset : state.Entry.LocalLeagueOptionPreset;
            var definition = new FormDefinition(1, "entry-option-preset", new[]
            {
                new FormField("number", "PRESET NUMBER", "integer", "001", 1, 999999, Required: true),
                new FormField("name", "PRESET NAME", "string", state.Name, Required: true, MaximumLength: 200),
            }.Concat(fields.Select(f => f with { Id = "option:" + f.Id })).ToArray());
            var current = preset?.Options ?? state.Entry.EngineOptionOverrides;
            var values = fields.ToDictionary(f => "option:" + f.Id, f => f.ReadOnly ? f.DefaultValue : current.GetValueOrDefault(f.Id, f.DefaultValue));
            values["number"] = preset?.Number ?? "001"; values["name"] = preset?.Name ?? state.Name;
            var editor = new OptionPresetEditor(state.Remote ? "REMOTE ENGINE OPTIONS" : "LOCAL LEAGUE ENGINE OPTIONS", definition, values);
            state.Editor = editor;
            editor.CancelRequested += CloseEntryOptions;
            editor.ApplyRequested += () =>
            {
                try
                {
                    var result = EditedEntryPreset(state);
                    if (state.Remote) state.Entry.RemoteMatchOptionPreset = result; else state.Entry.LocalLeagueOptionPreset = result;
                    CloseEntryOptions();
                }
                catch (Exception error) { editor.Message = error.Message; }
            };
            editor.ImportRequested += () => ImportEntryOptions(state);
            editor.ExportRequested += () => ExportEntryOptions(state);
        }
        catch (Exception error) { state.Error = error is OperationCanceledException ? "Cancelled." : error.Message; }
    }

    private static EngineOptionPreset EditedEntryPreset(EntryOptionLoad state)
    {
        var values = state.Editor!.Values();
        if (!values["number"].All(char.IsAsciiDigit)) throw new FormatException("Preset number must contain digits only.");
        var options = state.EngineForm!.Fields.Where(f => f.Type != "action" && !f.ReadOnly)
            .ToDictionary(f => f.Id, f => values["option:" + f.Id]);
        return new(values["number"], values["name"].Trim(), options);
    }

    private void ImportEntryOptions(EntryOptionLoad state)
    {
        var file = _fileDialogService.OpenFile(new OpenFileDialogOptions
        { CheckFileExists = true, DefaultExtension = "json", Filters = [new FileDialogFilter("Engine options", ["*.json"])], Title = "Import engine option preset" });
        if (file is null) return;
        try
        {
            var preset = EngineOptionPreset.Read(file);
            var known = state.EngineForm!.Fields.Where(f => !f.ReadOnly && f.Type != "action").Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
            if (preset.Options.Keys.Any(k => !known.Contains(k))) throw new InvalidDataException("Preset contains unknown or externally managed options.");
            var values = known.ToDictionary(k => "option:" + k, k => preset.Options.GetValueOrDefault(k, state.EngineForm.Field(k).DefaultValue));
            values["number"] = preset.Number; values["name"] = preset.Name;
            state.Editor!.SetValues(values); state.Editor.Message = "Imported. APPLY updates this entry after the entry is saved.";
        }
        catch (Exception error) { state.Editor!.Message = error.Message; }
    }

    private void ExportEntryOptions(EntryOptionLoad state)
    {
        try
        {
            var preset = EditedEntryPreset(state);
            var file = _fileDialogService.SaveFile(new SaveFileDialogOptions
            { DefaultExtension = "json", Filters = [new FileDialogFilter("Engine options", ["*.json"])], InitialFileName = preset.Number + ".json", Title = "Save engine option preset" });
            if (file is null) return;
            if (Path.GetFileNameWithoutExtension(file) != preset.Number || !Path.GetExtension(file).Equals(".json", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Save as " + preset.Number + ".json to keep the preset number consistent.");
            var content = JsonSerializer.Serialize(new { schemaVersion = 1, name = preset.Name, options = preset.Options }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(file, content, new System.Text.UTF8Encoding(false));
            state.Editor!.Message = "Saved JSON. APPLY also updates this entry after the entry is saved.";
        }
        catch (Exception error) { state.Editor!.Message = error.Message; }
    }

    private void CloseEntryOptions()
    {
        if (_entryOptionLoad is not { } state) return;
        state.Cancel.Cancel();
        if (state.Loading is { } pending) _ = pending.ContinueWith(t => { _ = t.Exception; state.Cancel.Dispose(); }, TaskScheduler.Default);
        else state.Cancel.Dispose();
        _entryOptionLoad = null; _modalWindows.Deactivate(EntryOptionWindow);
    }

    private bool UpdateEntryOptions(KeyboardState keyboard, MouseState mouse, GameTime time, bool acceptsInput)
    {
        if (_entryOptionLoad is not { } state) return false;
        CompleteEntryOptions(state);
        if (state.Editor is { } editor) editor.UpdateKeyboard(keyboard, time, _clipboardService, acceptsInput);
        else if (acceptsInput && keyboard.IsKeyDown(Keys.Escape) && _previousKeyboard.IsKeyUp(Keys.Escape)) CloseEntryOptions();
        if (acceptsInput && _entryOptionLoad is not null && mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released && _presentationServices is { } services)
        {
            var point = services.Stationery.ToVirtualPoint(mouse.Position);
            if (state.Editor is not null) state.Editor.Click(point);
            else if (OptionPresetEditor.CancelButton.Contains(point)) CloseEntryOptions();
        }
        _previousMouse = mouse; _previousKeyboard = keyboard; return true;
    }

    private bool DrawEntryOptions(Point mousePosition)
    {
        if (_entryOptionLoad is not { } state || _presentationServices is not { } services) return false;
        if (state.Editor is { } editor) editor.Draw(services.Stationery, mousePosition);
        else
        {
            var drawing = services.Stationery; drawing.Begin();
            drawing.FillRectangle(new(0, 0, 1920, 1080), new Color(11, 13, 18));
            drawing.DrawDynamicText(state.Error, new(380, 260, 1150, 220), Color.White, .4f);
            new StationeryUI.MonoGame.Controls.Button.Button(OptionPresetEditor.CancelButton, "CANCEL", .32f).Draw(drawing.ToVirtualPoint(mousePosition), drawing);
            drawing.End();
        }
        return true;
    }
}
