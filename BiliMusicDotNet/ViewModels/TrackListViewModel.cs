using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using BiliMusicDotNet.Abstracts;
using BiliMusicDotNet.Models.Errors;
using BiliMusicDotNet.Models.Music;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BiliMusicDotNet.ViewModels;

/// <summary>
/// 共享歌曲列表：分页加载、按 BV 去重、错误分类、先判取消，以及播放 / 入队 / 下一首 / 播放全部。
/// </summary>
public sealed partial class TrackListViewModel : ViewModelBase, IDisposable
{
    private readonly ITrackListSource _source;
    private readonly IMusicService _music;
    private readonly ICoverImageService _covers;
    private readonly IUiDispatcher _ui;
    private readonly IToastService _toast;
    private readonly IMusicDetailLauncher _details;
    private readonly TrackListOptions _options;

    private CancellationTokenSource _cts = new();
    private Task? _inflightFirstPage;
    private int _lastLoadedPage;
    private int _failedPage;
    private bool _failurePaused;
    private bool _disposed;
    private BiliErrorKind _lastErrorKind = BiliErrorKind.None;

    /// <summary>由调用方按数据源手动构造；列表页不是单例。</summary>
    public TrackListViewModel(
        ITrackListSource source,
        IMusicService music,
        ICoverImageService covers,
        IUiDispatcher ui,
        IToastService toast,
        IMusicDetailLauncher details,
        TrackListOptions? options = null)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _music = music ?? throw new ArgumentNullException(nameof(music));
        _covers = covers ?? throw new ArgumentNullException(nameof(covers));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _toast = toast ?? throw new ArgumentNullException(nameof(toast));
        _details = details ?? throw new ArgumentNullException(nameof(details));
        _options = options ?? new TrackListOptions();

        CurrentBvid = _music.Current?.Bvid;

        LoadFirstPageCommand = new AsyncRelayCommand(() => LoadFirstPageAsync(), () => !IsLoading);
        LoadMoreCommand = new AsyncRelayCommand(LoadMoreAsync, () => !IsLoading && HasMore && !_failurePaused);
        PlayCommand = new AsyncRelayCommand<TrackRowViewModel>(PlayAsync);
        EnqueueCommand = new AsyncRelayCommand<TrackRowViewModel>(EnqueueAsync);
        PlayNextCommand = new AsyncRelayCommand<TrackRowViewModel>(PlayNextAsync);
        OpenDetailCommand = new AsyncRelayCommand<TrackRowViewModel>(OpenDetailAsync);
        PlayAllCommand = new AsyncRelayCommand(PlayAllAsync, () => Items.Count > 0);
        CancelCommand = new RelayCommand(Cancel);
        RetryCommand = new RelayCommand(Retry, () => !IsLoading);

        Items.CollectionChanged += OnItemsChanged;
        _music.StateChanged += OnMusicStateChanged;
    }

    /// <summary>列表行；按加载顺序追加。</summary>
    public ObservableCollection<TrackRowViewModel> Items { get; } = [];

    /// <summary>空态文案，转发数据源。</summary>
    public string EmptyText => _source.EmptyText;

    /// <summary>到底文案，转发选项。</summary>
    public string EndOfListText => _options.EndOfListText;

    /// <summary>是否显示"加入队列"。</summary>
    public bool ShowEnqueue => _options.ShowEnqueue;

    /// <summary>是否显示"下一首播放"。</summary>
    public bool ShowPlayNext => _options.ShowPlayNext;

    /// <summary>是否显示"详情"。</summary>
    public bool ShowDetail => _options.ShowDetail;

    /// <summary>是否正在加载。</summary>
    [ObservableProperty]
    private bool _isLoading;

    /// <summary>是否还有下一页。</summary>
    [ObservableProperty]
    private bool _hasMore;

    /// <summary>结果总数；来自最近一次成功的页。</summary>
    [ObservableProperty]
    private int? _totalCount;

    /// <summary>页面级错误文案；无错误时为 <see langword="null"/>。</summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>当前播放曲目 BV 号。</summary>
    [ObservableProperty]
    private string? _currentBvid;

    /// <summary>加载完成、无错误且没有行时为真。</summary>
    public bool IsEmpty => !IsLoading && Items.Count == 0 && ErrorMessage is null;

    /// <summary>最近一次失败的错误分类；从未失败时为 <see cref="BiliErrorKind.None"/>。</summary>
    public BiliErrorKind LastErrorKind => _lastErrorKind;

    /// <summary>是否有页面级错误。</summary>
    public bool HasError => ErrorMessage is not null;

    /// <summary>加载完成、没有更多且有行时为真。</summary>
    public bool ShowEndOfList => !IsLoading && !HasMore && Items.Count > 0;

    /// <summary>加载首页。</summary>
    public IAsyncRelayCommand LoadFirstPageCommand { get; }

    /// <summary>加载下一页；失败后暂停自动加载。</summary>
    public IAsyncRelayCommand LoadMoreCommand { get; }

    /// <summary>播放一行。</summary>
    public IAsyncRelayCommand<TrackRowViewModel> PlayCommand { get; }

    /// <summary>把一行加入队列末尾。</summary>
    public IAsyncRelayCommand<TrackRowViewModel> EnqueueCommand { get; }

    /// <summary>把一行插到当前曲之后。</summary>
    public IAsyncRelayCommand<TrackRowViewModel> PlayNextCommand { get; }

    /// <summary>打开一行的详情页。</summary>
    public IAsyncRelayCommand<TrackRowViewModel> OpenDetailCommand { get; }

    /// <summary>播放全部；永远替换待播放列表。</summary>
    public IAsyncRelayCommand PlayAllCommand { get; }

    /// <summary>取消进行中的请求并解除暂停状态。</summary>
    public IRelayCommand CancelCommand { get; }

    /// <summary>重试最近一次失败的加载。</summary>
    public IRelayCommand RetryCommand { get; }

    /// <summary>加载首页的可等待入口；与命令共享同一份进行中的任务。</summary>
    public Task LoadFirstPageAsync(CancellationToken cancellationToken = default)
    {
        if (_inflightFirstPage is { IsCompleted: false } running)
        {
            return running;
        }

        _inflightFirstPage = RunFirstPageAsync(cancellationToken);
        return _inflightFirstPage;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _music.StateChanged -= OnMusicStateChanged;
        Items.CollectionChanged -= OnItemsChanged;
        _cts.Cancel();
        _cts.Dispose();
    }

    private async Task RunFirstPageAsync(CancellationToken cancellationToken)
    {
        _failurePaused = false;
        _failedPage = 0;
        await LoadPageAsync(1, reset: true, cancellationToken).ConfigureAwait(false);
    }

    private async Task LoadMoreAsync()
    {
        if (_failurePaused || !HasMore || IsLoading)
        {
            return;
        }

        await LoadPageAsync(_lastLoadedPage + 1, reset: false, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task LoadPageAsync(int page, bool reset, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _cts.Token);
        var token = linked.Token;

        await OnUiAsync(() =>
        {
            IsLoading = true;
            ErrorMessage = null;
        }).ConfigureAwait(false);

        try
        {
            var slice = await _source.LoadPageAsync(page, token).ConfigureAwait(false);

            // 先判取消、再处理结果：页面主动取消既不算失败，也不动已有列表。
            if (token.IsCancellationRequested || _disposed)
            {
                return;
            }

            await OnUiAsync(() => ApplyPage(page, reset, slice, token)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // 页面主动取消：不写 ErrorMessage、不改 LastErrorKind、不清空已有列表。
        }
        catch (Exception ex)
        {
            if (token.IsCancellationRequested || _disposed)
            {
                return;
            }

            await OnUiAsync(() => ApplyFailure(page, ex, token)).ConfigureAwait(false);
        }
        finally
        {
            await OnUiAsync(() => IsLoading = false).ConfigureAwait(false);
        }
    }

    /// <summary>数据源在线程池返回后，结果必须回到界面线程再写入集合与绑定属性。</summary>
    private void ApplyPage(int page, bool reset, TrackListPage slice, CancellationToken token)
    {
        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        if (reset)
        {
            Items.Clear();
        }

        _lastLoadedPage = page;
        HasMore = slice.HasMore;
        if (slice.TotalCount is { } total)
        {
            TotalCount = total;
        }

        Append(slice.Items);
    }

    private void ApplyFailure(int page, Exception exception, CancellationToken token)
    {
        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        ErrorMessage = BiliErrorMessages.Describe(exception);
        _lastErrorKind = BiliErrorMessages.Classify(exception);
        OnPropertyChanged(nameof(LastErrorKind));
        _failurePaused = true;
        _failedPage = page;
    }

    private Task OnUiAsync(Action action)
        => _ui.InvokeAsync(() =>
        {
            action();
            return Task.CompletedTask;
        });

    private void Append(IReadOnlyList<MusicTrack> tracks)
    {
        var known = new HashSet<string>(Items.Select(row => row.Bvid), StringComparer.Ordinal);
        foreach (var track in tracks)
        {
            if (!known.Add(track.Bvid))
            {
                continue;
            }

            var row = new TrackRowViewModel(track)
            {
                IsCurrent = string.Equals(track.Bvid, CurrentBvid, StringComparison.Ordinal),
            };

            Items.Add(row);
            _ = LoadCoverAsync(row);
        }
    }

    private async Task LoadCoverAsync(TrackRowViewModel row)
    {
        if (row.CoverUri is null)
        {
            return;
        }

        Bitmap? bitmap;
        try
        {
            bitmap = await _covers.GetAsync(row.CoverUri).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // 封面只是展示要素：取图失败不影响列表可用。
            return;
        }

        if (bitmap is null || _disposed)
        {
            return;
        }

        _ui.Post(() => row.Cover = bitmap);
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowEndOfList));
        PlayAllCommand.NotifyCanExecuteChanged();
    }

    private void OnMusicStateChanged(object? sender, MusicStateChangedEventArgs e)
    {
        var bvid = e.Current?.Bvid;
        _ui.Post(() => ApplyCurrentBvid(bvid));
    }

    private void ApplyCurrentBvid(string? bvid)
    {
        if (_disposed)
        {
            return;
        }

        CurrentBvid = bvid;
        foreach (var row in Items)
        {
            row.IsCurrent = string.Equals(row.Bvid, bvid, StringComparison.Ordinal);
        }
    }

    private async Task PlayAsync(TrackRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        await RunCommandAsync(async () => { await _music.PlayMusicAsync(row.Bvid).ConfigureAwait(false); })
            .ConfigureAwait(false);
    }

    private async Task EnqueueAsync(TrackRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        await RunCommandAsync(async () => { await _music.InsertMusicsAsync([row.Bvid]).ConfigureAwait(false); })
            .ConfigureAwait(false);
    }

    private async Task PlayNextAsync(TrackRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        var queued = await RunCommandAsync<bool>(() => _music.QueueNextAsync(row.Bvid)).ConfigureAwait(false);
        if (queued is true)
        {
            _toast.Show("已加入下一首", ToastKind.Success);
        }
    }

    private async Task OpenDetailAsync(TrackRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        await RunCommandAsync(async () => { await _details.OpenAsync(row.Track).ConfigureAwait(false); })
            .ConfigureAwait(false);
    }

    private async Task PlayAllAsync()
    {
        if (Items.Count == 0)
        {
            return;
        }

        var tracks = await RunCommandAsync<IReadOnlyList<MusicTrack>>(async () =>
        {
            if (_options.PlayAllLoadsAllPages)
            {
                return await _source.LoadAllAsync(null, _cts.Token).ConfigureAwait(false);
            }

            return Items.Select(item => item.Track).ToArray();
        }).ConfigureAwait(false);

        if (tracks is null || tracks.Count == 0)
        {
            return;
        }

        var replaced = await RunCommandAsync(async () =>
        {
            await _music.ReplacePlaylistAsync(tracks.Select(track => track.Bvid)).ConfigureAwait(false);
            return true;
        }).ConfigureAwait(false);

        if (replaced is true)
        {
            _toast.Show("已替换待播放列表", ToastKind.Success);
        }
    }

    /// <summary>命令型调用统一兜底：失败转成提示，异常不留给 AsyncRelayCommand。</summary>
    private async Task<T?> RunCommandAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ShowCommandError(ex);
            return default;
        }
    }

    private async Task RunCommandAsync(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ShowCommandError(ex);
        }
    }

    private void ShowCommandError(Exception exception)
        => _ui.Post(() => _toast.Show(BiliErrorMessages.Describe(exception), ToastKind.Error));

    private void Cancel()
    {
        _failurePaused = false;
        _failedPage = 0;
        ErrorMessage = null;
        _lastErrorKind = BiliErrorKind.None;
        OnPropertyChanged(nameof(LastErrorKind));

        var replacement = new CancellationTokenSource();
        var previous = Interlocked.Exchange(ref _cts, replacement);
        previous.Cancel();
        previous.Dispose();
    }

    private void Retry()
    {
        if (IsLoading)
        {
            return;
        }

        _failurePaused = false;
        var page = _failedPage <= 0 ? 1 : _failedPage;
        _ = LoadPageAsync(page, reset: page == 1, CancellationToken.None);
    }

    private void UpdateCommandStates()
    {
        LoadFirstPageCommand.NotifyCanExecuteChanged();
        LoadMoreCommand.NotifyCanExecuteChanged();
        RetryCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsLoadingChanged(bool value)
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ShowEndOfList));
        UpdateCommandStates();
    }

    partial void OnHasMoreChanged(bool value) => OnPropertyChanged(nameof(ShowEndOfList));

    partial void OnErrorMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasError));
    }
}
