namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.Linq;
using System.Collections.Generic;
using global::GameOasis.Shared.EngineSelector;
using global::GameOasis.Shared.Gui.EngineSelector;
using global::GameOasis.Shared.Gui.UniversalForms;
using global::GameOasis.Shared.UniversalForms;
using KifuwarabeGo2026.GameOasis.Gui.Application;
using KifuwarabeGo2026.GameOasis.Application.Profiles;
using Microsoft.Xna.Framework;

internal static class EngineSelectorChecks
{
    public static void Run()
    {
        var go = EngineSelectorForms.Properties([new("komi", "KOMI", "string", ReadOnly: true)]);
        var shogi = EngineSelectorForms.Properties([
            new("hash", "HASH", "integer", Minimum: 1, Maximum: 65536),
            new("ponder", "PONDER", "boolean"),
            new("password", "SECRET", "string", Secret: true)]);
        EngineSelectorEntry Entry(int i) => new("engine-" + i, "Engine " + i, i == 0 ? "UNAVAILABLE" : "READY", i != 0,
            i % 2 == 0 ? go : shogi, new Dictionary<string, string> { ["DisplayName"] = "Engine " + i, ["hash"] = "1024", ["ponder"] = "true", ["password"] = "fixture" });
        var entries = Enumerable.Range(0, 8).Select(Entry).ToArray();
        var state = new EngineSelectorSession(); state.Synchronize(entries, -1, 0);
        var controller = new EngineSelectorController(state);
        var accepted = ""; var requests = new List<EngineSelectorCommand>(); var closed = 0;
        controller.Accepted += entry => accepted = entry.Id;
        controller.CommandRequested += requests.Add;
        controller.Closed += () => closed++;
        controller.Click(EngineSelectorScreen.Row(0).Center);
        Require(state.Selected is null, "Unavailable engine cannot be selected");
        controller.Click(EngineSelectorScreen.Row(1).Center);
        Require(state.Selected?.Id == "engine-1", "Shared screen accepts a Shogi definition without a Go adapter");
        controller.Execute(EngineSelectorCommand.Use);
        Require(accepted == "engine-1", "Accept returns stable ID to the host");
        controller.Execute(EngineSelectorCommand.NextProperties);
        Require(state.PropertiesPage == 1, "Game fields can extend onto another property page");
        state.Synchronize(entries, 1, 0);
        Require(state.PropertiesPage == 1, "Host refresh preserves property page");
        controller.Click(EngineSelectorScreen.Row(2).Center);
        Require(state.Selected?.Properties.Field("komi").Label == "KOMI" && state.PropertiesPage == 0, "Changing game resets property page");
        controller.Execute(EngineSelectorCommand.Next);
        controller.Click(EngineSelectorScreen.Row(1).Center);
        Require(state.Selected?.Id == "engine-7", "Second-page hit uses absolute index");
        controller.Execute(EngineSelectorCommand.Next);
        Require(state.Page == 1, "Page is bounded");
        state.CanManage = false;
        controller.Execute(EngineSelectorCommand.Add);
        Require(requests.Count == 0 && !EngineSelectorScreen.Visible(state).Contains(EngineSelectorCommand.Add), "Hidden management cannot execute");
        state.CanManage = true; controller.Execute(EngineSelectorCommand.Edit);
        Require(requests.SequenceEqual(new[] { EngineSelectorCommand.Edit }), "Editing is delegated to host");
        state.IsLoading = true;
        controller.Execute(EngineSelectorCommand.Use); controller.Execute(EngineSelectorCommand.Previous);
        Require(accepted == "engine-1" && state.Page == 1 && EngineSelectorScreen.HitItem(EngineSelectorScreen.Row(0).Center, state) is null, "Loading blocks changes and use");
        controller.Execute(EngineSelectorCommand.Cancel);
        Require(closed == 1, "Loading remains cancellable");
        state.IsLoading = false; state.IsManagement = true; state.InspectUnavailable = true;
        state.Synchronize(entries, 0, 0); controller.Execute(EngineSelectorCommand.Use);
        Require(!state.CanUse && state.Inspect(0), "Management inspects unavailable engines without assigning them");
        state.Synchronize([], 0, 100);
        Require(state.Selected is null && state.Page == 0 && state.PageCount == 1 && !state.IsEnabled(EngineSelectorCommand.Edit), "Empty catalogs have no actionable selection");

        var draft = new FormDraft(shogi, shogi.Fields.Select(field => entries[1].Values.GetValueOrDefault(field.Id, field.DefaultValue)));
        draft.Values[4] = "0";
        Require(draft.Validate() is not null, "Game-specific numeric limits use UniversalForms");
        draft.Values[4] = "4096";
        Require(draft.Validate() is null && FormFields.Display(shogi.Field("password"), "fixture").All(c => c == '●'), "Valid game values and secrets use common behavior");
        Require(UniversalFormEditor.Hit(EngineSelectorForms.Registration, i => EngineSelectorScreen.EditorField(i), EngineSelectorScreen.EditorField(1).Value.Center) == 1,
            "Registration render and input share field geometry");
        CheckHostAdapter();
        Console.WriteLine("PASS: shared engine selector, Go/Shogi definitions, paging, loading, management, UniversalForms and host integration");
    }

    private static void CheckHostAdapter()
    {
        var app = new GoAppSession();
        app.SetGtpEngineProfiles([new GtpEngineProfile { Id = "usi", DisplayName = "USI engine", ExecutablePath = Environment.ProcessPath! }]);
        app.OpenGtpEngineManagementDialog();
        var selector = app.GetEngineSelector();
        Require(selector.Selected?.Id == "usi" && selector.IsManagement && selector.Selected.Properties.Fields.All(f => f.Id != "app"), "Management uses shared neutral properties");
        app.SetEntryProfiles([new EntryProfile { Id = "shogi", Kind = EntryProfileKind.Computer, EngineProfileId = "usi" }]);
        app.OpenEntryProfileManagementDialog(); app.OpenSelectedPlayerEditPanel(); app.OpenPlayerEditGtpEngineSelectionDialog();
        app.SelectGtpEngineDialogItem(0);
        Require(app.GetEngineSelector().CanUse && !app.GetEngineSelector().CanManage, "Shogi entry can select registered USI engines without GTP negotiation");
        app.CommitGtpEngineSelectionDialog();
        Require(app.PlayerEditDraft.EngineProfileId == "usi", "Shared selection returns to the existing entry editor");
        app.OpenCgosGtpEngineSelectionDialog(KifuwarabeGo2026.Reference.PlayDomain.Go.GoStone.Black);
        app.SelectGtpEngineDialogItem(0);
        Require(app.GetEngineSelector().Selected?.Properties.Field("app").ReadOnly == true && app.GetEngineSelector().CanUse &&
            app.GetEngineSelector().Selected?.Status == "GTP 未確認", "CGOS supplies its own protocol status and permits unverified engines");
        app.IsCgosEngineProtocolChecking = true;
        Require(!app.GetEngineSelector().CanUse, "CGOS compatibility loading blocks shared confirmation");
    }

    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
