using global::StationeryUI.Windows;
namespace KifuwarabeGo2026.GameOasis.Gui;

using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Windows;
using System;
using KifuwarabeGo2026.GameOasis.Gui.Application;

internal static class Program
{
    [System.STAThread]
    private static void Main(string[] args)
    {
        KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Configure(args);
        if (args is [LeagueScheduleWorker.Command])
        {
            ApplicationErrorLog.Initialize(DateTimeOffset.Now);
            try { LeagueScheduleWorker.RunAsync().GetAwaiter().GetResult(); }
            catch (Exception error)
            {
                ApplicationErrorLog.Write("EVENT SCHEDULE", "The schedule worker stopped.", error);
                Environment.ExitCode = 1;
            }
            return;
        }

        if (args is ["--event-schedule"])
        {
            using var window = new EventScheduleWindow();
            window.Run();
            return;
        }

        if (args is ["--local-league", var requestPath])
        {
            LocalLeagueWindow.Run(requestPath);
            return;
        }

        if (args is [global::GameOasis.Shared.LocalApplications.LeagueGameRequest.Command, var leagueJob])
        {
            Environment.ExitCode = PlayRoomHostRegistry.ForwardLegacyLeagueMatch(leagueJob);
            return;
        }

        var restart = false;
        var startedAt = DateTimeOffset.Now;
        GuiOperationLog.Initialize(startedAt);
        ApplicationErrorLog.Initialize(startedAt);
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            ApplicationErrorLog.Write("UNHANDLED EXCEPTION", "An unhandled application error occurred.", args.ExceptionObject as Exception);
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
            ApplicationErrorLog.Write("UNOBSERVED TASK EXCEPTION", "An unobserved task error occurred.", args.Exception);

        try
        {
            GuiOperationLog.App("Application session started");
            using var engineLaunchInbox = OpenEngineLaunchInbox();
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                try { LeagueScheduleWorker.EnsureStarted(); }
                catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
                { ApplicationErrorLog.Write("EVENT SCHEDULE", "The schedule worker could not start.", error); }
            });
            var platformExecutableService = new WindowsPlatformExecutableService();
            using var textCompositionService = new WindowsTextCompositionService();
            using var game = new Game1(
                new WindowsClipboardService(),
                textCompositionService,
                new WindowsFileDialogService(),
                new WindowsDesktopLauncher(),
                new WindowsTextRasterizer(),
                new WindowsWindowIconService(),
                new WindowsInitialWindowLayoutService(),
                platformExecutableService,
                new WindowsWindowScreenshotService(),
                new WindowsInstallerMaintenanceService(),
                PlayRoomHostRegistry.CreateLauncher(),
                WindowsWifiConnection.Read,
                new LeagueApplicationLifecycle(), engineLaunchInbox);
            textCompositionService.Attach(game.Window.Handle);
            try
            {
                game.Run();
                restart = game.RestartAfterExit;
            }
            finally
            {
                textCompositionService.Detach();
            }
        }
        catch (Exception ex)
        {
            ApplicationErrorLog.Write("FATAL ERROR", "The application terminated because of an error.", ex);
            throw;
        }
        finally
        {
            GuiOperationLog.Close();
        }
        // The old lobby must release its resume lease and engine inbox before the next lobby starts.
        if (restart)
        {
            try { LobbyProcessLauncher.Restart(); }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or
                InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                ApplicationErrorLog.Write("RESTART", "Failed to restart Game Oasis.", error);
                System.Windows.Forms.MessageBox.Show("ゲームオアシスを再起動できませんでした。\n" + error.Message +
                    "\nショートカットから起動してください。", "Game Oasis", System.Windows.Forms.MessageBoxButtons.OK,
                    System.Windows.Forms.MessageBoxIcon.Error);
            }
        }
    }

    private static global::GameOasis.Shared.EngineSelector.EngineLaunchInbox? OpenEngineLaunchInbox()
    {
        try
        {
            return new(global::System.IO.Path.Combine(KifuwarabeGo2026.GameOasis.Application.Runtime.LobbyDataDirectory.Root,
                "LocalApplications", "EngineLaunchNotifications"));
        }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException)
        {
            ApplicationErrorLog.Write("ENGINE LAUNCH NOTIFICATIONS", "Could not open the engine launch inbox.", error);
            return null;
        }
    }
}
