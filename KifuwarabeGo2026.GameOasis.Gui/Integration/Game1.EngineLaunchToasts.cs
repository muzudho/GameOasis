namespace KifuwarabeGo2026.GameOasis.Gui;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using global::GameOasis.Shared.EngineSelector;
using KifuwarabeGo2026.GameOasis.Gui.Infrastructure.Logging;
using Microsoft.Xna.Framework;

public partial class Game1
{
    private const int MaxVisibleEngineLaunchToasts = 4;
    private const double EngineLaunchToastSeconds = 5;
    private EngineLaunchInbox? _engineLaunchInbox;
    private double _nextEngineLaunchPoll;
    private sealed record EngineLaunchToast(EngineLaunchNotice Notice, double? ExpiresAt);
    private readonly List<EngineLaunchToast> _engineLaunchToasts = [];

    private void UpdateEngineLaunchToasts()
    {
        if (_engineLaunchInbox is null) return;
        _engineLaunchToasts.RemoveAll(item => item.ExpiresAt <= _inputClockSeconds);
        if (_inputClockSeconds >= _nextEngineLaunchPoll)
        {
            _nextEngineLaunchPoll = _inputClockSeconds + .25;
            foreach (var notice in _engineLaunchInbox.ReadPending())
            {
                GuiOperationLog.App("Engine launch " + notice.Phase, notice.Executable);
                var index = _engineLaunchToasts.FindIndex(item => item.Notice.Id == notice.Id);
                if (index < 0) _engineLaunchToasts.Add(new(notice, null));
                else if ((int)notice.Phase > (int)_engineLaunchToasts[index].Notice.Phase)
                    _engineLaunchToasts[index] = new(notice,
                        _engineLaunchToasts[index].ExpiresAt.HasValue ? _inputClockSeconds + EngineLaunchToastSeconds : null);
            }
        }
        for (var i = 0; i < Math.Min(_engineLaunchToasts.Count, MaxVisibleEngineLaunchToasts); i++)
            if (!_engineLaunchToasts[i].ExpiresAt.HasValue)
                _engineLaunchToasts[i] = _engineLaunchToasts[i] with { ExpiresAt = _inputClockSeconds + EngineLaunchToastSeconds };
    }

    private void DrawEngineLaunchToasts()
    {
        if (_presentationServices is not { } presentation || _engineLaunchToasts.Count == 0) return;
        var draw = presentation.Stationery;
        draw.Begin();
        var index = 0;
        foreach (var toast in _engineLaunchToasts.Take(MaxVisibleEngineLaunchToasts))
        {
            var notice = toast.Notice;
            var color = notice.Phase switch
            {
                EngineLaunchPhase.Started => new Color(116, 229, 190),
                EngineLaunchPhase.Failed => new Color(255, 145, 130),
                _ => new Color(255, 205, 115),
            };
            var title = notice.Phase switch
            {
                EngineLaunchPhase.Started => "思考エンジンを起動しました",
                EngineLaunchPhase.Failed => "思考エンジンを起動できませんでした",
                _ => "思考エンジンを起動中…",
            };
            var bounds = new Rectangle(1210, 22 + index++ * 108, 680, 98);
            draw.FillRectangle(new Rectangle(bounds.X + 5, bounds.Y + 5, bounds.Width, bounds.Height), new Color(0, 0, 0, 155));
            draw.FillRectangle(bounds, new Color(23, 33, 39, 245));
            draw.DrawRectangle(bounds, 2, new Color(61, 95, 100));
            draw.FillRectangle(new Rectangle(bounds.X, bounds.Y, 7, bounds.Height), color);
            draw.DrawDynamicText(title, new Rectangle(bounds.X + 23, bounds.Y + 7, bounds.Width - 43, 39), color, .48f);
            var name = Path.GetFileName(notice.Executable);
            var folder = Path.GetFileName(Path.GetDirectoryName(notice.Executable));
            var label = string.IsNullOrEmpty(folder) ? name : folder + " / " + name;
            draw.DrawDynamicText(label, new Rectangle(bounds.X + 23, bounds.Y + 48, bounds.Width - 43, 40), Color.White, .42f);
        }
        draw.End();
    }
}
