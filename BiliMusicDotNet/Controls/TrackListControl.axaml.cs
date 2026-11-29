using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using BiliMusicDotNet.ViewModels;

namespace BiliMusicDotNet.Controls;

/// <summary>共享歌曲列表控件：只绑视图模型，不自己发请求。</summary>
public partial class TrackListControl : UserControl
{
    private static readonly TimeSpan LoadMoreThrottle = TimeSpan.FromMilliseconds(200);
    private const double LoadMoreThreshold = 200;

    /// <summary>供行模板访问列表命令的强类型入口。</summary>
    public static readonly DirectProperty<TrackListControl, TrackListViewModel?> ViewModelProperty =
        AvaloniaProperty.RegisterDirect<TrackListControl, TrackListViewModel?>(
            nameof(ViewModel),
            control => control.ViewModel);

    private TrackListViewModel? _viewModel;
    private ScrollViewer? _scrollViewer;
    private DateTime _lastLoadRequest = DateTime.MinValue;

    public TrackListControl()
    {
        InitializeComponent();
        LayoutUpdated += OnLayoutUpdated;
    }

    /// <summary>列表视图模型。</summary>
    public TrackListViewModel? ViewModel => _viewModel;

    /// <inheritdoc />
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        SetAndRaise(ViewModelProperty, ref _viewModel, DataContext as TrackListViewModel);
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_scrollViewer is not null)
        {
            _scrollViewer.ScrollChanged -= OnScrollChanged;
            _scrollViewer = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayoutUpdated(object? sender, EventArgs e) => AttachScrollViewer();

    /// <summary>列表模板里的 ScrollViewer 在布局后才出现，这里只挂一次。</summary>
    private void AttachScrollViewer()
    {
        if (_scrollViewer is not null)
        {
            return;
        }

        var candidate = this.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
        if (candidate is null)
        {
            return;
        }

        _scrollViewer = candidate;
        _scrollViewer.ScrollChanged += OnScrollChanged;
    }

    private void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (_scrollViewer is null || _viewModel is null)
        {
            return;
        }

        var remaining = _scrollViewer.Extent.Height - (_scrollViewer.Offset.Y + _scrollViewer.Viewport.Height);
        if (remaining >= LoadMoreThreshold)
        {
            return;
        }

        // 200 毫秒节流：一次滚动只发一次加载请求。
        var now = DateTime.UtcNow;
        if (now - _lastLoadRequest < LoadMoreThrottle)
        {
            return;
        }

        _lastLoadRequest = now;
        if (_viewModel.LoadMoreCommand.CanExecute(null))
        {
            _viewModel.LoadMoreCommand.Execute(null);
        }
    }
}
