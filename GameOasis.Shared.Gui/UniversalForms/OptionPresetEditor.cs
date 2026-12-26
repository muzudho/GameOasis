namespace GameOasis.Shared.Gui.UniversalForms;

using GameOasis.Shared.UniversalForms;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using StationeryUI.MonoGame;
using StationeryUI.MonoGame.Controls;
using StationeryUI.Platform;

/// <summary>A protocol-neutral, paged preset editor. The host owns persistence and file dialogs.</summary>
public sealed class OptionPresetEditor
{
    public const int PageSize = 6;
    public FormDraft Draft { get; }
    public string Title { get; }
    public int Page { get; private set; }
    public string Message { get; set; } = "";
    private readonly TextBoxController text = new(100000);
    private KeyboardState previous;
    private int? active;
    private string original = "";
    public event Action? ApplyRequested;
    public event Action? CancelRequested;
    public event Action? ImportRequested;
    public event Action? ExportRequested;
    public static Rectangle Panel => new(330, 110, 1260, 850);
    public static Rectangle ApplyButton => new(1330, 872, 200, 48);
    public static Rectangle CancelButton => new(350, 872, 180, 48);
    public static Rectangle ImportButton => new(550, 872, 205, 48);
    public static Rectangle ExportButton => new(775, 872, 205, 48);
    public static Rectangle PreviousButton => new(1120, 790, 180, 44);
    public static Rectangle NextButton => new(1320, 790, 180, 44);
    public static FormEditorLayout Field(int slot) => new(new(380, 235 + slot * 84, 420, 66), new(820, 235 + slot * 84, 680, 60));
    public FormDefinition Visible => Draft.Definition with { Fields = Draft.Definition.Fields.Skip(Page * PageSize).Take(PageSize).ToArray() };

    public OptionPresetEditor(string title, FormDefinition definition, IReadOnlyDictionary<string, string> values)
    {
        Title = title;
        Draft = new(definition, definition.Fields.Select(f => values.GetValueOrDefault(f.Id, f.DefaultValue)));
    }

    private void End(bool cancel = false)
    {
        if (active is { } index) Draft.Values[index] = cancel ? original : text.Text;
        active = null; text.Clear();
    }

    private void Begin(int index)
    {
        End(); if (Draft.Definition.Fields[index].ReadOnly) return;
        active = index; original = Draft.Values[index]; text.Begin(original);
    }

    public void FinishText() => End();
    public bool InputCharacter(char character)
    {
        if (active is not { } index) return false;
        text.TryInputCharacter(character); Draft.Values[index] = text.Text; return true;
    }

    public IReadOnlyDictionary<string, string> Values()
    {
        End();
        if (Draft.Validate() is { } error) throw new FormatException(error);
        return Draft.Definition.Fields.Select((f, i) => (f.Id, Value: Draft.Values[i])).ToDictionary(x => x.Id, x => x.Value);
    }

    public void SetValues(IReadOnlyDictionary<string, string> values)
    {
        End();
        for (int i = 0; i < Draft.Values.Length; i++)
            if (!Draft.Definition.Fields[i].ReadOnly && values.TryGetValue(Draft.Definition.Fields[i].Id, out var value)) Draft.Values[i] = value;
    }

    public void UpdateKeyboard(KeyboardState keyboard, GameTime time, IClipboardService clipboard, bool acceptsInput)
    {
        if (!acceptsInput) { previous = keyboard; return; }
        if (keyboard.IsKeyDown(Keys.Escape) && previous.IsKeyUp(Keys.Escape))
        { if (active is not null) End(true); else CancelRequested?.Invoke(); }
        else if (active is { } index)
        {
            var action = text.HandleKeyboard(keyboard, previous, time, clipboard, allowClipboardExport: !Draft.Definition.Fields[index].Secret);
            Draft.Values[index] = text.Text;
            if (action is TextBoxKeyboardAction.Commit or TextBoxKeyboardAction.Cancel) End(action == TextBoxKeyboardAction.Cancel);
        }
        previous = keyboard;
    }

    public void Click(Point point)
    {
        if (UniversalFormEditor.Hit(Visible, Field, point) is { } slot)
        {
            End(); int index = Page * PageSize + slot; var field = Draft.Definition.Fields[index];
            if (field.Type == "boolean") Draft.Values[index] = FormEditing.ToggleBoolean(Draft.Values[index]);
            else if (field.Type == "enum")
            {
                var choices = field.Choices!.Where(c => c.IsEnabled).ToArray();
                if (choices.Length > 0) Draft.Values[index] = choices[(Array.FindIndex(choices, c => c.Value == Draft.Values[index]) + 1) % choices.Length].Value;
            }
            else Begin(index);
            return;
        }
        End();
        if (CancelButton.Contains(point)) CancelRequested?.Invoke();
        else if (ImportButton.Contains(point)) ImportRequested?.Invoke();
        else if (ExportButton.Contains(point)) ExportRequested?.Invoke();
        else if (PreviousButton.Contains(point)) Page = Math.Max(0, Page - 1);
        else if (NextButton.Contains(point)) Page = Math.Min((Draft.Values.Length - 1) / PageSize, Page + 1);
        else if (ApplyButton.Contains(point))
        {
            Message = Draft.Validate() ?? "";
            if (Message.Length == 0) ApplyRequested?.Invoke();
        }
    }

    public void Draw(StationeryDrawingTools drawing, Point mousePosition)
    {
        var mouse = drawing.ToVirtualPoint(mousePosition); drawing.Begin();
        drawing.FillRectangle(new(0, 0, 1920, 1080), new Color(11, 13, 18));
        drawing.FillRectangle(Panel, new Color(21, 25, 32)); drawing.DrawRectangle(Panel, 2, new Color(100, 155, 145));
        drawing.DrawDynamicText(Title, new(380, 145, 1120, 65), Color.White, .65f);
        UniversalFormEditor.Draw(drawing, Visible, i => Draft.Values[Page * PageSize + i], Field,
            new(active is { } a ? a - Page * PageSize : null, text.CaretIndex, text.SelectionStart, text.SelectionLength), mouse, scale: .38f, labelScale: .32f);
        drawing.DrawDynamicText($"PAGE {Page + 1} / {Math.Max(1, (Draft.Values.Length + PageSize - 1) / PageSize)}", new(380, 798, 680, 40), Color.LightGray, .34f);
        drawing.DrawDynamicText(Message, new(380, 833, 1150, 32), new Color(255, 195, 140), .26f);
        void Button(Rectangle bounds, string label, bool enabled = true) =>
            new StationeryUI.MonoGame.Controls.Button.Button(bounds, label, .32f) { IsEnabled = enabled }.Draw(mouse, drawing);
        Button(ApplyButton, "APPLY"); Button(CancelButton, "CANCEL"); Button(ImportButton, "IMPORT JSON"); Button(ExportButton, "SAVE JSON");
        Button(PreviousButton, "PREVIOUS", Page > 0); Button(NextButton, "NEXT", (Page + 1) * PageSize < Draft.Values.Length);
        drawing.End();
    }
}
