using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BiliMusicDotNet.Models.Navigation;
using CommunityToolkit.Mvvm.Input;

namespace BiliMusicDotNet.Desktop.Controls;

/// <summary>
/// 桌面端左侧导航栏 + 右侧内容区
/// </summary>
/// <remarks>
/// 只依赖 <see cref="NavItem"/> 这一份共享数据模型，不认识任何具体页面；
/// 视图经 <c>Application.DataTemplates</c> 中的 <c>ViewLocator</c> 解析。
/// 分段规则、动画规格与样式常量见 <c>docs/UI/导航控件文档.md</c>。
/// </remarks>
public partial class DesktopSideNavControl : UserControl
{
    /// <summary>指示器淡出 / 淡入的等待时长。</summary>
    private const int FadePhaseDelayMs = 220;

    /// <summary>指示器平移的过渡时长。</summary>
    private const int TranslateDurationMs = 220;

    /// <summary>指示器视觉高度，用于把图标顶边修正为指示器顶边。</summary>
    private const double IndicatorHeight = 48;

    /// <summary>导航项数量上限，防止异常数据撑爆位置缓存。</summary>
    private const int MaxNavItems = 64;

    /// <summary>覆盖页关闭后，多快到来的索引变化仍算"覆盖页引发的切换"。</summary>
    private const int OverlayReleaseSuppressMs = 400;

    /// <summary>导航项集合，控件按项的 <see cref="NavItem.Group"/> 自行分上方 B 组与底部 A 组渲染。</summary>
    public static readonly StyledProperty<ObservableCollection<NavItem>> ItemsResourceProperty =
        AvaloniaProperty.Register<DesktopSideNavControl, ObservableCollection<NavItem>>(
            nameof(ItemsResource), new ObservableCollection<NavItem>());

    /// <summary>导航项外观模板；不设置时用控件内置的纯图标模板。</summary>
    public static readonly StyledProperty<IDataTemplate?> ItemTemplateProperty =
        AvaloniaProperty.Register<DesktopSideNavControl, IDataTemplate?>(nameof(ItemTemplate));

    /// <summary>
    /// 当前选中项的全局索引，按「上方 B 组 → 底部 A 组」顺序拼接计数，默认 0。
    /// </summary>
    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<DesktopSideNavControl, int>(
            nameof(SelectedIndex), 0,
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>当前选中项，可写；不属于导航项集合的项按外部选中处理。</summary>
    public static readonly DirectProperty<DesktopSideNavControl, NavItem?> SelectedItemProperty =
        AvaloniaProperty.RegisterDirect<DesktopSideNavControl, NavItem?>(
            nameof(SelectedItem),
            o => o.SelectedItem,
            (o, value) => o.SelectedItem = value,
            defaultBindingMode: BindingMode.TwoWay);

    /// <summary>覆盖层当前显示的页面；由外壳绑定。</summary>
    public static readonly StyledProperty<object?> OverlayContentProperty =
        AvaloniaProperty.Register<DesktopSideNavControl, object?>(nameof(OverlayContent));

    /// <summary>覆盖层是否打开；打开时压掉导航高亮与指示器。</summary>
    public static readonly StyledProperty<bool> IsOverlayOpenProperty =
        AvaloniaProperty.Register<DesktopSideNavControl, bool>(nameof(IsOverlayOpen));

    /// <summary>"同项再点击"时执行的命令；由外壳绑到关闭覆盖层。</summary>
    public static readonly StyledProperty<ICommand?> RepeatedSelectionCommandProperty =
        AvaloniaProperty.Register<DesktopSideNavControl, ICommand?>(nameof(RepeatedSelectionCommand));

    private readonly ObservableCollection<NavItem> _groupBItems = new();
    private readonly ObservableCollection<NavItem> _groupAItems = new();
    private readonly Dictionary<int, double> _indicatorOffsets = new();
    private NavItem? _selectedItem;
    private NavItem? _pendingSelectedItem;
    private bool _hasExternalSelection;
    private bool _isOverlayOpen;
    private bool _isHandlingIndexChange;
    private long _suppressIndicatorUntil;
    private CancellationTokenSource? _animationCts;
    private double _lastHeight;

    public DesktopSideNavControl()
    {
        InitializeComponent();

        SelectItemCommand = new RelayCommand<NavItem?>(SelectItem);
        GroupBItems.ItemsSource = _groupBItems;
        GroupAItems.ItemsSource = _groupAItems;
        LayoutUpdated += OnLayoutUpdated;

        // 内置模板默认生效，外部设置 ItemTemplate 即覆盖。
        ItemTemplate = (IDataTemplate?)Resources["DefaultNavItemTemplate"];
    }

    /// <summary>导航项集合，控件按项的 <see cref="NavItem.Group"/> 自行分上方 B 组与底部 A 组渲染。</summary>
    public ObservableCollection<NavItem> ItemsResource
    {
        get => GetValue(ItemsResourceProperty);
        set => SetValue(ItemsResourceProperty, value);
    }

    /// <summary>导航项外观模板；不设置时用控件内置的纯图标模板。</summary>
    public IDataTemplate? ItemTemplate
    {
        get => GetValue(ItemTemplateProperty);
        set => SetValue(ItemTemplateProperty, value);
    }

    /// <summary>
    /// 当前选中项的全局索引，按「上方 B 组 → 底部 A 组」顺序拼接计数。
    /// 越界值不抛异常，仅表现为无选中项。
    /// </summary>
    public int SelectedIndex
    {
        get => GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    /// <summary>当前选中项，可写；不属于导航项集合的项按外部选中处理。</summary>
    public NavItem? SelectedItem
    {
        get => _selectedItem;
        set => SetSelectedItem(value);
    }

    /// <summary>覆盖层当前显示的页面。</summary>
    public object? OverlayContent
    {
        get => GetValue(OverlayContentProperty);
        set => SetValue(OverlayContentProperty, value);
    }

    /// <summary>覆盖层是否打开。</summary>
    public bool IsOverlayOpen
    {
        get => GetValue(IsOverlayOpenProperty);
        set => SetValue(IsOverlayOpenProperty, value);
    }

    /// <summary>"同项再点击"时执行的命令。</summary>
    public ICommand? RepeatedSelectionCommand
    {
        get => GetValue(RepeatedSelectionCommandProperty);
        set => SetValue(RepeatedSelectionCommandProperty, value);
    }

    /// <summary>模板内点击导航项时调用的命令，参数为该导航项本身。</summary>
    public ICommand SelectItemCommand { get; }

    /// <summary>
    /// 右侧内容面板：宿主可往里追加子元素（如自实现标题栏），后加的画在上层。
    /// </summary>
    /// <remarks>
    /// 控件不绘制这一层的外观；圆角、白底与阴影由宿主决定，以便贴合各自的窗口质感。
    /// </remarks>
    public Panel ContentArea => ContentAreaHost;

    /// <summary>导航栏外框，宿主可覆盖它的圆角 / 背景等外观。</summary>
    public Border Sidebar => SidebarHost;

    /// <summary>两段数据源（B 组在前、A 组在后）的读取顺序，与全局索引的拼接顺序一致。</summary>
    private IReadOnlyList<ObservableCollection<NavItem>> Sections => new[]
    {
        _groupBItems,
        _groupAItems,
    };

    /// <summary>供模板点击回调：把被点的导航项设为选中项，并清掉外部选中态。</summary>
    public void SelectItem(NavItem? item)
    {
        if (item is null)
            return;

        // 覆盖页打开时点当前项 = 关闭覆盖页；此时不改写选中项。
        if (NavSelectionPolicy.ShouldRaiseRepeated(SelectedItem, item))
        {
            if (RepeatedSelectionCommand is { } command && command.CanExecute(null))
                command.Execute(null);

            return;
        }

        var index = IndexOf(item);
        if (index < 0)
            return;

        _hasExternalSelection = false;
        _pendingSelectedItem = null;

        // 用户点击一律走正常动画；覆盖页场景由选中项变化分支单独判定。
        _suppressIndicatorUntil = 0;

        var previousIndex = SelectedIndex;
        SelectedIndex = index;

        if (previousIndex == index)
            ApplyNormalSelection();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // 先记值：构造期后面会早退，但覆盖层状态必须捕获。
        if (change.Property == IsOverlayOpenProperty)
            _isOverlayOpen = change.NewValue is true;

        // 构造期（InitializeComponent 之前）具名元素还没就绪，此时不做任何计算。
        if (GroupBItems is null || GroupAItems is null)
            return;

        if (change.Property == ItemsResourceProperty)
        {
            Resubscribe(change.OldValue as ObservableCollection<NavItem>, change.NewValue as ObservableCollection<NavItem>);
            Repartition();
            ApplySelectionAfterItemsChanged();
            ResetIndicatorToSelection();
        }
        else if (change.Property == SelectedIndexProperty)
        {
            if (_hasExternalSelection)
            {
                ApplyExternalSelectionState();
                return;
            }

            var oldIndex = change.OldValue is int old ? old : 0;
            var newIndex = change.NewValue is int current ? current : 0;

            // 覆盖页里换导航项：外壳会在下面这一步同步关掉覆盖页；
            // 指示器此时本来就被藏着，应当直接出现在目标图标下，不做滑动或淡入淡出。
            var suppressed = Environment.TickCount64 < _suppressIndicatorUntil;
            _suppressIndicatorUntil = 0;
            var placeImmediately = _isOverlayOpen || suppressed;

            _isHandlingIndexChange = true;
            try
            {
                // 内容切换不等动画：点击瞬间即提交选中项，右侧立刻渲染新视图。
                CommitSelectedItem();
            }
            finally
            {
                _isHandlingIndexChange = false;
            }

            if (placeImmediately)
            {
                PlaceIndicatorImmediately(newIndex);
                return;
            }

            // 只有指示器位置与图标外观走动画：先移到目标图标，到位后再给图标上色。
            if (oldIndex != newIndex && _indicatorOffsets.Count > 0)
            {
                if (!_indicatorOffsets.ContainsKey(newIndex))
                    CalculateIndicatorPositions();
                AnimateIndicator(oldIndex, newIndex);
            }
            else if (_indicatorOffsets.TryGetValue(newIndex, out var offset))
            {
                Indicator.Opacity = 1;
                SetIndicatorPosition(offset);
                UpdateSelection();
            }
            else
            {
                UpdateSelection();
            }
        }
        else if (change.Property == ItemTemplateProperty)
        {
            CalculateIndicatorPositions();
        }
        else if (change.Property == IsOverlayOpenProperty)
        {
            // 覆盖页打开时连底下那张内容卡片一起隐掉：即使主题把底色换成半透明，也不会透出原页面。
            if (ContentCard is not null)
            {
                ContentCard.IsVisible = !_isOverlayOpen;
            }

            if (_isOverlayOpen)
            {
                _animationCts?.Cancel();
                _suppressIndicatorUntil = 0;
                UpdateSelection();
                HideIndicator();
            }
            else if (!_isHandlingIndexChange)
            {
                // 若覆盖页是被导航项切换关掉的，定位交给 SelectedIndex 分支统一落位，避免重复定位产生滑动。
                ResetIndicatorToSelection();

                // 选中项也可能由外壳（例如 NavigateTo）在关闭后改成别的导航项：
                // 这种情况下紧随其后的索引变化同样直接落位，避免指示器从旧项滑过去。
                // 只在该时间窗内生效：关掉覆盖页却没有伴随切换时，过后的点击照常播动画。
                _suppressIndicatorUntil = Environment.TickCount64 + OverlayReleaseSuppressMs;
            }
        }
    }

    private void Resubscribe(ObservableCollection<NavItem>? oldValue, ObservableCollection<NavItem>? newValue)
    {
        if (ReferenceEquals(oldValue, newValue))
            return;

        if (oldValue is not null)
            oldValue.CollectionChanged -= OnItemsChanged;

        if (newValue is not null)
            newValue.CollectionChanged += OnItemsChanged;
    }

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Repartition();
        ApplySelectionAfterItemsChanged();
        ResetIndicatorToSelection();
    }

    /// <summary>按 <see cref="NavItem.Group"/> 把集合分到上方 B 组与底部 A 组，各自保持源顺序。</summary>
    private void Repartition()
    {
        _groupBItems.Clear();
        _groupAItems.Clear();

        foreach (var item in FlattenItems())
        {
            if (item.Group == NavGroup.A)
                _groupAItems.Add(item);
            else
                _groupBItems.Add(item);
        }
    }

    /// <summary>把导航项按源顺序摊平，便于按下标取值。</summary>
    private List<NavItem> FlattenItems()
    {
        var items = new List<NavItem>();
        foreach (var item in ItemsResource)
        {
            items.Add(item);
            if (items.Count >= MaxNavItems)
                break;
        }

        return items;
    }

    /// <summary>按全局索引顺序摊平两段，与源集合的分段结果一致。</summary>
    private List<NavItem> FlattenSections() => Sections.SelectMany(section => section).ToList();

    private int IndexOf(NavItem item)
    {
        var index = 0;
        foreach (var section in Sections)
        {
            foreach (var candidate in section)
            {
                if (ReferenceEquals(candidate, item))
                    return index;
                index++;
            }
        }

        return -1;
    }

    /// <summary>
    /// 处理外部写入的选中项：命中导航项走正常选中，未命中则保留为外部项并清空高亮。
    /// </summary>
    private void SetSelectedItem(NavItem? value)
    {
        // 双向绑定会把内部提交的选中项原样回写；同值直接返回，避免打断进行中的指示器动画。
        if (ReferenceEquals(_selectedItem, value) && value is not null)
            return;

        if (value is null)
        {
            SelectFirstAvailable();
            return;
        }

        var index = IndexOf(value);

        // 构造期 ItemsResource 可能尚未分区；先补一次，再按全局索引判断。
        if (index < 0 && FlattenItems().Count > 0 && _groupBItems.Count == 0 && _groupAItems.Count == 0)
        {
            Repartition();
            index = IndexOf(value);
        }

        if (index >= 0)
        {
            SelectIndex(index);
            return;
        }

        _pendingSelectedItem = FlattenItems().Count == 0 ? value : null;
        _hasExternalSelection = true;
        SetSelectedItemInternal(value);

        if (SelectedIndex != -1)
            SelectedIndex = -1;

        ApplyExternalSelectionState();
    }

    private void SetSelectedItemInternal(NavItem? value)
        => SetAndRaise(SelectedItemProperty, ref _selectedItem, value);

    private void SelectIndex(int index)
    {
        _hasExternalSelection = false;
        _pendingSelectedItem = null;
        _suppressIndicatorUntil = 0;
        var previousIndex = SelectedIndex;
        SelectedIndex = index;

        if (previousIndex == index)
            ApplyNormalSelection();
    }

    private void SelectFirstAvailable()
    {
        _pendingSelectedItem = null;
        _hasExternalSelection = false;

        if (FlattenItems().Count == 0)
        {
            SelectedIndex = 0;
            SetSelectedItemInternal(null);
            UpdateSelection();
            HideIndicator();
            return;
        }

        SelectIndex(0);
    }

    private void ApplyNormalSelection()
    {
        CommitSelectedItem();
        UpdateSelection();

        if (Indicator is null)
            return;

        if (_indicatorOffsets.TryGetValue(SelectedIndex, out var offset))
        {
            Indicator.Opacity = 1;
            SetIndicatorPosition(offset);
        }
    }

    /// <summary>集合换掉或增删后，先应用 pending 外部项，再保留已有外部项或走正常首项。</summary>
    private void ApplySelectionAfterItemsChanged()
    {
        if (_pendingSelectedItem is { } pending)
        {
            _pendingSelectedItem = null;
            _hasExternalSelection = false;

            var index = IndexOf(pending);
            if (index >= 0)
            {
                SelectIndex(index);
                return;
            }

            _hasExternalSelection = true;
            SetSelectedItemInternal(pending);
            SelectedIndex = -1;
            ApplyExternalSelectionState();
            return;
        }

        if (_hasExternalSelection)
        {
            ApplyExternalSelectionState();
            return;
        }

        CommitSelectedItem();
        UpdateSelection();
    }

    private void ApplyExternalSelectionState()
    {
        _animationCts?.Cancel();
        UpdateSelection();
        HideIndicator();
    }

    private void HideIndicator()
    {
        if (Indicator is not null)
            Indicator.Opacity = 0;
    }

    /// <summary>
    /// 仅提交当前选中项（决定右侧渲染哪个视图）。点击瞬间即调用，不等动画。
    /// </summary>
    private void CommitSelectedItem()
    {
        if (_hasExternalSelection)
            return;

        var flat = FlattenSections();
        var selected = SelectedIndex;

        SetSelectedItemInternal(selected >= 0 && selected < flat.Count ? flat[selected] : null);
    }

    /// <summary>
    /// 写所有项的选中态（图标颜色）。指示器到位后才调用 —— 这是"先移动指示器、再变色"的落点。
    /// </summary>
    private void UpdateSelection()
    {
        var flat = FlattenSections();

        if (_hasExternalSelection || _isOverlayOpen)
        {
            foreach (var item in flat)
                item.IsSelected = false;
            return;
        }

        var selected = SelectedIndex;

        for (var i = 0; i < flat.Count; i++)
            flat[i].IsSelected = i == selected;
    }

    /// <summary>
    /// 取消旧项的选中态：指示器一离开，原图标立刻变回未选中色。
    /// 新项的选中态留到指示器到位后再由 <see cref="UpdateSelection"/> 一次性补上。
    /// </summary>
    private void DeselectItem(NavItem? item)
    {
        if (item is not null)
            item.IsSelected = false;
    }

    /// <summary>
    /// 立即把指示器放到目标项下，不走 Margin 过渡。
    /// </summary>
    /// <remarks>
    /// 仅用于"覆盖页打开时切到另一个导航项"：此时指示器原本是藏着的，
    /// 走过渡会看到它从旧项滑向新项（或淡入到错误位置）。
    /// </remarks>
    private void PlaceIndicatorImmediately(int index)
    {
        _animationCts?.Cancel();

        // 外壳没跟着关覆盖页时索引也会变，但指示器必须继续藏着，不能露在覆盖页上面。
        if (_isOverlayOpen)
        {
            HideIndicator();
            UpdateSelection();
            return;
        }

        // 一律重算：窗口尺寸变化后缓存里的偏移已经失效。
        CalculateIndicatorPositions();

        if (Indicator is null)
            return;

        // 位置与显隐都瞬时完成：临时摘掉过渡，避免看到滑动或淡入。
        var transitions = Indicator.Transitions;
        Indicator.Transitions = null;
        try
        {
            if (_indicatorOffsets.TryGetValue(index, out var offset))
            {
                Indicator.Opacity = 1;
                Indicator.Margin = new Thickness(0, offset, 0, 0);
            }
            else
            {
                Indicator.Opacity = 0;
            }
        }
        finally
        {
            Indicator.Transitions = transitions;
        }

        Indicator.InvalidateArrange();
        UpdateSelection();
    }

    /// <summary>集合变动后重新定位指示器：清掉旧缓存并立即落位。</summary>
    private void ResetIndicatorToSelection()
    {
        // 布局变了，在途动画的补色会基于旧位置，先取消并立即重算。
        _animationCts?.Cancel();

        _indicatorOffsets.Clear();

        if (_hasExternalSelection)
        {
            UpdateSelection();
            HideIndicator();
            return;
        }

        CalculateIndicatorPositions();
        UpdateSelection();

        if (_isOverlayOpen)
        {
            HideIndicator();
            return;
        }

        if (_indicatorOffsets.TryGetValue(SelectedIndex, out var offset))
        {
            Indicator.Opacity = 1;
            SetIndicatorPosition(offset);
        }
        else
        {
            HideIndicator();
        }
    }

    /// <summary>
    /// 按 B 组、A 组的顺序取出各导航项的容器。
    /// </summary>
    /// <remarks>
    /// 不能直接取 <c>ItemsControl</c> 的视觉子级：那拿到的是它模板里的宿主元素，
    /// 而不是每个导航项的容器（宿主的 Bounds 不反映项与项的间距）。
    /// </remarks>
    private IEnumerable<Control> EnumerateContainers()
    {
        foreach (var host in new[] { GroupBItems, GroupAItems })
        {
            foreach (var container in FindItemContainers(host))
                yield return container;
        }
    }

    /// <summary>在单个 <see cref="ItemsControl"/> 内按顺序找出各导航项对应的容器。</summary>
    private static IEnumerable<Control> FindItemContainers(ItemsControl host)
    {
        if (TryGetItemContainer(host, 0) is not { } probe)
            yield break;

        // 所有容器同属一个 ItemsPresenter 的父级；只遍历那一层，避免混入项内部的嵌套容器。
        var parent = probe.GetVisualParent();
        if (parent is null)
        {
            yield return probe;
            yield break;
        }

        foreach (var child in parent.GetVisualChildren())
        {
            if (child is Control { DataContext: NavItem } container)
                yield return container;
        }
    }

    /// <summary>按索引取项容器；索引无效时返回 null。</summary>
    private static Control? TryGetItemContainer(ItemsControl host, int index)
    {
        var count = host.ItemCount;
        if (index < 0 || index >= count)
            return null;

        return host.ContainerFromIndex(index) as Control;
    }

    /// <summary>读取各导航项真实布局位置并换算成指示器的 Margin.Top。</summary>
    private void CalculateIndicatorPositions()
    {
        UpdateLayout();

        var items = FlattenSections();
        var containers = EnumerateContainers().ToList();
        if (items.Count == 0 || containers.Count == 0)
        {
            _indicatorOffsets.Clear();
            return;
        }

        _indicatorOffsets.Clear();
        var count = Math.Min(items.Count, containers.Count);

        for (var i = 0; i < count; i++)
        {
            var container = containers[i];
            var icon = FindIcon(container);

            // Bounds 是相对各自父级的，必须累加到 ContentGrid 坐标系才能跨段比较。
            var containerTop = OffsetFromContentGrid(container);
            var iconTop = icon is not null ? containerTop + icon.Bounds.Y : containerTop;

            // 指示器顶边 = 图标（48 高）的顶边；没有图标时退回容器顶边。
            _indicatorOffsets[i] = icon is not null
                ? iconTop + ((icon.Bounds.Height - IndicatorHeight) / 2.0)
                : containerTop;
        }
    }

    /// <summary>
    /// 把元素的 Y 从「相对其父级」累加换算成「相对 <see cref="ContentGrid"/>」。
    /// B 段与 A 段各有 ItemsControl / StackPanel 层级，A 段还隔着弹性空白，不累加会让它的位置偏小。
    /// </summary>
    private double OffsetFromContentGrid(Control element)
    {
        var y = 0.0;
        Visual? current = element;

        while (current is not null && !ReferenceEquals(current, ContentGrid))
        {
            if (current is Control control)
                y += control.Bounds.Y;

            current = current.GetVisualParent();
        }

        return y;
    }

    /// <summary>在项容器内找到图标元素，用于对齐指示器。</summary>
    private static Control? FindIcon(Control container)
    {
        foreach (var child in container.GetVisualDescendants())
        {
            if (child is PathIcon icon)
                return icon;
        }

        return null;
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (_isOverlayOpen)
        {
            HideIndicator();
            return;
        }

        if (_hasExternalSelection)
        {
            HideIndicator();
            return;
        }

        var isFirstLayout = _lastHeight == 0 && Bounds.Height > 0;
        var heightChanged = Math.Abs(Bounds.Height - _lastHeight) > 1;
        if (isFirstLayout || heightChanged)
        {
            _lastHeight = Bounds.Height;
            CalculateIndicatorPositions();
            if (_indicatorOffsets.TryGetValue(SelectedIndex, out var offset))
            {
                Indicator.Opacity = 1;
                SetIndicatorPosition(offset);
            }
        }
    }

    private void SetIndicatorPosition(double y, bool animate = true)
    {
        if (!animate)
        {
            // 从外部选中项回到导航项时不产生跨项平移：临时移除过渡，直接落位。
            var transitions = Indicator.Transitions;
            Indicator.Transitions = null;
            try
            {
                Indicator.Margin = new Thickness(0, y, 0, 0);
                Indicator.InvalidateArrange();
            }
            finally
            {
                Indicator.Transitions = transitions;
            }

            return;
        }

        Indicator.Margin = new Thickness(0, y, 0, 0);
        Indicator.InvalidateArrange();
    }

    private void AnimateIndicator(int oldIndex, int newIndex)
    {
        if (!_indicatorOffsets.TryGetValue(newIndex, out var newOffset))
        {
            UpdateSelection();
            return;
        }

        var items = FlattenSections();
        if (newIndex < 0 || newIndex >= items.Count)
        {
            UpdateSelection();
            return;
        }

        // 先取消在途动画，避免它的延迟补色覆盖本次结果。
        _animationCts?.Cancel();

        // 从设置页等外部选中项返回：指示器原本已隐藏，直接落位显示，避免掠过中间项。
        if (oldIndex < 0)
        {
            SetIndicatorPosition(newOffset, animate: false);
            Indicator.Opacity = 1;
            UpdateSelection();
            return;
        }

        if (oldIndex >= items.Count)
        {
            UpdateSelection();
            return;
        }

        // 指示器要移走了：旧图标立刻恢复未选中色。
        DeselectItem(items[oldIndex]);

        // B 组内部一律平移；只要一端是 A 组（底部段）就换成淡出淡入，避免指示器长距离掠过中间项。
        var involvesGroupA = items[oldIndex].Group == NavGroup.A || items[newIndex].Group == NavGroup.A;

        _ = involvesGroupA
            ? AnimateShrinkThenExpandAsync(newOffset)
            : AnimateSmoothTranslateAsync(newOffset);
    }

    /// <summary>淡出 → 瞬移到目标 → 淡入；结束时才给图标上色。</summary>
    private async Task AnimateShrinkThenExpandAsync(double newOffset)
    {
        var cts = new CancellationTokenSource();
        var previous = _animationCts;
        _animationCts = cts;
        previous?.Cancel();
        previous?.Dispose();
        var token = cts.Token;

        try
        {
            Indicator.Opacity = 0;
            await Task.Delay(FadePhaseDelayMs, token);

            SetIndicatorPosition(newOffset);
            await Task.Delay(FadePhaseDelayMs, token);

            Indicator.Opacity = 1;
        }
        catch (OperationCanceledException)
        {
            // 快速连点时由后一次动画接管，不再补色，避免旧动画把颜色盖回去。
            return;
        }

        UpdateSelection();
    }

    /// <summary>指示器整体平移到位后再给图标上色。</summary>
    private async Task AnimateSmoothTranslateAsync(double newOffset)
    {
        var cts = new CancellationTokenSource();
        var previous = _animationCts;
        _animationCts = cts;
        previous?.Cancel();
        previous?.Dispose();
        var token = cts.Token;

        Indicator.Opacity = 1;
        SetIndicatorPosition(newOffset);

        try
        {
            await Task.Delay(TranslateDurationMs, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        UpdateSelection();
    }
}
