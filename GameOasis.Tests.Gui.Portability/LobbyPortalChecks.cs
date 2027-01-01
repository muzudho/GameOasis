namespace KifuwarabeGo2026.Tests.GameOasis.Gui.Portability;

using System;
using System.Linq;
using Microsoft.Xna.Framework;
using KifuwarabeGo2026.LobbyGui.Application;
using KifuwarabeGo2026.LobbyGui.MonoGame;
using KifuwarabeGo2026.GameOasis.Gui.Presentation.Pages.Title;

internal static class LobbyPortalChecks
{
    public static void Run()
    {
        var navigation = new LobbyNavigationController(GoLobbyCatalog.Pages);
        var input = new LobbyHomeInputCoordinator(navigation, GoLobbyCatalog.HomeItems, GoLobbyCatalog.Hints);
        var home = input.Home;
        Check(home.Catalog.Count == 4 && home.PageCount == 1 && !home.CanPrevious && !home.CanNext, "Default catalog and disabled pager");
        Check(!input.ChangePage(-1) && !input.ChangePage(1), "Single page must not move");
        var actions = new[] { GoLobbyActions.OpenLocalMatch, GoLobbyActions.OpenOnlineMatch,
            GoLobbyActions.OpenCaptureGame, GoLobbyActions.OpenReferenceGo };
        var layout = new TitleScreenLayoutAdapter(home);
        Check(home.Catalog[0].BeforeLocalApplications && home.Catalog.Skip(1).All(item => !item.BeforeLocalApplications),
            "The game integration declares which item precedes local applications");
        for (var slot = 0; slot < 4; slot++)
        {
            Check(layout.GetItemBounds(home.Catalog[slot].Target) == LobbyPortalLayout.Card(slot),
                "The catalog defines the legacy Home card geometry");
            input.OpenHome();
            var target = TitleScreen.Default.GetHomeTargetHit(LobbyPortalLayout.Card(slot).Center, home);
            Check(target == home.Select(slot) && input.Activate(target!) == actions[slot], "Visible card must activate its intended entry");
        }
        Check(input.CurrentPage == LobbyPage.Home, "Reference Go must not navigate to the intermediate catalog");
        var expanded = home.Catalog.Concat(home.Catalog.Take(2)).ToArray();
        var paged = new LobbyHomeInputCoordinator(new LobbyNavigationController(GoLobbyCatalog.Pages), expanded);
        Check(paged.Home.CanNext && paged.ChangePage(1) && paged.Home.PageIndex == 1 && paged.Home.VisibleItems.Count == 2,
            "Six items need a second page with two visible items");
        Check(!paged.Home.CanNext && paged.Home.CanPrevious && !paged.ChangePage(1), "Last page boundary");
        Check(TitleScreen.Default.GetHomeTargetHit(LobbyPortalLayout.Card(0).Center, paged.Home) == expanded[4].Target &&
            TitleScreen.Default.GetHomeTargetHit(LobbyPortalLayout.Card(2).Center, paged.Home) is null, "Hidden slots must not activate old entries");
        Check(paged.ChangePage(-1) && paged.Home.PageIndex == 0, "Previous page");
        paged.Activate(GoLobbyTargets.CaptureGame);
        Check(!paged.ChangePage(1), "Pager must not operate on child pages");
        var empty = LobbyHomePresenter.Create(99, []);
        Check(empty.PageIndex == 0 && empty.PageCount == 1 && empty.VisibleItems.Count == 0 && empty.Select(0) is null, "Empty catalog");
        Check(home.Select(-1) is null && home.Select(4) is null, "Invalid visible index");

        // A game that the lobby assembly has never seen can declare its page and action.
        const string externalPage = "example.external.page";
        const string externalAction = "example.external.open";
        const string externalTarget = "example.external.card";
        var genericNavigation = new LobbyNavigationController();
        var emptyInput = new LobbyHomeInputCoordinator(genericNavigation);
        Check(emptyInput.Home.Catalog.Count == 0 && !genericNavigation.TryOpenCasualApp(0) &&
            emptyInput.Activate(externalTarget) == LobbyHomeAction.None, "The common lobby has no bundled game catalog");
        var externalPresentation = new LobbyCasualAppPresentation(externalPage, "External game", "EXTERNAL",
            "HOME > EXTERNAL", LobbyCasualAppContent.ComingSoon, "READY", "Example");
        var externalCard = new LobbyHomeItem(externalTarget, "External game", "Example", LobbyHomeAccent.Platform)
            { ActionId = externalAction, PageId = externalPage };
        var externalInput = new LobbyHomeInputCoordinator(new LobbyNavigationController([externalPresentation]), [externalCard]);
        Check(externalInput.Activate(externalTarget) == externalAction && externalInput.CurrentPage == externalPage &&
            LobbyScreenPresenter.Create(externalInput.CurrentPage, [], externalInput.Home, externalInput.CurrentCasualPage).CasualApp == externalPresentation,
            "The lobby routes an externally registered page and action using only their IDs");
        externalInput.OpenHome();
        externalInput.SetCatalog([]);
        Check(externalInput.Activate(externalTarget) == LobbyHomeAction.None, "Removing a card also removes its action");
        Check(emptyInput.Activate(GoLobbyTargets.LocalMatch) == LobbyHomeAction.None,
            "The common lobby cannot activate a Go card without its registration");

        VerifyCommandMenu(home: true);
        VerifyCommandMenu(home: false);
        var controls = new[] { LobbyPortalLayout.Engine, LobbyPortalLayout.Entry, LobbyPortalLayout.Connectors, LobbyPortalLayout.Settings,
            LobbyPortalLayout.ActionSelector, LobbyPortalLayout.ExecuteAction, LobbyPortalLayout.Previous, LobbyPortalLayout.Next }
            .Concat(Enumerable.Range(0, 4).Select(LobbyPortalLayout.Card)).ToArray();
        for (var i = 0; i < controls.Length; i++)
        {
            Check(LobbyPortalLayout.Panel.Contains(controls[i]), "Controls must stay in portal bounds");
            for (var j = i + 1; j < controls.Length; j++) Check(!controls[i].Intersects(controls[j]), "Portal controls must not overlap");
        }
        Check(TitleScreen.Default.GetHomeTargetHit(new Point(1810, 990)) is null, "Old settings corner must not activate a card");
    }

    private static void VerifyCommandMenu(bool home)
    {
        var menu = new LobbyCommandMenu();
        var selector = LobbyCommandMenu.Selector(home);
        var run = LobbyCommandMenu.Execute(home);
        Check(!selector.Intersects(run) && menu.Selected == LobbyCommand.Restart && !menu.IsOpen, "Default restart selection");
        Check(!menu.TryClick(Point.Zero, home, out _), "Closed menu leaves other buttons available");
        foreach (var action in new[] { LobbyCommand.Restart, LobbyCommand.UpdateInstaller, LobbyCommand.OpenInstaller })
        {
            var row = LobbyCommandMenu.Row(home, (int)action);
            Check(row.Y >= 0 && row.Bottom <= 1080 && !row.Intersects(selector) && !row.Intersects(run), "Menu row bounds");
            Check(menu.TryClick(selector.Center, home, out var opening) && menu.IsOpen && opening is null, "Open selector");
            Check(menu.TryClick(row.Center, home, out var pick) && pick is null && !menu.IsOpen && menu.Selected == action,
                "Selecting a command must not execute it");
            Check(menu.TryClick(run.Center, home, out var command) && command == action, "Run must execute only the selected command");
        }
        menu.TryClick(selector.Center, home, out _);
        Check(menu.TryClick(LobbyPortalLayout.Card(0).Center, home, out var outside) && outside is null && !menu.IsOpen,
            "Dismissing must not open a card behind the menu");
        menu.TryClick(selector.Center, home, out _);
        menu.Close();
        Check(!menu.IsOpen && menu.Selected == LobbyCommand.OpenInstaller, "Escape preserves the previous choice");
    }

    private static void Check(bool value, string message)
    { if (!value) throw new InvalidOperationException("Lobby portal: " + message); }
}
