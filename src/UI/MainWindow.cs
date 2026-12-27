using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Forms = System.Windows.Forms;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow : Window
    {
        internal readonly bool Testing;
        internal readonly Grid Root;
        internal readonly List<Zone> Zones = new List<Zone>();
        internal readonly Dictionary<Zone, MaskForm> Masks = new Dictionary<Zone, MaskForm>();
        internal readonly ToggleSwitch PassThrough;
        internal readonly Expander Shortcuts;
        internal AppearanceEditor Editor;
        internal BorderEditor BorderEditor;
        internal TransferDialog Transfer;
        internal RenameEditor RenameEditor;
        internal readonly IntPtr Handle;
        internal bool Master = true;
        internal ZoneStyle DefaultStyle { get; private set; } = ZoneStyle.FromZone(new Zone());
        private readonly StackPanel cards = new StackPanel { Spacing = 10 };
        private readonly Dictionary<Zone, ToggleSwitch> zoneSwitches = new Dictionary<Zone, ToggleSwitch>();
        private readonly Dictionary<Zone, Button> pasteButtons = new Dictionary<Zone, Button>();
        private readonly Dictionary<Zone, (CardStamp Stamp, Border Card)> cardCache = new Dictionary<Zone, (CardStamp, Border)>();
        private readonly record struct CardStamp(int Number, string Name, bool Polygon, CurveShape Curve, int Vertices,
            System.Drawing.Rectangle Bounds, ZoneStyle Style);
        private Border emptyCard;
        private readonly Grid body, listArea, listHeader;
        internal readonly ScrollViewer CardScroll, PageScroll;
        private readonly Border cardProbe;
        private readonly Expander shortcutsProbe;
        private readonly StackPanel measurementPanel;
        private ZoneStyle? copiedStyle;
        private bool layoutQueued, updatingConstraints;
        private int minimumWidthPx, minimumHeightPx;
        internal double RequiredCardHeight { get; private set; }
        internal double RequiredWindowHeight { get; private set; }
        internal bool UsesPageScrolling { get { return PageScroll.VerticalScrollMode == ScrollMode.Enabled; } }
        internal double? TestWorkAreaHeight { get; set; }
        internal SizeInt32 MinimumWindowSize { get { return new SizeInt32(minimumWidthPx, minimumHeightPx); } }
        private readonly TextBlock count, state;
        private readonly Button masterButton, undoButton, clearButton, importButton, exportButton;
        private readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
        private readonly Forms.ContextMenuStrip trayMenu = new Forms.ContextMenuStrip();
        private readonly Forms.ToolStripMenuItem trayToggle = new Forms.ToolStripMenuItem();
        private readonly Forms.ToolStripMenuItem traySpotlight = new Forms.ToolStripMenuItem("开启聚光灯");
        private readonly MenuFlyoutItem spotlightMenu = new MenuFlyoutItem { Text = "开启聚光灯" };
        private readonly MenuFlyoutItem followSpotlightMenu = new MenuFlyoutItem { Text = "开启鼠标跟随聚光灯" };
        private readonly MenuFlyoutItem circleSpotlightMenu = new MenuFlyoutItem { Text = "开启圆形固定聚光灯" };
        private readonly MenuFlyoutItem circleFollowSpotlightMenu = new MenuFlyoutItem { Text = "开启圆形跟随聚光灯" };
        private readonly Forms.ToolStripMenuItem trayCircleSpotlight = new Forms.ToolStripMenuItem("开启圆形固定聚光灯");
        private readonly Forms.ToolStripMenuItem trayCircleFollowSpotlight = new Forms.ToolStripMenuItem("开启圆形跟随聚光灯");
        private readonly Forms.ToolStripMenuItem trayFollowSpotlight = new Forms.ToolStripMenuItem("开启鼠标跟随聚光灯");
        private readonly List<SpotlightForm> spotlights = new List<SpotlightForm>();
        private readonly DispatcherQueueTimer spotlightTimer;
        private readonly DispatcherQueueTimer temporarySpotlightTimer;
        private readonly List<SpotlightForm> temporarySpotlights = new List<SpotlightForm>();
        private TemporarySpotlightWheel temporaryWheel;
        private int temporaryDiameter = 300, wheelRemainder;
        internal int TemporaryDiameter { get { return temporaryDiameter; } }
        internal int TemporarySpotlightCount { get { return temporarySpotlights.Count; } }
        private System.Drawing.Point? temporaryCursor;
        private bool spotlightFollow;
        private bool spotlightCircle;
        private System.Drawing.Size spotlightSize;
        private System.Drawing.Point? spotlightCursor;
        private readonly DispatcherQueueTimer keeper;
        private readonly DispatcherQueueTimer resourceCleanup;
        internal int CardCreationCount { get; private set; }
        internal int ResourceCleanupCount { get; private set; }
        internal int CachedCardCount { get { return cardCache.Count; } }
        private readonly WindowOrderWatcher orderWatcher;
        private bool orderQueued, hasVisibleOverlays;
        private readonly DesktopInterop.SubclassProc subclass;
        private readonly List<int> hotkeys = new List<int>();
        private Forms.Form selection;
        private bool selecting, closing, initialized, testStarted, syncingSwitch, exitRequested;
        internal bool IsSelecting { get { return selecting; } }
        internal bool ExitRequested { get { return exitRequested; } }
        internal bool ControllerClosed { get; private set; }
        private bool HasSettingsDialog { get { return Editor != null || BorderEditor != null || Transfer != null || RenameEditor != null; } }
        private int NextNumber { get { return Zones.Count == 0 ? 1 : Zones.Max(z => z.Number) + 1; } }
        private string warning = "";


        internal MainWindow(bool testing)
        {
            Testing = testing; Title = "屏幕遮罩";
            Handle = WinRT.Interop.WindowNative.GetWindowHandle(this);
            Root = new Grid { Name = "MainRoot", RequestedTheme = ElementTheme.Light, Background = Ui.Brush(0xf7f9fc) };
            Root.RowDefinitions.Add(new RowDefinition { Height = Ui.Auto }); Root.RowDefinitions.Add(new RowDefinition { Height = Ui.Star });
            Content = Root;
            ExtendsContentIntoTitleBar = true;
            var titleBar = new Grid { Height = 48, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Padding = new Thickness(18, 0, 145, 0) };
            var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            var brandIcon = Ui.Icon("\uE7F4", 16); brandIcon.Foreground = Ui.Brush(0x176be8); brand.Children.Add(brandIcon);
            brand.Children.Add(Ui.Text("屏幕遮罩", 13)); titleBar.Children.Add(brand); Ui.Put(Root, titleBar, 0); SetTitleBar(titleBar);
            AppWindow.TitleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            AppWindow.TitleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            AppWindow.TitleBar.ButtonForegroundColor = Windows.UI.Color.FromArgb(255, 25, 35, 49);
            AppWindow.TitleBar.ButtonInactiveForegroundColor = Windows.UI.Color.FromArgb(255, 120, 130, 145);
            AppWindow.TitleBar.ButtonHoverBackgroundColor = Windows.UI.Color.FromArgb(255, 230, 234, 240);
            AppWindow.TitleBar.ButtonHoverForegroundColor = Microsoft.UI.Colors.Black;
            if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.IsAlwaysOnTop = false;
            try { AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "ScreenCurtain.ico")); } catch { }

            body = new Grid { Padding = new Thickness(24, 12, 24, 20), RowSpacing = 16 };
            foreach (GridLength height in new[] { Ui.Auto, Ui.Auto, Ui.Auto, Ui.Auto, Ui.Star, Ui.Auto })
                body.RowDefinitions.Add(new RowDefinition { Height = height });
            PageScroll = new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollMode = ScrollMode.Disabled };
            Ui.Put(Root, PageScroll, 1);
            var addRow = Ui.Columns(Ui.Star, Ui.Star, Ui.Auto);
            var rectangle = Ui.Button("矩形框选", () => BeginSelection(false), true, "\uE739");
            var polygon = Ui.Button("多边形框选", () => BeginSelection(true), false, "\uE70F");
            ToolTipService.SetToolTip(rectangle, "按住鼠标拖拽 · Ctrl+Alt+R");
            ToolTipService.SetToolTip(polygon, "单击添加顶点，靠近起点后单击闭合；Enter / 双击完成，Esc 取消 · Ctrl+Alt+P");
            var more = new Button { Name = "MoreShapes", Content = Ui.Icon("\uE712", 16), Padding = new Thickness(9), MinWidth = 0,
                VerticalAlignment = VerticalAlignment.Stretch };
            var shapeMenu = new MenuFlyout();
            foreach (var item in new[] { ("椭圆 / 圆形", SelectionShape.Ellipse), ("三角形", SelectionShape.Triangle), ("圆角矩形", SelectionShape.RoundedRectangle) })
            {
                var entry = new MenuFlyoutItem { Text = item.Item1 };
                SelectionShape kind = item.Item2; entry.Click += (s, e) => BeginSelection(kind); shapeMenu.Items.Add(entry);
            }
            shapeMenu.Items.Add(new MenuFlyoutSeparator()); spotlightMenu.Click += (s, e) => ToggleSpotlight(); shapeMenu.Items.Add(spotlightMenu);
            followSpotlightMenu.Click += (s, e) => ToggleSpotlight(true); shapeMenu.Items.Add(followSpotlightMenu);
            circleSpotlightMenu.Click += (s, e) => ToggleSpotlight(false, true); shapeMenu.Items.Add(circleSpotlightMenu);
            circleFollowSpotlightMenu.Click += (s, e) => ToggleSpotlight(true, true); shapeMenu.Items.Add(circleFollowSpotlightMenu);
            more.Flyout = shapeMenu; ToolTipService.SetToolTip(more, "更多形状与聚光灯模式");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(more, "更多形状");
            Ui.Put(addRow, rectangle, 0, 0); Ui.Put(addRow, polygon, 0, 1); Ui.Put(addRow, more, 0, 2); Ui.Put(body, addRow, 0);
            var actionRow = Ui.Columns(Ui.Star, Ui.Auto, Ui.Auto);
            masterButton = Ui.Button("关闭已选中的遮罩", ToggleMaster);
            ToolTipService.SetToolTip(masterButton, "只控制下方独立开关已打开的选区；各选区的开关状态会保留。Ctrl+Alt+B");
            undoButton = Ui.Button("撤销", () => { if (Zones.Count > 0) RemoveZone(Zones[Zones.Count - 1]); });
            clearButton = Ui.Button("清空", ClearZones);
            Ui.Put(actionRow, masterButton, 0, 0); Ui.Put(actionRow, undoButton, 0, 1); Ui.Put(actionRow, clearButton, 0, 2); Ui.Put(body, actionRow, 1);
            state = Ui.Text("就绪", 14, 0x285487);
            state.FontWeight = Microsoft.UI.Text.FontWeights.SemiBold;
            var statusRow = Ui.Columns(Ui.Star, Ui.Auto);
            Ui.Put(statusRow, state, 0);
            Ui.Put(statusRow, freezeButton, 0, 1);
            Ui.Put(body, new Border { Background = Ui.Brush(0xebf2fc), CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 6, 8, 6), Child = statusRow }, 2);
            var optionRow = Ui.Columns(Ui.Star, Ui.Auto);
            var optionText = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
            optionText.Children.Add(Ui.Text("鼠标穿透", 14)); optionText.Children.Add(Ui.Text("允许操作遮罩下方的窗口", 12, 0x657184));
            PassThrough = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PassThrough, "允许鼠标穿透遮罩");
            PassThrough.Toggled += (s, e) => { if (initialized) { RefreshMasks(); SaveSettings(); } };
            Ui.Put(optionRow, optionText, 0, 0); Ui.Put(optionRow, PassThrough, 0, 1); Ui.Put(body, optionRow, 3);

            listArea = new Grid { RowSpacing = 10 };
            listArea.RowDefinitions.Add(new RowDefinition { Height = Ui.Auto }); listArea.RowDefinitions.Add(new RowDefinition { Height = Ui.Star });
            listHeader = Ui.Columns(Ui.Star, Ui.Auto, Ui.Auto, Ui.Auto);
            count = Ui.Text("选区 0", 13, 0x657184); Ui.Put(listHeader, count, 0);
            var defaultsButton = Ui.Button("默认设置", () => { }); defaultsButton.Name = "DefaultSettings";
            defaultsButton.Padding = new Thickness(10, 6, 10, 6);
            var defaultsMenu = new MenuFlyout();
            var defaultAppearance = new MenuFlyoutItem { Text = "默认外观设置" }; defaultAppearance.Click += (s, e) => _ = OpenDefaultAppearanceAsync();
            var defaultBorder = new MenuFlyoutItem { Text = "默认边框设置" }; defaultBorder.Click += (s, e) => _ = OpenDefaultBorderAsync();
            defaultsMenu.Items.Add(defaultAppearance); defaultsMenu.Items.Add(defaultBorder); defaultsButton.Flyout = defaultsMenu;
            ToolTipService.SetToolTip(defaultsButton, "设置之后框选、导入的新遮罩的默认外观与边框");
            importButton = Ui.Button("导入", () => _ = OpenTransferAsync(true));
            exportButton = Ui.Button("导出", () => _ = OpenTransferAsync(false));
            importButton.Padding = exportButton.Padding = new Thickness(10, 6, 10, 6);
            ToolTipService.SetToolTip(importButton, "输入或粘贴顶点坐标，也可从 TXT 追加选区，支持像素坐标和屏幕比例");
            ToolTipService.SetToolTip(exportButton, "将全部选区的顶点坐标保存为 TXT");
            Ui.Put(listHeader, defaultsButton, 0, 1); Ui.Put(listHeader, importButton, 0, 2); Ui.Put(listHeader, exportButton, 0, 3); Ui.Put(listArea, listHeader, 0);
            CardScroll = new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollMode = ScrollMode.Disabled, VerticalScrollMode = ScrollMode.Auto, Padding = new Thickness(0, 0, 4, 0) };
            Ui.Put(listArea, CardScroll, 1); Ui.Put(body, listArea, 4);

            Shortcuts = CreateShortcuts(false);
            Ui.Put(body, Shortcuts, 5);

            // Rooted probes inherit the real theme and text scaling, without drawing or taking layout space.
            cardProbe = CreateZoneCard(new Zone { Number = 100, Polygon = true, BorderEnabled = true, BorderWidth = 50, BorderStyle = 4,
                Points = new List<System.Drawing.Point> { new System.Drawing.Point(-1920, -1080), new System.Drawing.Point(3840, -1080), new System.Drawing.Point(0, 2160) } }, false);
            shortcutsProbe = CreateShortcuts(true); shortcutsProbe.IsTabStop = false; shortcutsProbe.IsEnabled = false;
            measurementPanel = new StackPanel(); measurementPanel.Children.Add(cardProbe); measurementPanel.Children.Add(shortcutsProbe);
            var measurementHost = new Canvas { Width = 0, Height = 0, Opacity = 0, IsHitTestVisible = false,
                Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, 0, 0) } };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(measurementHost, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
            measurementHost.Children.Add(measurementPanel); Ui.Put(Root, measurementHost, 1);
            Root.SizeChanged += (s, e) => QueueLayoutConstraints();
            cards.SizeChanged += (s, e) => QueueLayoutConstraints();
            foreach (FrameworkElement element in body.Children) element.SizeChanged += (s, e) => QueueLayoutConstraints();

            trayMenu.Items.Add("打开控制面板", null, (s, e) => ShowController());
            trayToggle.Click += (s, e) => ToggleMaster(); trayMenu.Items.Add(trayToggle); trayMenu.Items.Add(new Forms.ToolStripSeparator());
            trayMenu.Items.Add("矩形框选", null, (s, e) => BeginSelection(false)); trayMenu.Items.Add("多边形框选", null, (s, e) => BeginSelection(true));
            var trayShapes = new Forms.ToolStripMenuItem("更多形状");
            trayShapes.DropDownItems.Add("椭圆 / 圆形", null, (s, e) => BeginSelection(SelectionShape.Ellipse));
            trayShapes.DropDownItems.Add("三角形", null, (s, e) => BeginSelection(SelectionShape.Triangle));
            trayShapes.DropDownItems.Add("圆角矩形", null, (s, e) => BeginSelection(SelectionShape.RoundedRectangle)); trayMenu.Items.Add(trayShapes);
            SetupFreezeControls();
            trayMenu.Items.Add(new Forms.ToolStripSeparator());
            traySpotlight.Click += (s, e) => ToggleSpotlight(); trayMenu.Items.Add(traySpotlight);
            trayFollowSpotlight.Click += (s, e) => ToggleSpotlight(true); trayMenu.Items.Add(trayFollowSpotlight);
            trayCircleSpotlight.Click += (s, e) => ToggleSpotlight(false, true); trayMenu.Items.Add(trayCircleSpotlight);
            trayCircleFollowSpotlight.Click += (s, e) => ToggleSpotlight(true, true); trayMenu.Items.Add(trayCircleFollowSpotlight);
            trayMenu.Items.Add(new Forms.ToolStripSeparator()); trayMenu.Items.Add("退出", null, (s, e) => RequestExit());
            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath); tray.Text = "屏幕遮罩"; tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += (s, e) => ShowController(); tray.Visible = !Testing;
            subclass = WindowProc; DesktopInterop.SetWindowSubclass(Handle, subclass, new UIntPtr(1), UIntPtr.Zero);
            if (!Testing)
            {
                LoadSettings();
                Forms.Keys[] keys = { Forms.Keys.B, Forms.Keys.R, Forms.Keys.P, Forms.Keys.Q, Forms.Keys.Space, Forms.Keys.F, Forms.Keys.U };
                var unavailable = new List<string>();
                for (int i = 0; i < keys.Length; i++)
                    if (Native.RegisterHotKey(Handle, i + 1, 0x4003, (uint)keys[i])) hotkeys.Add(i + 1); else unavailable.Add("Ctrl+Alt+" + keys[i]);
                if (unavailable.Count > 0 && warning.Length == 0) warning = "快捷键被占用：" + string.Join("、", unavailable);
            }
            initialized = true;
            RebuildCards(); RefreshMasks();
            keeper = DispatcherQueue.CreateTimer(); keeper.Interval = TimeSpan.FromSeconds(1);
            keeper.Tick += (s, e) => MaintainOverlayOrder();
            if (!Testing && hasVisibleOverlays) keeper.Start();
            spotlightTimer = DispatcherQueue.CreateTimer(); spotlightTimer.Interval = TimeSpan.FromMilliseconds(33);
            spotlightTimer.Tick += (s, e) => UpdateFollowingSpotlight();
            temporarySpotlightTimer = DispatcherQueue.CreateTimer(); temporarySpotlightTimer.Interval = TimeSpan.FromMilliseconds(33);
            temporarySpotlightTimer.Tick += (s, e) => { if (!TemporarySpotlightWheel.ShortcutHeld()) EndTemporarySpotlight(); else UpdateTemporarySpotlight(); };
            resourceCleanup = DispatcherQueue.CreateTimer(); resourceCleanup.Interval = TimeSpan.FromSeconds(2); resourceCleanup.IsRepeating = false;
            resourceCleanup.Tick += (s, e) => ReleaseIdleResources();
            if (!Testing) orderWatcher = new WindowOrderWatcher(QueueOverlayOrder);
            Closed += (s, e) => { ControllerClosed = true; Shutdown(); Microsoft.UI.Xaml.Application.Current.Exit(); };
            var working = Forms.Screen.PrimaryScreen.WorkingArea;
            double scale = DesktopInterop.GetDpiForWindow(Handle) / 96.0;
            int width = Math.Min((int)(520 * scale), working.Width - 40), heightPx = Math.Min((int)(720 * scale), working.Height - 40);
            AppWindow.MoveAndResize(new RectInt32(Testing ? working.Right + 500 : working.X + (working.Width - width) / 2,
                Testing ? working.Bottom + 500 : working.Y + (working.Height - heightPx) / 2, width, heightPx));
            Root.Loaded += (s, e) =>
            {
                Root.XamlRoot.Changed += (sender, args) => QueueLayoutConstraints();
                Root.UpdateLayout(); UpdateLayoutConstraints();
                ScheduleResourceCleanup();
                if (Testing && !testStarted)
                {
                    testStarted = true;
                    if (Program.Arguments[0] == "--self-test-startup")
                    {
                        File.WriteAllText(Program.Arguments[1], "PASS: WinUI loaded");
                        DispatcherQueue.TryEnqueue(RequestExit);
                    }
#if SCREEN_CURTAIN_TESTS
                    else _ = RunTestsAsync();
#endif
                }
            };
        }
        private IntPtr WindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l, UIntPtr id, UIntPtr data)
        {
            if (msg == 0x0010 && !exitRequested && !closing)
            {
                DispatcherQueue.TryEnqueue(HideToTray); return IntPtr.Zero;
            }
            if (msg == Native.ShowMessage) { DispatcherQueue.TryEnqueue(ShowController); return IntPtr.Zero; }
            if (msg == 0x0005 && w.ToInt32() == 1) DispatcherQueue.TryEnqueue(ScheduleResourceCleanup);
            if (msg == Native.WM_HOTKEY)
            {
                int key = w.ToInt32();
                DispatcherQueue.TryEnqueue(() =>
                {
                    switch (key)
                    {
                        case 1: ToggleMaster(); break;
                        case 2: BeginSelection(false); break;
                        case 3: BeginSelection(true); break;
                        case 4: RequestExit(); break;
                        case 5 when TemporarySpotlightWheel.ShortcutHeld(): BeginTemporarySpotlight(); break;
                        case 6: BeginFreeze(); break;
                        case 7: ReleaseLastFrame(); break;
                    }
                });
                return IntPtr.Zero;
            }
            if (msg == 0x0024 && l != IntPtr.Zero)
            {
                var limits = Marshal.PtrToStructure<DesktopInterop.MinMax>(l);
                double scale = DesktopInterop.GetDpiForWindow(h) / 96.0;
                var work = Forms.Screen.FromHandle(h).WorkingArea;
                limits.MinTrack.X = Math.Min(work.Width, minimumWidthPx > 0 ? minimumWidthPx : (int)(420 * scale));
                limits.MinTrack.Y = Math.Min(work.Height, minimumHeightPx > 0 ? minimumHeightPx : (int)(600 * scale));
                Marshal.StructureToPtr(limits, l, false); return IntPtr.Zero;
            }
            return DesktopInterop.DefSubclassProc(h, msg, w, l);
        }
        private static Expander CreateShortcuts(bool expanded)
        {
            var content = new StackPanel { Spacing = 7 };
            foreach (string label in new[] { "Ctrl+Alt+B   打开 / 关闭已选遮罩", "Ctrl+Alt+Q   退出并移除遮罩", "Ctrl+Alt+R   矩形框选", "Ctrl+Alt+P   多边形框选", "Ctrl+Alt+F   框选冻结", "Ctrl+Alt+U   解除最近冻结", "按住 Ctrl+Alt+空格   临时聚光 · 滚轮调大小" })
                content.Children.Add(Ui.Text(label, 12, 0x657184));
            return new Expander { Header = "快捷键", Content = content, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Bottom,
                ExpandDirection = ExpandDirection.Up, IsExpanded = expanded };
        }
        private void QueueLayoutConstraints()
        {
            if (closing || !Root.IsLoaded || layoutQueued || updatingConstraints) return;
            layoutQueued = true;
            DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
            {
                layoutQueued = false;
                if (!closing) { Root.UpdateLayout(); UpdateLayoutConstraints(); }
            });
        }
        internal void UpdateLayoutConstraints()
        {
            if (closing || updatingConstraints || Root.ActualWidth < 1 || cardProbe == null) return;
            if (AppWindow.Presenter is OverlappedPresenter presenter && presenter.State == OverlappedPresenterState.Minimized) return;
            updatingConstraints = true;
            try
            {
                double width = Math.Max(1, body.ActualWidth - body.Padding.Left - body.Padding.Right);
                // Reserve scrollbar width even with one zone, so adding more zones cannot invalidate the minimum.
                cardProbe.Width = Math.Max(1, width - CardScroll.Padding.Right - 16);
                shortcutsProbe.Width = width;
                measurementPanel.Measure(new Windows.Foundation.Size(width, double.PositiveInfinity));
                RequiredCardHeight = Math.Max(cardProbe.DesiredSize.Height,
                    cards.Children.OfType<FrameworkElement>().Select(c => c.DesiredSize.Height).DefaultIfEmpty(0).Max());
                double fixedRows = body.Children.OfType<FrameworkElement>().Where(c => c != listArea && c != Shortcuts).Sum(c => c.DesiredSize.Height);
                RequiredWindowHeight = 48 + body.Padding.Top + body.Padding.Bottom + body.RowSpacing * (body.RowDefinitions.Count - 1) + fixedRows +
                    listHeader.DesiredSize.Height + listArea.RowSpacing + RequiredCardHeight + shortcutsProbe.DesiredSize.Height + 8;
                double scale = Root.XamlRoot.RasterizationScale;
                var work = Forms.Screen.FromHandle(Handle).WorkingArea;
                int workHeight = Testing && TestWorkAreaHeight.HasValue ? Math.Min(work.Height, (int)(TestWorkAreaHeight.Value * scale)) : work.Height;
                int chromeHeight = Math.Max(0, AppWindow.Size.Height - AppWindow.ClientSize.Height);
                int chromeWidth = Math.Max(0, AppWindow.Size.Width - AppWindow.ClientSize.Width);
                int requiredPx = (int)Math.Ceiling(RequiredWindowHeight * scale) + chromeHeight;
                minimumWidthPx = Math.Min(work.Width, (int)Math.Ceiling(420 * scale) + chromeWidth);
                minimumHeightPx = Math.Min(workHeight, requiredPx);
                bool fallback = requiredPx > workHeight;
                body.Height = fallback ? RequiredWindowHeight - 48 : double.NaN;
                PageScroll.VerticalScrollMode = fallback ? ScrollMode.Enabled : ScrollMode.Disabled;
                PageScroll.VerticalScrollBarVisibility = fallback ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
                if (!fallback && PageScroll.VerticalOffset > 0) PageScroll.ChangeView(null, 0, null, true);
                int targetWidth = Math.Clamp(AppWindow.Size.Width, minimumWidthPx, work.Width);
                int targetHeight = Math.Clamp(AppWindow.Size.Height, minimumHeightPx, workHeight);
                if (targetWidth != AppWindow.Size.Width || targetHeight != AppWindow.Size.Height)
                    AppWindow.Resize(new SizeInt32(targetWidth, targetHeight));
                if (!Testing && (AppWindow.Position.X < work.Left || AppWindow.Position.Y < work.Top ||
                    AppWindow.Position.X + targetWidth > work.Right || AppWindow.Position.Y + targetHeight > work.Bottom))
                    AppWindow.Move(new PointInt32(Math.Clamp(AppWindow.Position.X, work.Left, work.Right - targetWidth),
                        Math.Clamp(AppWindow.Position.Y, work.Top, work.Bottom - targetHeight)));
            }
            finally { updatingConstraints = false; }
        }
        internal void ShowController()
        {
            if (closing) return;
            if (selection != null) { selection.Activate(); return; }
            if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.Restore();
            AppWindow.Show(); Activate(); MaintainOverlayOrder();
        }
        internal void HideToTray()
        {
            if (closing || exitRequested) return;
            AppWindow.Hide(); Shortcuts.IsExpanded = false;
            Editor?.Hide(); BorderEditor?.Hide(); Transfer?.Hide(); RenameEditor?.Hide();
            FlushSettings();
            ScheduleResourceCleanup();
        }
        private void ScheduleResourceCleanup()
        {
            if (closing || resourceCleanup == null) return;
            resourceCleanup.Stop(); resourceCleanup.Start();
        }
        internal void ReleaseIdleResources()
        {
            if (closing || selecting || HasSettingsDialog) return;
            // A full-desktop drawing/editor bitmap must not stay cached after its form closes.
            System.Drawing.BufferedGraphicsManager.Current.Invalidate();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: false, compacting: false);
            ResourceCleanupCount++;
        }
        internal void RequestExit()
        {
            if (exitRequested) return;
            exitRequested = true; Close();
        }
        private void QueueOverlayOrder()
        {
            if (closing || !hasVisibleOverlays || orderQueued) return;
            orderQueued = true;
            DispatcherQueue.TryEnqueue(() => { orderQueued = false; MaintainOverlayOrder(); });
        }
        internal bool MaintainOverlayOrder()
        {
            if (closing || !hasVisibleOverlays || selecting || Transfer != null || trayMenu.Visible || Masks.Values.Any(m => m.ContextMenuStrip.Visible)) return false;
            var group = new List<IntPtr>(Zones.Count + frozenFrames.Count + temporarySpotlights.Count + spotlights.Count);
            foreach (var frame in frozenFrames)
                if (frame.Toolbar is { Visible: true } toolbar) group.Add(toolbar.Handle);
            foreach (var spot in temporarySpotlights) if (spot.Visible) group.Add(spot.Handle);
            foreach (var spot in spotlights) if (spot.Visible) group.Add(spot.Handle);
            for (int i = Zones.Count - 1; i >= 0; --i)
            {
                var mask = Masks[Zones[i]];
                if (mask.Visible) group.Add(mask.Handle);
            }
            // Masks cover frozen pixels. Most recent snapshots cover earlier ones.
            for (int i = frozenFrames.Count - 1; i >= 0; --i)
                if (frozenFrames[i].Visible) group.Add(frozenFrames[i].Handle);
            return OverlayOrder.Ensure(group, Environment.ProcessId);
        }
        internal void BeginSelection(bool polygon) { BeginSelection(polygon ? SelectionShape.Polygon : SelectionShape.Rectangle); }
        private void UpdateState()
        {
            int visible = Masks.Values.Count(m => m.Visible);
            bool active = visible > 0 || frozenFrames.Count > 0 || spotlights.Any(s => s.Visible) || temporarySpotlights.Any(s => s.Visible);
            if (active != hasVisibleOverlays)
            {
                hasVisibleOverlays = active;
                if (!Testing && keeper != null)
                {
                    if (active) keeper.Start(); else keeper.Stop();
                }
            }
            string masterLabel = Master ? "关闭已选中的遮罩" : "打开已选中的遮罩";
            masterButton.Content = masterLabel;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(masterButton, masterLabel);
            masterButton.IsEnabled = undoButton.IsEnabled = clearButton.IsEnabled = Zones.Count > 0;
            exportButton.IsEnabled = Zones.Count > 0;
            trayToggle.Text = masterLabel; trayToggle.Enabled = Zones.Count > 0;
            count.Text = "选区  " + Zones.Count;
            state.Text = warning.Length > 0 ? warning : spotlights.Count > 0 ? (spotlightFollow ? "鼠标跟随聚光灯已开启" : "固定聚光灯已开启") + " · 在更多形状或托盘菜单中关闭" : Zones.Count == 0 ? "就绪 · 点击矩形或多边形按钮开始。" : visible > 0 ? "遮罩已开启 · " + visible + " 个区域显示中" : "遮罩已隐藏 · 已保留 " + Zones.Count + " 个选区";
            if (frozenFrames.Count > 0 && warning.Length == 0 && spotlights.Count == 0 && Zones.Count == 0)
                state.Text = "画面已冻结 · Ctrl+Alt+U 解除最近一处";
            tray.Text = "屏幕遮罩 · " + visible + " / " + Zones.Count + " 个区域显示" +
                (frozenFrames.Count == 0 ? "" : $" · 冻结 {frozenFrames.Count} 处");
        }
        internal void Shutdown()
        {
            if (closing) return; closing = true;
            copiedStyle = null;
            keeper?.Stop(); resourceCleanup?.Stop(); orderWatcher?.Dispose(); Editor?.Hide(); BorderEditor?.Hide(); Transfer?.Hide(); RenameEditor?.Hide(); if (selection != null && !selection.IsDisposed) selection.Close();
            ReleaseAllFrames(); EndTemporarySpotlight(); StopSpotlight(); FlushSettings(); foreach (MaskForm mask in Masks.Values) mask.Dispose(); Masks.Clear();
            foreach (int id in hotkeys) Native.UnregisterHotKey(Handle, id); hotkeys.Clear();
            tray.Visible = false; tray.Dispose(); trayMenu.Dispose(); DesktopInterop.RemoveWindowSubclass(Handle, subclass, new UIntPtr(1));
        }
    }
}
