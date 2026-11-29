using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Layout;

namespace BiliMusicDotNet.Controls.Toast;

/// <summary>
/// 安卓 Toast 宿主：CherylUI 主题下自绘的浮层，3 秒后自动消失，不抢焦点、不挡操作。
/// </summary>
public sealed class CherylToastPresenter : Panel
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(3);

    private readonly Border _bubble;
    private readonly TextBlock _text;
    private DispatcherTimer? _timer;

    public CherylToastPresenter()
    {
        IsHitTestVisible = false;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Bottom;
        Margin = new Thickness(24, 0, 24, LayoutMetrics.AndroidIslandHeight + LayoutMetrics.IslandGap);

        _text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brushes.White,
            FontSize = 14,
        };

        _bubble = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#CC1F1F1F")),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 10),
            Child = _text,
            IsHitTestVisible = false,
        };

        Children.Add(_bubble);
        IsVisible = false;
    }

    /// <summary>显示一条提示并在 3 秒后自动收起。</summary>
    public void Show(string message, ToastKind kind)
    {
        _text.Text = message;
        _bubble.Background = new SolidColorBrush(kind switch
        {
            ToastKind.Success => Color.Parse("#CC17663A"),
            ToastKind.Warning => Color.Parse("#CC7A4B00"),
            ToastKind.Error => Color.Parse("#CC9E2B25"),
            _ => Color.Parse("#CC1F1F1F"),
        });

        IsVisible = true;

        _timer?.Stop();
        _timer = new DispatcherTimer { Interval = Duration };
        _timer.Tick += OnTimerTick;
        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        _timer?.Stop();
        _timer = null;
        IsVisible = false;
    }
}
