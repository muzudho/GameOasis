namespace KifuwarabeGo2026.GameOasis.Application.Profiles;

public sealed record GtpEngineGuiOptionChoice(string Value, bool IsEnabled = true, string DisabledReason = "");

/// <summary>Engine-supplied option metadata adapted to the shared form editor.</summary>
public sealed record GtpEngineGuiOptionSpec(string Id, string Label, string Type, string DefaultValue, int? Min = null,
    int? Max = null, IReadOnlyList<string>? Values = null, string Binding = "",
    IReadOnlyList<GtpEngineGuiOptionChoice>? Choices = null, bool ExternallyManaged = false,
    string? ExternalValue = null)
{
    public const int MaximumTextLength = 10_000;

    public global::GameOasis.Shared.UniversalForms.FormField ToFormField() => new(Id, Label, Type switch
    { "check" => "boolean", "spin" => "integer", "combo" => "enum", "filename" => "file", "button" => "action", _ => "string" },
        DefaultValue, Min, Max,
        Choices?.Select(c => new global::GameOasis.Shared.UniversalForms.FormChoice(c.Value,c.IsEnabled,c.DisabledReason)).ToArray()
            ?? Values?.Select(v => new global::GameOasis.Shared.UniversalForms.FormChoice(v)).ToArray(), ExternallyManaged);
}
