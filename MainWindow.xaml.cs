using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using EdgeShelf.Models;
using EdgeShelf.Services;
using Forms = System.Windows.Forms;
using WpfPoint = System.Windows.Point;
using WpfDragEventArgs = System.Windows.DragEventArgs;
using WpfMouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfKeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfDataFormats = System.Windows.DataFormats;
using WpfDragDropEffects = System.Windows.DragDropEffects;
using WpfDataObject = System.Windows.DataObject;
using WpfMenuItem = System.Windows.Controls.MenuItem;
using WpfContextMenu = System.Windows.Controls.ContextMenu;

namespace EdgeShelf;

public partial class MainWindow : Window
{
    private const int WmClipboardUpdate = 0x031D;
    private const string InternalDragFormat = "EdgeShelf/InternalDrag";
    private readonly ShelfStore _store = new();
    private readonly SettingsService _settingsStore = new();
    private readonly EdgeShelfSettings _settings;
    private readonly System.Drawing.Icon _applicationIcon;
    private readonly Forms.NotifyIcon _trayIcon;
    private readonly Forms.ToolStripMenuItem _trayShowItem;
    private readonly Forms.ToolStripMenuItem _trayRetentionItem;
    private readonly Forms.ToolStripMenuItem _trayStartupItem;
    private readonly Forms.ToolStripMenuItem _trayExitItem;
    private readonly Forms.ToolStripMenuItem _trayLanguageItem;
    private readonly Forms.ToolStripMenuItem _trayChineseItem;
    private readonly Forms.ToolStripMenuItem _trayEnglishItem;
    private readonly System.Windows.Threading.DispatcherTimer _stateTimer;
    private readonly System.Windows.Threading.DispatcherTimer _collapseTimer;
    private readonly System.Windows.Threading.DispatcherTimer _captureRevealTimer;
    private WpfContextMenu? _openItemMenu;
    private const double ExpandedWidth = 360;
    private const double HandleWidth = 24;
    private const double EdgeTriggerWidth = 4;
    private WpfPoint _dragStartPoint;
    private bool _isDragging;
    private bool _captureRevealActive;
    private bool _externalDragActive;
    private bool _dragExpandStarted;
    private bool _marqueeSelecting;
    private bool _marqueePending;
    private bool _marqueeAdditive;
    private bool _fileDragRequested;
    private ShelfItem? _pendingClickItem;
    private List<ShelfItem> _dragSelection = [];
    private readonly System.Windows.Threading.DispatcherTimer _marqueeTimer = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private ScrollViewer? _listScroll;
    private VirtualizingStackPanel? _rows;
    private int _anchorIndex;
    private int _rangeStart, _rangeEnd;
    private readonly HashSet<ShelfItem> _marqueePreservedSelection = [];
    private WpfPoint _marqueeStartPoint;
    private HwndSource? _source;
    private uint _lastClipboardSequence;
    private string? _lastClipboardImageHash;
    private DateTimeOffset _lastClipboardImageAt;

    public ObservableCollection<ShelfItem> Items { get; }

    public MainWindow()
    {
        InitializeComponent();
        Items = _store.Load();
        _settings = _settingsStore.Load();
        AppLanguage.Set(_settings.Language ?? "zh-CN");
        DataContext = this;
        _marqueeTimer.Tick += MarqueeTimer_Tick;
        Items.CollectionChanged += (_, _) =>
        {
            // A new screenshot or an expired item can shift row indices mid-drag.
            if (_marqueeSelecting) EndPointerSelection();
        };

        _applicationIcon = LoadApplicationIcon();
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = _applicationIcon,
            Visible = true,
            Text = "EdgeShelf"
        };
        var menu = new Forms.ContextMenuStrip();
        _trayShowItem = new Forms.ToolStripMenuItem();
        _trayShowItem.Click += (_, _) => ShowShelf();
        menu.Items.Add(_trayShowItem);
        _trayRetentionItem = new Forms.ToolStripMenuItem();
        AddRetentionOption(_trayRetentionItem, "hour1", 1);
        AddRetentionOption(_trayRetentionItem, "hour24", 24);
        AddRetentionOption(_trayRetentionItem, "days7", 24 * 7);
        AddRetentionOption(_trayRetentionItem, "forever", 0);
        menu.Items.Add(_trayRetentionItem);
        _trayStartupItem = new Forms.ToolStripMenuItem { CheckOnClick = true, Checked = _settings.StartWithWindows };
        _trayStartupItem.CheckedChanged += (_, _) => SetStartWithWindows(_trayStartupItem.Checked);
        menu.Items.Add(_trayStartupItem);
        _trayLanguageItem = new Forms.ToolStripMenuItem();
        _trayChineseItem = new Forms.ToolStripMenuItem { Tag = "zh-CN" };
        _trayEnglishItem = new Forms.ToolStripMenuItem { Tag = "en-US" };
        _trayChineseItem.Click += (_, _) => ChangeLanguage("zh-CN");
        _trayEnglishItem.Click += (_, _) => ChangeLanguage("en-US");
        _trayLanguageItem.DropDownItems.AddRange([_trayChineseItem, _trayEnglishItem]);
        menu.Items.Add(_trayLanguageItem);
        _trayExitItem = new Forms.ToolStripMenuItem();
        _trayExitItem.Click += (_, _) => System.Windows.Application.Current.Shutdown();
        menu.Items.Add(_trayExitItem);
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => ShowShelf();

        _stateTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _stateTimer.Tick += (_, _) => RefreshItems();
        _stateTimer.Start();
        _collapseTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (CanAutoCollapse) SetExpanded(false);
        };
        _captureRevealTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _captureRevealTimer.Tick += (_, _) =>
        {
            _captureRevealTimer.Stop();
            _captureRevealActive = false;
            if (CanAutoCollapse)
            {
                SetExpanded(false);
            }
        };
        Loaded += (_, _) =>
        {
            ConfigureWindow();
            ApplyLanguage();
        };
        SourceInitialized += (_, _) => RegisterClipboardListener();
        ApplyLanguage();
    }

    public void DisposeResources()
    {
        EndPointerSelection();
        _store.Save(Items);
        UnregisterClipboardListener();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _applicationIcon.Dispose();
        _stateTimer.Stop();
        _collapseTimer.Stop();
        _captureRevealTimer.Stop();
    }

    private void ConfigureWindow()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width;
        Top = area.Top + Math.Max(0, (area.Height - Height) / 2d);
        SetExpanded(false, animate: false);
    }

    private void RegisterClipboardListener()
    {
        _source = (HwndSource)PresentationSource.FromVisual(this)!;
        _source.AddHook(WndProc);
        NativeMethods.AddClipboardFormatListener(_source.Handle);
    }

    private void UnregisterClipboardListener()
    {
        if (_source is not null)
        {
            NativeMethods.RemoveClipboardFormatListener(_source.Handle);
            _source.RemoveHook(WndProc);
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmClipboardUpdate)
        {
            QueueClipboardImageImport();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private void ShowShelf()
    {
        Show();
        SetExpanded(true);
        WindowState = WindowState.Normal;
        Topmost = false;
        Topmost = true;
        Activate();
        CancelAutoCollapse();
        if (_openItemMenu is null && !IsMouseOver)
        {
            _captureRevealActive = true;
            _captureRevealTimer.Start();
        }
    }

    // The context menu lives in a separate popup, outside the window's mouse hit test.
    private bool CanAutoCollapse => _openItemMenu is null && !IsMouseOver
        && !_isDragging && !_externalDragActive && !_marqueeSelecting;

    private void ItemMenu_Opened(object sender, RoutedEventArgs e)
    {
        _openItemMenu = (WpfContextMenu)sender;
        CancelAutoCollapse();
    }

    private void ItemMenu_Closed(object sender, RoutedEventArgs e)
    {
        if (!ReferenceEquals(sender, _openItemMenu)) return;
        _openItemMenu = null;
        if (ContentPanel.IsVisible && CanAutoCollapse && !_captureRevealActive)
            _collapseTimer.Start();
    }

    private void CancelAutoCollapse()
    {
        _collapseTimer.Stop();
        _captureRevealTimer.Stop();
        _captureRevealActive = false;
    }

    private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        CancelAutoCollapse();
        if (ContentPanel.Visibility != Visibility.Visible)
        {
            RevealHandle();
        }
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (CanAutoCollapse && !_captureRevealActive)
        {
            _collapseTimer.Start();
        }
    }

    private void HandleButton_Click(object sender, RoutedEventArgs e) => SetExpanded(true);

    private void HandleSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ContentPanel.Visibility != Visibility.Visible)
        {
            if (Width <= EdgeTriggerWidth + 1)
            {
                RevealHandle();
            }
            else
            {
                SetExpanded(true);
            }
            e.Handled = true;
        }
    }

    private void RevealHandle()
    {
        var area = SystemParameters.WorkArea;
        _collapseTimer.Stop();
        BeginAnimation(WidthProperty, CreateBoundsAnimation(Width, HandleWidth, 180));
        BeginAnimation(LeftProperty, CreateBoundsAnimation(Left, area.Right - HandleWidth, 180));
        EdgeTrigger.Visibility = Visibility.Collapsed;
        HandleButton.Visibility = Visibility.Visible;
    }

    private void SetExpanded(bool expanded, bool animate = true, bool keepHandle = false)
    {
        if (!expanded)
        {
            EndPointerSelection();
            _collapseTimer.Stop();
        }

        var area = SystemParameters.WorkArea;
        var showHandle = !expanded && keepHandle;
        var targetWidth = expanded ? ExpandedWidth : showHandle ? HandleWidth : EdgeTriggerWidth;
        var targetLeft = area.Right - targetWidth;
        if (animate)
        {
            BeginAnimation(WidthProperty, CreateBoundsAnimation(Width, targetWidth, 240));
            BeginAnimation(LeftProperty, CreateBoundsAnimation(Left, targetLeft, 240));
        }
        else
        {
            Width = targetWidth;
            Left = targetLeft;
        }

        ContentPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        HandleButton.Width = HandleWidth;
        HandleButton.Visibility = showHandle ? Visibility.Visible : Visibility.Collapsed;
        EdgeTrigger.Visibility = expanded || showHandle ? Visibility.Collapsed : Visibility.Visible;
    }

    private static System.Windows.Media.Animation.DoubleAnimation CreateBoundsAnimation(double from, double to, int durationMilliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(durationMilliseconds))
        {
            EasingFunction = new System.Windows.Media.Animation.CubicEase
            {
                EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut
            }
        };

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        CancelAutoCollapse();
        SetExpanded(false, keepHandle: true);
    }

    private void Window_PreviewKeyDown(object sender, WpfKeyEventArgs e)
    {
        if (!ContentPanel.IsVisible) return;

        if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
        {
            EndPointerSelection();
            ItemsList.SelectAll();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Delete && ItemsList.SelectedItems.Count > 0)
        {
            DeleteSelected_Click(sender, e);
            e.Handled = true;
        }
    }

    private static System.Drawing.Icon LoadApplicationIcon()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/EdgeShelf.ico", UriKind.Absolute));
            if (resource is not null)
            {
                using (resource.Stream)
                {
                    return new System.Drawing.Icon(resource.Stream);
                }
            }
        }
        catch (Exception)
        {
            // Fall back to the default icon if the embedded asset cannot be loaded.
        }

        return (System.Drawing.Icon)SystemIcons.Application.Clone();
    }

    private void ChangeLanguage(string language)
    {
        _settings.Language = language;
        _settingsStore.Save(_settings);
        AppLanguage.Set(language);
        foreach (var item in Items)
        {
            item.RefreshDerivedState();
        }
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        SubtitleText.Text = AppLanguage.Text("subtitle");
        DropTitleText.Text = AppLanguage.Text("dropTitle");
        DropDescriptionText.Text = AppLanguage.Text("dropDescription");
        DeleteSelectedButton.Content = AppLanguage.Text("deleteSelected");
        HandleButton.ToolTip = AppLanguage.Text("handle");
        SelectionCountText.Text = AppLanguage.SelectionCount(ItemsList.SelectedItems.Count);

        foreach (var item in FindVisualAndLogicalChildren<FrameworkElement>(ItemsList))
        {
            if (item.Tag is string key && key is "pin" or "openLocation" or "combineImagesToPdf" or "remove" or "invalid")
            {
                switch (item)
                {
                    case WpfMenuItem menuItem:
                        menuItem.Header = AppLanguage.Text(key);
                        break;
                    case TextBlock textBlock:
                        textBlock.Text = AppLanguage.Text(key);
                        break;
                }
            }
        }

        _trayIcon.Text = "EdgeShelf";
        _trayShowItem.Text = AppLanguage.Text("showShelf");
        _trayRetentionItem.Text = AppLanguage.Text("retention");
        _trayStartupItem.Text = AppLanguage.Text("startup");
        _trayLanguageItem.Text = AppLanguage.Text("language");
        _trayChineseItem.Text = AppLanguage.Text("chinese");
        _trayEnglishItem.Text = AppLanguage.Text("english");
        _trayChineseItem.Checked = !AppLanguage.IsEnglish;
        _trayEnglishItem.Checked = AppLanguage.IsEnglish;
        _trayExitItem.Text = AppLanguage.Text("exit");
        foreach (Forms.ToolStripMenuItem option in _trayRetentionItem.DropDownItems)
        {
            if (option.Tag is string key)
            {
                option.Text = AppLanguage.Text(key);
            }
        }
    }

    private static IEnumerable<T> FindVisualAndLogicalChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            if (child is T match)
            {
                yield return match;
            }

            foreach (var nested in FindVisualAndLogicalChildren<T>(child))
            {
                yield return nested;
            }
        }
    }

    private void DropZone_DragOver(object sender, WpfDragEventArgs e)
    {
        var canAccept = TryGetDroppedPaths(e.Data, out _);
        if (canAccept)
        {
            _externalDragActive = true;
            _collapseTimer.Stop();
            _captureRevealTimer.Stop();
            if (!_dragExpandStarted)
            {
                _dragExpandStarted = true;
                SetExpanded(true);
            }
        }

        e.Effects = canAccept ? WpfDragDropEffects.Copy : WpfDragDropEffects.None;
        e.Handled = true;
    }

    private void DropZone_Drop(object sender, WpfDragEventArgs e)
    {
        if (!TryGetDroppedPaths(e.Data, out var paths))
        {
            e.Handled = true;
            return;
        }

        _externalDragActive = false;
        _dragExpandStarted = false;

        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                continue;
            }

            Items.Insert(0, new ShelfItem
            {
                Kind = ShelfItemKind.File,
                Path = path,
                DisplayName = System.IO.Path.GetFileName(path),
                CreatedUtc = DateTimeOffset.UtcNow
            });
        }

        _store.Save(Items);
        e.Handled = true;
    }

    private void DropZone_DragLeave(object sender, WpfDragEventArgs e)
    {
        _externalDragActive = false;
        _dragExpandStarted = false;
        if (!_isDragging && !_captureRevealActive)
        {
            _collapseTimer.Start();
        }
    }

    private static bool TryGetDroppedPaths(System.Windows.IDataObject data, out string[] paths)
    {
        paths = [];
        if (data.GetDataPresent(InternalDragFormat))
        {
            return false;
        }

        if (data.GetDataPresent(WpfDataFormats.FileDrop))
        {
            if (data.GetData(WpfDataFormats.FileDrop) is string[] fileDrop)
            {
                paths = fileDrop;
                return paths.Length > 0;
            }

            if (data.GetData(WpfDataFormats.FileDrop) is System.Collections.IEnumerable values)
            {
                paths = values.OfType<string>().ToArray();
                return paths.Length > 0;
            }
        }

        if (data.GetDataPresent("FileNameW") && data.GetData("FileNameW") is string[] fileNames)
        {
            paths = fileNames;
            return paths.Length > 0;
        }

        if (data.GetDataPresent("FileName") && data.GetData("FileName") is string[] legacyNames)
        {
            paths = legacyNames;
            return paths.Length > 0;
        }

        return false;
    }

    private void ShelfSurface_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0)
        {
            return;
        }

        var source = e.OriginalSource as DependencyObject;
        while (source is not null && !ReferenceEquals(source, sender))
        {
            if (source is Border { ContextMenu: not null }
                or System.Windows.Controls.Primitives.ButtonBase
                or System.Windows.Controls.Primitives.ScrollBar
                or System.Windows.Controls.Primitives.Thumb)
            {
                return;
            }

            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }

        ClearSelection();
    }

    private void Items_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        for (var node = source as Visual; node != null && node != ItemsList; node = VisualTreeHelper.GetParent(node) as Visual)
        {
            if (node is System.Windows.Controls.Primitives.ScrollBar) return;
        }

        BeginPointerSelection(e.GetPosition(null), e.GetPosition(ItemsList), source);

        if (!_fileDragRequested)
        {
            // Item-container whitespace must not reselect a card after clearing.
            e.Handled = true;
        }

        // When starting a drag from an already-selected item, ListBox's default
        // mouse handling would collapse the multi-selection to that one item.
        // Keep the whole selection visually active so all selected files drag together.
        if (_fileDragRequested && _dragSelection.Count > 1)
        {
            var itemContainer = source is null
                ? null
                : ItemsControl.ContainerFromElement(ItemsList, source) as ListBoxItem;
            if (itemContainer?.DataContext is ShelfItem clickedItem
                && ItemsList.SelectedItems.Contains(clickedItem))
            {
                e.Handled = true;
            }
        }
    }

    private void BeginPointerSelection(WpfPoint screenPoint, WpfPoint listPoint, DependencyObject? source)
    {
        _dragStartPoint = screenPoint;
        var itemContainer = source is null ? null : ItemsControl.ContainerFromElement(ItemsList, source) as ListBoxItem;
        var isCardHit = itemContainer is not null && IsItemCardHit(source, itemContainer);
        var clickedItem = itemContainer?.DataContext as ShelfItem;
        // Decide before ListBox can select the card on mouse-down: unselected
        // cards start a marquee, while selected cards export the selected group.
        _fileDragRequested = isCardHit && clickedItem is not null
            && clickedItem.Exists && ItemsList.SelectedItems.Contains(clickedItem);
        _pendingClickItem = isCardHit && !_fileDragRequested ? clickedItem : null;
        _dragSelection = _fileDragRequested
            ? ItemsList.SelectedItems.OfType<ShelfItem>().Where(item => item.Exists).ToList() : [];
        _marqueePending = !_fileDragRequested;
        _marqueeAdditive = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
        _marqueePreservedSelection.Clear();
        if (_marqueeAdditive)
        {
            foreach (var item in ItemsList.SelectedItems.OfType<ShelfItem>())
            {
                _marqueePreservedSelection.Add(item);
            }
        }

        if (!IsKeyboardFocusWithin) Focus();
        _listScroll = FindVisualAndLogicalChildren<ScrollViewer>(ItemsList).FirstOrDefault();
        _rows = FindVisualAndLogicalChildren<VirtualizingStackPanel>(ItemsList).FirstOrDefault();
        _marqueeStartPoint = new WpfPoint(listPoint.X, listPoint.Y + (_listScroll?.VerticalOffset ?? 0));
        _anchorIndex = itemContainer is null ? -1 : ItemsList.ItemContainerGenerator.IndexFromContainer(itemContainer);
    }

    private bool TryStartPendingDrag(WpfPoint screenPoint, WpfPoint listPoint)
    {
        if ((!_marqueePending && !_fileDragRequested)
            || _isDragging
            || Math.Abs(screenPoint.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(screenPoint.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return false;
        }

        _marqueePending = false;
        if (_fileDragRequested)
        {
            StartFileDrag();
            return true;
        }

        if (!ItemsList.CaptureMouse()) return false;
        _collapseTimer.Stop();
        _marqueeSelecting = true;
        _rangeStart = _rangeEnd = 0;
        _marqueeTimer.Start();
        MarqueeRectangle.Visibility = Visibility.Visible;
        MarqueeRectangle.Width = 0;
        MarqueeRectangle.Height = 0;
        if (!_marqueeAdditive)
        {
            ItemsList.SelectedItems.Clear();
        }

        UpdateMarqueeSelection(listPoint);
        return true;
    }

    private static bool IsItemCardHit(DependencyObject? source, ListBoxItem itemContainer)
    {
        while (source is not null && !ReferenceEquals(source, itemContainer))
        {
            if (source is Border { ContextMenu: not null })
            {
                return true;
            }

            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }

        return false;
    }

    private void Items_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (_marqueeSelecting)
        {
            UpdateMarqueeSelection(e.GetPosition(ItemsList));
            e.Handled = true;
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed && TryStartPendingDrag(e.GetPosition(null), e.GetPosition(ItemsList)))
        {
            e.Handled = true;
        }
    }

    private void DropHint_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        BeginPointerSelection(e.GetPosition(null), e.GetPosition(ItemsList), null);
        e.Handled = true;
    }

    private void DropHint_PreviewMouseMove(object sender, WpfMouseEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && TryStartPendingDrag(e.GetPosition(null), e.GetPosition(ItemsList)))
        {
            e.Handled = true;
        }
    }

    private void DropHint_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_marqueePending && _pendingClickItem is null)
        {
            ClearSelection();
        }

        if (_marqueeSelecting) e.Handled = true;
        EndPointerSelection();
    }

    private void StartFileDrag()
    {
        var selected = _dragSelection;

        if (selected.Count == 0)
        {
            return;
        }

        _isDragging = true;
        try
        {
            var data = new WpfDataObject();
            var fileDropList = new System.Collections.Specialized.StringCollection();
            fileDropList.AddRange(selected.Select(item => item.Path).ToArray());
            data.SetFileDropList(fileDropList);
            data.SetData(InternalDragFormat, true);
            DragDrop.DoDragDrop(this, data, WpfDragDropEffects.Copy);
        }
        finally
        {
            _isDragging = false;
        }
    }

    private void Items_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_marqueePending && _pendingClickItem is { } clickedItem && Items.Contains(clickedItem))
        {
            if (!_marqueeAdditive)
            {
                ItemsList.SelectedItems.Clear();
            }

            if (!ItemsList.SelectedItems.Contains(clickedItem))
            {
                ItemsList.SelectedItems.Add(clickedItem);
            }

            e.Handled = true;
        }

        // A click on list whitespace cancels the current selection. A drag
        // from that same whitespace has already left the pending state and
        // keeps the new marquee selection.
        if (_marqueePending && _pendingClickItem is null)
        {
            ClearSelection();
        }

        if (_marqueeSelecting) e.Handled = true;
        EndPointerSelection();
    }

    private void Items_LostMouseCapture(object sender, WpfMouseEventArgs e)
    {
        if (_marqueeSelecting && !ItemsList.IsMouseCaptured) EndPointerSelection();
    }

    private void EndPointerSelection()
    {
        _pendingClickItem = null;
        _marqueePending = false;
        _fileDragRequested = false;
        _dragSelection.Clear();
        _marqueePreservedSelection.Clear();
        if (!_marqueeSelecting) return;

        _marqueeSelecting = false;
        _marqueeTimer.Stop();
        MarqueeRectangle.Visibility = Visibility.Collapsed;
        if (ItemsList.IsMouseCaptured) ItemsList.ReleaseMouseCapture();
        if (!IsMouseOver) _collapseTimer.Start();
    }

    private void MarqueeTimer_Tick(object? sender, EventArgs e)
    {
        if (Mouse.LeftButton != MouseButtonState.Pressed || !ItemsList.IsMouseCaptured)
        {
            EndPointerSelection();
            return;
        }

        ScrollMarquee(Mouse.GetPosition(ItemsList));
    }

    private void ScrollMarquee(WpfPoint point)
    {
        if (!_marqueeSelecting || _listScroll is null || _listScroll.ScrollableHeight <= 0) return;

        // Continue scrolling with a stationary pointer. Speed increases toward either edge.
        const double band = 40;
        var distance = Math.Min(0, point.Y - band) + Math.Max(0, point.Y - ItemsList.ActualHeight + band);
        var offset = _listScroll.VerticalOffset;
        var target = Math.Clamp(offset + Math.Clamp(distance / band, -1, 1) * 24, 0, _listScroll.ScrollableHeight);
        if (target != offset)
        {
            _listScroll.ScrollToVerticalOffset(target);
            _listScroll.UpdateLayout();
        }

        // Re-evaluate even when the offset did not change. This covers the
        // frame in which WPF has recycled virtualized rows at a scroll edge.
        UpdateMarqueeSelection(point);
    }

    private void UpdateMarqueeSelection(WpfPoint currentPoint)
    {
        var origin = new WpfPoint(_marqueeStartPoint.X, _marqueeStartPoint.Y - (_listScroll?.VerticalOffset ?? 0));
        // Keep the endpoint on the nearest visible row when reversing outside the viewport.
        currentPoint.Y = Math.Clamp(currentPoint.Y, 0, ItemsList.ActualHeight);
        var selection = MakeRect(origin, currentPoint);
        Canvas.SetLeft(MarqueeRectangle, selection.Left);
        Canvas.SetTop(MarqueeRectangle, selection.Top);
        MarqueeRectangle.Width = selection.Width;
        MarqueeRectangle.Height = selection.Height;

        selection.Intersect(new Rect(ItemsList.RenderSize));
        var (start, end) = RowsIn(selection);
        // Virtualized rows can be empty for one layout frame while scrolling.
        // Keep the previous range and let the timer retry instead of removing
        // all selected items for that transient frame.
        if (start < 0 || end <= start)
        {
            return;
        }
        // Virtualized rows between the original card and the viewport still belong to the range.
        if (start >= 0)
        {
            // A drag from the drop hint or a gap starts at the first intersected row.
            if (_anchorIndex < 0) _anchorIndex = currentPoint.Y >= origin.Y ? start : end - 1;
            start = Math.Min(start, _anchorIndex);
            end = Math.Max(end, _anchorIndex + 1);
        }
        SetMarqueeRange(Math.Max(0, start), end);
    }

    private (int Start, int End) RowsIn(Rect selection)
    {
        int start = -1, end = 0;
        if (_rows is null || selection.IsEmpty) return (start, end);
        foreach (var row in _rows.Children.OfType<ListBoxItem>())
        {
            var bounds = new Rect(row.TranslatePoint(new WpfPoint(), ItemsList), row.RenderSize);
            if (!selection.IntersectsWith(bounds)) continue;
            var index = ItemsList.ItemContainerGenerator.IndexFromContainer(row);
            if (index < 0) continue;
            start = start < 0 ? index : Math.Min(start, index);
            end = Math.Max(end, index + 1);
        }
        return (start, end);
    }

    private void SetMarqueeRange(int start, int end)
    {
        // Both ranges are half-open. Skip their intersection and keep Ctrl/Shift selections.
        void Change(int from, int to, bool select)
        {
            for (int i = from; i < to; i++)
            {
                var item = Items[i];
                if (_marqueePreservedSelection.Contains(item)) continue;
                if (select) ItemsList.SelectedItems.Add(item);
                else ItemsList.SelectedItems.Remove(item);
            }
        }

        Change(_rangeStart, Math.Min(start, _rangeEnd), false);
        Change(Math.Max(end, _rangeStart), _rangeEnd, false);
        Change(start, Math.Min(_rangeStart, end), true);
        Change(Math.Max(_rangeEnd, start), end, true);
        (_rangeStart, _rangeEnd) = (start, end);
    }

    private void ClearSelection()
    {
        ItemsList.SelectedItems.Clear();
        _dragSelection.Clear();
    }

    private static Rect MakeRect(WpfPoint first, WpfPoint second) => new(
        Math.Min(first.X, second.X),
        Math.Min(first.Y, second.Y),
        Math.Abs(first.X - second.X),
        Math.Abs(first.Y - second.Y));

    private void ItemsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var count = ItemsList.SelectedItems.Count;
        SelectionCountText.Text = AppLanguage.SelectionCount(count);
        DeleteSelectedButton.IsEnabled = count > 0;
    }

    private void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = ItemsList.SelectedItems.OfType<ShelfItem>().ToList();
        foreach (var item in selected)
        {
            Items.Remove(item);
            if (item.Kind == ShelfItemKind.Screenshot)
            {
                TryDelete(item.Path);
            }
        }

        _store.Save(Items);
    }

    private void QueueClipboardImageImport()
    {
        Dispatcher.BeginInvoke(new Action(async () => await ImportClipboardImageAsync()));
    }

    private async Task ImportClipboardImageAsync()
    {
        await Task.Delay(250);
        var sequence = NativeMethods.GetClipboardSequenceNumber();
        if (sequence == _lastClipboardSequence)
        {
            return;
        }

        byte[]? pngBytes = null;
        for (var attempt = 0; attempt < 8 && pngBytes is null; attempt++)
        {
            pngBytes = TryReadClipboardPng();
            sequence = NativeMethods.GetClipboardSequenceNumber();

            if (pngBytes is null && attempt < 7)
            {
                await Task.Delay(150);
            }
        }

        _lastClipboardSequence = sequence;
        if (pngBytes is null)
        {
            return;
        }

        try
        {
            var imageHash = Convert.ToHexString(SHA256.HashData(pngBytes));
            var now = DateTimeOffset.UtcNow;
            if (imageHash == _lastClipboardImageHash && now - _lastClipboardImageAt < TimeSpan.FromSeconds(2))
            {
                return;
            }

            _lastClipboardImageHash = imageHash;
            _lastClipboardImageAt = now;
            var path = _store.CreateScreenshotPath();
            File.WriteAllBytes(path, pngBytes);

            Items.Insert(0, new ShelfItem
            {
                Kind = ShelfItemKind.Screenshot,
                Path = path,
                DisplayName = System.IO.Path.GetFileName(path),
                CreatedUtc = DateTimeOffset.UtcNow,
                ExpiresUtc = _settings.RetentionHours == 0 ? null : DateTimeOffset.UtcNow.AddHours(_settings.RetentionHours)
            });
            _store.Save(Items);
            ShowShelf();
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
        }
        catch (IOException)
        {
        }
    }

    private static byte[]? TryReadClipboardPng()
    {
        // Some screenshot tools publish both a native PNG and a generic DIB.
        // Prefer the original PNG so a stale/blank synthesized bitmap cannot mask it.
        try
        {
            var data = System.Windows.Clipboard.GetDataObject();
            if (data is not null)
            {
                foreach (var format in new[] { "PNG", "image/png" })
                {
                    if (!data.GetDataPresent(format))
                    {
                        continue;
                    }

                    var payload = data.GetData(format);
                    byte[]? bytes = payload switch
                    {
                        byte[] array => array,
                        MemoryStream memory => memory.ToArray(),
                        Stream stream => CopyToBytes(stream),
                        _ => null
                    };

                    if (bytes is not null && IsValidImage(bytes))
                    {
                        return bytes;
                    }
                }
            }
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
        }
        catch (IOException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (ArgumentException)
        {
        }

        try
        {
            if (System.Windows.Clipboard.GetImage() is BitmapSource image
                && image.PixelWidth > 0 && image.PixelHeight > 0)
            {
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var stream = new MemoryStream();
                encoder.Save(stream);
                var bytes = stream.ToArray();
                if (IsValidImage(bytes))
                {
                    return bytes;
                }
            }
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
        }
        catch (IOException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (ArgumentException)
        {
        }

        try
        {
            using var bitmap = Forms.Clipboard.GetImage();
            if (bitmap is not null)
            {
                using var stream = new MemoryStream();
                bitmap.Save(stream, ImageFormat.Png);
                return stream.ToArray();
            }
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
        }
        catch (IOException)
        {
        }
        catch (InvalidOperationException)
        {
        }
        catch (ArgumentException)
        {
        }

        return null;
    }

    private static byte[] CopyToBytes(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static bool IsValidImage(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var decoder = new BitmapImage();
            decoder.BeginInit();
            decoder.CacheOption = BitmapCacheOption.OnLoad;
            decoder.StreamSource = stream;
            decoder.EndInit();
            return decoder.PixelWidth > 0 && decoder.PixelHeight > 0;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or ArgumentException)
        {
            return false;
        }
    }

    private void AddRetentionOption(Forms.ToolStripMenuItem parent, string label, int hours)
    {
        var option = new Forms.ToolStripMenuItem(AppLanguage.Text(label)) { Checked = _settings.RetentionHours == hours, Tag = label };
        option.Click += (_, _) =>
        {
            _settings.RetentionHours = hours;
            _settingsStore.Save(_settings);
            var now = DateTimeOffset.UtcNow;
            foreach (var item in Items.Where(item => item.Kind == ShelfItemKind.Screenshot && !item.IsPinned))
            {
                item.ExpiresUtc = hours == 0 ? null : now.AddHours(hours);
            }

            _store.Save(Items);
            foreach (Forms.ToolStripMenuItem sibling in parent.DropDownItems)
            {
                sibling.Checked = ReferenceEquals(sibling, option);
            }
        };
        parent.DropDownItems.Add(option);
    }

    private void SetStartWithWindows(bool enabled)
    {
        const string runKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using var runKey = Registry.CurrentUser.OpenSubKey(runKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(runKeyPath, writable: true);
        if (enabled)
        {
            runKey.SetValue("EdgeShelf", $"\"{Environment.ProcessPath}\"");
        }
        else
        {
            runKey.DeleteValue("EdgeShelf", throwOnMissingValue: false);
        }

        _settings.StartWithWindows = enabled;
        _settingsStore.Save(_settings);
    }

    private void Items_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsList.SelectedItem is ShelfItem { Kind: ShelfItemKind.Screenshot, Exists: true } item)
        {
            var preview = new PreviewWindow(item.Path) { Owner = this };
            preview.Show();
        }
    }

    private void Item_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is ShelfItem item)
        {
            if (!ItemsList.SelectedItems.Contains(item))
            {
                ItemsList.SelectedItems.Clear();
                ItemsList.SelectedItems.Add(item);
            }

            var imageCount = GetSelectedImageItems().Count;
            if (element.ContextMenu is not { } contextMenu) return;
            foreach (var option in contextMenu.Items.OfType<WpfMenuItem>())
            {
                if (option.Tag is not string key) continue;
                option.Header = key == "combineImagesToPdf"
                    ? string.Format(AppLanguage.Text(key), imageCount)
                    : AppLanguage.Text(key);
                if (key == "openLocation") option.IsEnabled = item.Exists;
                if (key == "combineImagesToPdf") option.IsEnabled = imageCount > 0;
            }
        }
    }

    private List<ShelfItem> GetSelectedImageItems() =>
        Items.Where(ItemsList.SelectedItems.Contains)
            .Where(item => item.Exists && (item.Kind == ShelfItemKind.Screenshot || ImagePdfService.IsSupportedImage(item.Path)))
            .ToList();

    private async void CombineImagesToPdf_Click(object sender, RoutedEventArgs e)
    {
        var selectedImages = GetSelectedImageItems();
        if (selectedImages.Count == 0) return;

        var saveDialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = AppLanguage.Text("savePdfTitle"),
            Filter = "PDF (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            FileName = $"EdgeShelf-Images-{DateTime.Now:yyyyMMdd-HHmm}.pdf",
            OverwritePrompt = true
        };
        if (saveDialog.ShowDialog(this) != true) return;

        var outputPath = saveDialog.FileName;
        var temporaryPath = Path.Combine(
            Path.GetDirectoryName(outputPath)!,
            $".{Path.GetFileNameWithoutExtension(outputPath)}-{Guid.NewGuid():N}.tmp.pdf");
        var sourcePaths = selectedImages.Select(image => image.Path).ToArray();
        Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try
        {
            await Task.Run(() => ImagePdfService.CreatePdf(sourcePaths, temporaryPath));
            File.Move(temporaryPath, outputPath, overwrite: true);

            var pdfItem = new ShelfItem
            {
                Kind = ShelfItemKind.File,
                Path = outputPath,
                DisplayName = Path.GetFileName(outputPath),
                CreatedUtc = DateTimeOffset.UtcNow
            };
            Items.Insert(0, pdfItem);
            _store.Save(Items);
            ItemsList.SelectedItems.Clear();
            ItemsList.SelectedItems.Add(pdfItem);
            System.Windows.MessageBox.Show(this, AppLanguage.Text("pdfCreated"), "EdgeShelf",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception)
        {
            System.Windows.MessageBox.Show(this, AppLanguage.Text("pdfCreateError"), "EdgeShelf",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            if (File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); } catch (IOException) { }
            }
        }
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if (GetContextItem(sender) is not { } item) return;
        try
        {
            if (item.Exists)
            {
                var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                var path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(item.Path));
                using var process = System.Diagnostics.Process.Start(explorer, $"/select,\"{path}\"");
                return;
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Explorer could not be started.
        }
        System.Windows.MessageBox.Show(this, AppLanguage.Text("locationError"), "EdgeShelf",
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void TogglePin_Click(object sender, RoutedEventArgs e)
    {
        if (GetContextItem(sender) is { } item)
        {
            item.IsPinned = !item.IsPinned;
            if (item.IsPinned)
            {
                item.ExpiresUtc = null;
            }
            else if (item.Kind == ShelfItemKind.Screenshot && _settings.RetentionHours > 0)
            {
                item.ExpiresUtc = DateTimeOffset.UtcNow.AddHours(_settings.RetentionHours);
            }

            _store.Save(Items);
        }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e)
    {
        if (GetContextItem(sender) is not { } item)
        {
            return;
        }

        Items.Remove(item);
        if (item.Kind == ShelfItemKind.Screenshot)
        {
            TryDelete(item.Path);
        }

        _store.Save(Items);
    }

    private static ShelfItem? GetContextItem(object sender)
    {
        if (sender is not WpfMenuItem menuItem || menuItem.Parent is not WpfContextMenu contextMenu)
        {
            return null;
        }

        return (contextMenu.PlacementTarget as FrameworkElement)?.DataContext as ShelfItem;
    }

    private void RefreshItems()
    {
        foreach (var item in Items)
        {
            item.RefreshDerivedState();
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var item in Items.Where(item => item.Kind == ShelfItemKind.Screenshot && !item.IsPinned && item.ExpiresUtc <= now).ToList())
        {
            Items.Remove(item);
            TryDelete(item.Path);
        }

        _store.Save(Items);
    }

    private static void TryDelete(string path)
    {
        var cacheRoot = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EdgeShelf", "cache")) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(path);
        if (!fullPath.StartsWith(cacheRoot, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (IOException)
        {
        }
    }

    private sealed class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool AddClipboardFormatListener(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern bool RemoveClipboardFormatListener(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();
    }
}
