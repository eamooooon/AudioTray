using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using MediaColor = System.Windows.Media.Color;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaFontFamily = System.Windows.Media.FontFamily;
using MediaPoint = System.Windows.Point;
using WpfWindow = System.Windows.Window;
using WpfPanel = System.Windows.Controls.Panel;
using WpfCursors = System.Windows.Input.Cursors;

namespace AudioTray
{
    internal sealed class TrayFlyoutWindow : WpfWindow
    {
        private const double PanelWidth = 306;
        private const double MaxContentHeight = 270;
        private const int AcrylicOpacityPercent = 10;

        private static readonly MediaFontFamily UiFont = new MediaFontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        private static readonly Dictionary<string, BitmapSource> AppIconCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);

        private readonly TrayAppContext context;
        private readonly Grid rootGrid;
        private readonly Border switcherBorder;
        private readonly UniformGrid switcherGrid;
        private readonly Border topSeparator;
        private readonly Border bottomSeparator;
        private readonly ScrollViewer listScroller;
        private readonly StackPanel masterHost;
        private readonly StackPanel listStack;
        private readonly UniformGrid footerGrid;
        private readonly DispatcherTimer refreshTimer;
        private readonly ColorFlyoutWindow colorWindow;

        private int selectedTab; // 0 = Output, 1 = Input, 2 = Mixer, 3 = Settings
        private int lastAudioTab;
        private bool dark;
        private bool isClosed;
        private bool isDraggingSlider;
        private bool hiddenMixerExpanded;
        private bool recordingHotkey;
        private bool recordingInputHotkey;
        private string hotkeyErrorMessage;
        private System.Drawing.Point? lastPhysicalAnchor;
        private int pinnedBottomPhysY;
        private bool hasPinnedBottom;

        private FlyoutVolumeBar activeMasterBar;
        private string defaultOutputId;
        private string defaultInputId;

        public bool IsClosed { get { return isClosed; } }

        public void WarmUp()
        {
            if (isClosed) return;
            new WindowInteropHelper(this).EnsureHandle();
            ApplyWindowChrome();
        }

        public TrayFlyoutWindow(TrayAppContext context)
        {
            this.context = context;
            Title = "AudioTray";
            WindowStyle = WindowStyle.None;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowsTransparency = false;
            Background = MediaBrushes.Transparent;
            Left = -32000;
            Top = -32000;
            Width = PanelWidth;
            SizeToContent = SizeToContent.Height;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.Auto);

            rootGrid = new Grid { Background = MediaBrushes.Transparent };
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: switcher
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: top separator
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 2: master volume (output/input)
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: scrollable list
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 4: bottom separator
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 5: footer toolbar

            switcherGrid = new UniformGrid { Columns = 3, Rows = 1 };
            switcherBorder = new Border
            {
                CornerRadius = new CornerRadius(7),
                Margin = new Thickness(12, 10, 12, 6),
                Padding = new Thickness(3),
                BorderThickness = new Thickness(1),
                Child = switcherGrid
            };
            Grid.SetRow(switcherBorder, 0);
            rootGrid.Children.Add(switcherBorder);

            topSeparator = new Border { Height = 1, Margin = new Thickness(12, 2, 12, 4), SnapsToDevicePixels = true };
            Grid.SetRow(topSeparator, 1);
            rootGrid.Children.Add(topSeparator);

            masterHost = new StackPanel { Margin = new Thickness(12, 0, 12, 0) };
            Grid.SetRow(masterHost, 2);
            rootGrid.Children.Add(masterHost);

            listStack = new StackPanel { Margin = new Thickness(12, 4, 12, 6) };
            listScroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = MaxContentHeight,
                Content = listStack,
                Background = MediaBrushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Focusable = false,
                FocusVisualStyle = null
            };
            listScroller.Resources.Add(typeof(ScrollBar), CreateSlimScrollBarStyle());
            Grid.SetRow(listScroller, 3);
            rootGrid.Children.Add(listScroller);

            bottomSeparator = new Border { Height = 1, Margin = new Thickness(12, 2, 12, 8), SnapsToDevicePixels = true };
            Grid.SetRow(bottomSeparator, 4);
            rootGrid.Children.Add(bottomSeparator);

            footerGrid = new UniformGrid { Columns = 2, Rows = 1, Margin = new Thickness(12, 0, 12, 12) };
            Grid.SetRow(footerGrid, 5);
            rootGrid.Children.Add(footerGrid);

            colorWindow = new ColorFlyoutWindow();

            Content = rootGrid;

            refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            refreshTimer.Tick += delegate
            {
                if (IsVisible && !isDraggingSlider && !colorWindow.IsVisible)
                {
                    RefreshActiveTab(false);
                }
            };

            SourceInitialized += delegate
            {
                ApplyWindowChrome();
            };

            SizeChanged += delegate
            {
                if (IsVisible && hasPinnedBottom && lastPhysicalAnchor.HasValue)
                {
                    PlaceWindowPhysical(lastPhysicalAnchor.Value, true);
                    Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate
                    {
                        if (!isClosed && IsVisible && lastPhysicalAnchor.HasValue)
                        {
                            PlaceWindowPhysical(lastPhysicalAnchor.Value, true);
                        }
                    }));
                }
            };

            Deactivated += delegate
            {
                if (!colorWindow.IsVisible && IsVisible)
                {
                    HideFlyout();
                }
            };

            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (recordingHotkey)
                {
                    HandleHotkeyRecord(e);
                    return;
                }
                if (e.Key == Key.Escape)
                {
                    if (colorWindow.IsVisible)
                    {
                        colorWindow.Hide();
                        Activate();
                    }
                    else if (selectedTab == 3)
                    {
                        selectedTab = lastAudioTab;
                        RebuildSwitcher();
                        RebuildFooter();
                        RefreshActiveTab(true);
                    }
                    else
                    {
                        HideFlyout();
                    }
                    e.Handled = true;
                }
            };

            Closed += delegate
            {
                isClosed = true;
                refreshTimer.Stop();
                if (!colorWindow.IsClosed) colorWindow.Close();
            };

            dark = context.IsDarkMode;
            RebuildFooter();
            RebuildSwitcher();
            ApplyPaletteColors();
        }

        public void ShowNearTray(System.Drawing.Point physicalAnchor, int? targetTab = null)
        {
            if (isClosed) return;
            recordingHotkey = false;
            hotkeyErrorMessage = null;
            if (targetTab.HasValue)
            {
                if (targetTab.Value >= 0 && targetTab.Value <= 2) lastAudioTab = targetTab.Value;
                selectedTab = targetTab.Value;
            }
            lastPhysicalAnchor = physicalAnchor;
            dark = context.IsDarkMode;
            ApplyPaletteColors();
            RebuildSwitcher();
            RebuildFooter();
            RefreshActiveTab(true);

            // Keep off-screen while measuring and applying Acrylic/DPI scale so the first visible frame is already at the final position.
            hasPinnedBottom = false;
            if (!IsVisible)
            {
                Left = -32000;
                Top = -32000;
                Show();
            }
            ApplyPerMonitorScale(physicalAnchor);
            ApplyWindowChrome();
            UpdateLayout();
            PlaceWindowPhysical(physicalAnchor, false);
            Activate();
            refreshTimer.Start();
        }

        private void ApplyPerMonitorScale(System.Drawing.Point physicalAnchor)
        {
            var metrics = AcrylicChrome.GetMonitorMetrics(physicalAnchor);
            var wpfScale = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                wpfScale = source.CompositionTarget.TransformToDevice.M11;
            }
            if (wpfScale <= 0) wpfScale = 1.0;
            var ratio = metrics.Scale / wpfScale;
            Width = Math.Round(PanelWidth * ratio);
            if (Math.Abs(ratio - 1.0) > 0.01)
            {
                var st1 = new ScaleTransform(ratio, ratio);
                st1.Freeze();
                rootGrid.LayoutTransform = st1;
            }
            else
            {
                rootGrid.LayoutTransform = Transform.Identity;
            }
        }

        private void PlaceWindowPhysical(System.Drawing.Point physicalAnchor, bool keepPinnedBottom)
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;

            var metrics = AcrylicChrome.GetMonitorMetrics(physicalAnchor);
            var wpfScale = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                wpfScale = source.CompositionTarget.TransformToDevice.M11;
            }
            if (wpfScale <= 0) wpfScale = 1.0;

            var rect = AcrylicChrome.GetWindowPhysicalRect(handle);
            var physW = Math.Max(rect.Right - rect.Left, (int)Math.Ceiling(ActualWidth * wpfScale));
            var physH = Math.Max(rect.Bottom - rect.Top, (int)Math.Ceiling(ActualHeight * wpfScale));
            if (physW < 1) physW = 1;
            if (physH < 1) physH = 1;
            var gap = (int)Math.Round(8.0 * metrics.Scale);

            var workLeft = (int)Math.Round(metrics.WorkLeft);
            var workTop = (int)Math.Round(metrics.WorkTop);
            var workRight = (int)Math.Round(metrics.WorkRight);
            var workBottom = (int)Math.Round(metrics.WorkBottom);

            var x = Math.Max(workLeft + gap, Math.Min(physicalAnchor.X - physW / 2, workRight - physW - gap));
            int y;
            if (keepPinnedBottom && hasPinnedBottom)
            {
                y = Math.Max(workTop + gap, Math.Min(pinnedBottomPhysY - physH, workBottom - physH - gap));
            }
            else
            {
                y = physicalAnchor.Y - physH - gap;
                if (y < workTop + gap) y = physicalAnchor.Y + gap;
                y = Math.Max(workTop + gap, Math.Min(y, workBottom - physH - gap));
                pinnedBottomPhysY = y + physH;
                hasPinnedBottom = true;
            }

            AcrylicChrome.MoveWindowPhysical(handle, x, y);
        }

        public void HideFlyout()
        {
            recordingHotkey = false;
            hotkeyErrorMessage = null;
            if (colorWindow.IsVisible) colorWindow.Hide();
            refreshTimer.Stop();
            if (IsVisible) Hide();
        }

        public void ApplyTheme()
        {
            if (isClosed) return;
            dark = context.IsDarkMode;
            ApplyWindowChrome();
            ApplyPaletteColors();
            RebuildSwitcher();
            RebuildFooter();
            if (IsVisible) RefreshActiveTab(false);
        }

        public void RefreshFromContext()
        {
            if (isClosed) return;
            if (IsVisible && !isDraggingSlider)
            {
                RefreshActiveTab(false);
            }
        }

        public void RefreshCurrentDeviceStateFromContext()
        {
            if (isClosed || !IsVisible || isDraggingSlider) return;
            if (selectedTab == 0)
            {
                RefreshActiveTab(false);
            }
        }

        private void ApplyWindowChrome()
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero) return;
            AcrylicChrome.HideFromAltTab(handle);
            AcrylicChrome.ApplyAcrylic(handle, dark, AcrylicOpacityPercent);
        }

        private void ApplyPaletteColors()
        {
            rootGrid.Background = MediaBrushes.Transparent;
            switcherBorder.Background = Brush(dark ? MediaColor.FromArgb(0x38, 0x00, 0x00, 0x00) : MediaColor.FromArgb(0x12, 0x00, 0x00, 0x00));
            switcherBorder.BorderBrush = Brush(dark ? MediaColor.FromArgb(0x20, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x16, 0x00, 0x00, 0x00));
            var sep = Brush(dark ? MediaColor.FromArgb(0x1C, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x18, 0x00, 0x00, 0x00));
            topSeparator.Background = sep;
            bottomSeparator.Background = sep;
        }

        private void RebuildSwitcher()
        {
            switcherGrid.Children.Clear();
            var labels = new[] { "输出", "输入", "混音" };
            for (var i = 0; i < labels.Length; i++)
            {
                var tabIndex = i;
                var active = tabIndex == selectedTab;
                var normalBg = active
                    ? Brush(dark ? MediaColor.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x52, 0xFF, 0xFF, 0xFF))
                    : MediaBrushes.Transparent;
                var hoverBg = Brush(dark ? MediaColor.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x12, 0x00, 0x00, 0x00));
                var borderBrush = active
                    ? Brush(dark ? MediaColor.FromArgb(0x26, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x1C, 0x00, 0x00, 0x00))
                    : MediaBrushes.Transparent;

                var text = new TextBlock
                {
                    Text = labels[i],
                    FontFamily = UiFont,
                    FontSize = 11,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = Brush(active ? PrimaryColor : SecondaryColor),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var pill = new Border
                {
                    Height = 25,
                    CornerRadius = new CornerRadius(5),
                    Margin = new Thickness(1, 0, 1, 0),
                    Background = normalBg,
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(1),
                    Cursor = WpfCursors.Hand,
                    Child = text
                };
                if (!active)
                {
                    pill.MouseEnter += delegate { pill.Background = hoverBg; };
                    pill.MouseLeave += delegate { pill.Background = MediaBrushes.Transparent; };
                }
                pill.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    if (selectedTab != tabIndex)
                    {
                        recordingHotkey = false;
                        hotkeyErrorMessage = null;
                        selectedTab = tabIndex;
                        lastAudioTab = tabIndex;
                        if (colorWindow.IsVisible) colorWindow.Hide();
                        RebuildSwitcher();
                        RebuildFooter();
                        RefreshActiveTab(true);
                    }
                };
                switcherGrid.Children.Add(pill);
            }
        }

        private void RebuildFooter()
        {
            footerGrid.Children.Clear();
            var refreshBtn = BuildToolbarButton("刷新", "\uE72C", new Thickness(0, 0, 4, 0), delegate
            {
                try { context.RefreshAll(); }
                catch (COMException) { }
                RefreshActiveTab(true);
            }, false);
            var inSettings = selectedTab == 3;
            var settingsBtn = BuildToolbarButton(
                inSettings ? "返回" : "设置",
                inSettings ? "\uE72B" : "\uE713",
                new Thickness(4, 0, 0, 0),
                delegate
                {
                    recordingHotkey = false;
                    hotkeyErrorMessage = null;
                    if (colorWindow.IsVisible) colorWindow.Hide();
                    if (selectedTab == 3)
                    {
                        selectedTab = lastAudioTab;
                    }
                    else
                    {
                        lastAudioTab = selectedTab;
                        selectedTab = 3;
                    }
                    RebuildSwitcher();
                    RebuildFooter();
                    RefreshActiveTab(true);
                },
                inSettings);
            footerGrid.Children.Add(refreshBtn);
            footerGrid.Children.Add(settingsBtn);
        }

        private Border BuildToolbarButton(string title, string glyph, Thickness margin, Action onClick, bool highlighted)
        {
            var icon = new TextBlock
            {
                Text = glyph,
                FontFamily = new MediaFontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 11.5,
                Foreground = Brush(highlighted ? AccentColor : PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 5, 0)
            };
            var label = new TextBlock
            {
                Text = title,
                FontFamily = UiFont,
                FontSize = 11,
                FontWeight = highlighted ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = Brush(highlighted ? AccentColor : PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center
            };
            var content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(icon);
            content.Children.Add(label);

            var normalBg = highlighted
                ? Brush(dark ? MediaColor.FromArgb(0x2E, 0x4F, 0xB3, 0xBF) : MediaColor.FromArgb(0x24, 0x38, 0x95, 0xA3))
                : Brush(dark ? MediaColor.FromArgb(0x18, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x46, 0xFF, 0xFF, 0xFF));
            var hoverBg = Brush(dark ? MediaColor.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x7A, 0xFF, 0xFF, 0xFF));
            var borderBrush = highlighted
                ? Brush(dark ? MediaColor.FromArgb(0x55, 0x4F, 0xB3, 0xBF) : MediaColor.FromArgb(0x55, 0x38, 0x95, 0xA3))
                : Brush(dark ? MediaColor.FromArgb(0x24, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x24, 0x00, 0x00, 0x00));

            var btn = new Border
            {
                Height = 28,
                CornerRadius = new CornerRadius(6),
                Margin = margin,
                Background = normalBg,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                SnapsToDevicePixels = true,
                UseLayoutRounding = true,
                Cursor = WpfCursors.Hand,
                Child = content
            };
            btn.MouseEnter += delegate { btn.Background = hoverBg; };
            btn.MouseLeave += delegate { btn.Background = normalBg; };
            btn.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onClick();
            };
            return btn;
        }

        private void RefreshActiveTab(bool resetScroll)
        {
            masterHost.Children.Clear();
            listStack.Children.Clear();
            activeMasterBar = null;
            if (resetScroll) listScroller.ScrollToTop();

            if (selectedTab == 0)
            {
                BuildOutputTab();
            }
            else if (selectedTab == 1)
            {
                BuildInputTab();
            }
            else if (selectedTab == 2)
            {
                BuildMixerTab();
            }
            else
            {
                BuildSettingsTab();
            }
        }

        private void BuildSettingsTab()
        {
            var cfg = context.Config;
            var outText = (recordingHotkey && !recordingInputHotkey)
                ? "请按下快捷键…"
                : (context.IsHotkeyRegistered(false) ? TrayAppContext.FormatHotkey(cfg.HotkeyModifiers, cfg.HotkeyKey) : "未注册");
            var inText = (recordingHotkey && recordingInputHotkey)
                ? "请按下快捷键…"
                : (context.IsHotkeyRegistered(true) ? TrayAppContext.FormatHotkey(cfg.InputHotkeyModifiers, cfg.InputHotkeyKey) : "未注册");

            listStack.Children.Add(BuildHotkeySettingRow("输出快捷键", outText, recordingHotkey && !recordingInputHotkey, delegate
            {
                hotkeyErrorMessage = null;
                recordingHotkey = true;
                recordingInputHotkey = false;
                RefreshActiveTab(false);
                Focus();
            }));

            listStack.Children.Add(BuildHotkeySettingRow("输入快捷键", inText, recordingHotkey && recordingInputHotkey, delegate
            {
                hotkeyErrorMessage = null;
                recordingHotkey = true;
                recordingInputHotkey = true;
                RefreshActiveTab(false);
                Focus();
            }));

            if (!string.IsNullOrEmpty(hotkeyErrorMessage))
            {
                listStack.Children.Add(new TextBlock
                {
                    Text = hotkeyErrorMessage,
                    FontFamily = UiFont,
                    FontSize = 10.5,
                    Foreground = Brush(dark ? MediaColor.FromRgb(0xFF, 0x8A, 0x94) : MediaColor.FromRgb(0xC4, 0x2B, 0x1C)),
                    Margin = new Thickness(4, 2, 4, 4)
                });
            }

            listStack.Children.Add(BuildThemeSettingRow());
            listStack.Children.Add(BuildAutoStartSettingRow());
        }

        private FrameworkElement BuildHotkeySettingRow(string labelText, string valueText, bool activeRecording, Action onEdit)
        {
            var grid = new Grid { Height = 34, Margin = new Thickness(4, 1, 4, 1) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var label = new TextBlock
            {
                Text = labelText,
                FontFamily = UiFont,
                FontSize = 11.2,
                Foreground = Brush(PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(label, 0);
            grid.Children.Add(label);

            var pillBg = activeRecording
                ? Brush(dark ? MediaColor.FromArgb(0x36, 0x4F, 0xB3, 0xBF) : MediaColor.FromArgb(0x28, 0x38, 0x95, 0xA3))
                : Brush(dark ? MediaColor.FromArgb(0x18, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xA0, 0xFF, 0xFF, 0xFF));
            var pillHover = Brush(dark ? MediaColor.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xDC, 0xFF, 0xFF, 0xFF));
            var pillBorder = activeRecording
                ? Brush(AccentColor)
                : Brush(dark ? MediaColor.FromArgb(0x22, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x1A, 0x00, 0x00, 0x00));

            var keyPill = new Border
            {
                Height = 24,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(9, 0, 9, 0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = pillBg,
                BorderBrush = pillBorder,
                BorderThickness = new Thickness(1),
                Cursor = WpfCursors.Hand,
                ToolTip = "点击修改快捷键（按 Esc 取消）",
                Child = new TextBlock
                {
                    Text = valueText,
                    FontFamily = UiFont,
                    FontSize = 10.8,
                    Foreground = Brush(activeRecording ? AccentColor : SecondaryColor),
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            if (!activeRecording)
            {
                keyPill.MouseEnter += delegate { keyPill.Background = pillHover; };
                keyPill.MouseLeave += delegate { keyPill.Background = pillBg; };
            }
            keyPill.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onEdit();
            };
            Grid.SetColumn(keyPill, 1);
            grid.Children.Add(keyPill);
            return grid;
        }

        private FrameworkElement BuildThemeSettingRow()
        {
            var grid = new Grid { Height = 36, Margin = new Thickness(4, 3, 4, 1) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var label = new TextBlock
            {
                Text = "界面主题",
                FontFamily = UiFont,
                FontSize = 11.2,
                Foreground = Brush(PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(label, 0);
            grid.Children.Add(label);

            var segGrid = new UniformGrid { Columns = 3, Rows = 1 };
            var modes = new[]
            {
                Tuple.Create(ThemeMode.Dark, "深色"),
                Tuple.Create(ThemeMode.Light, "浅色"),
                Tuple.Create(ThemeMode.System, "跟随")
            };
            var currentMode = context.SelectedTheme;
            foreach (var m in modes)
            {
                var mode = m.Item1;
                var active = mode == currentMode;
                var bg = active
                    ? Brush(dark ? MediaColor.FromArgb(0x2E, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x52, 0xFF, 0xFF, 0xFF))
                    : MediaBrushes.Transparent;
                var hover = Brush(dark ? MediaColor.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x10, 0x00, 0x00, 0x00));
                var pill = new Border
                {
                    Height = 22,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 0, 8, 0),
                    Background = bg,
                    Cursor = WpfCursors.Hand,
                    Child = new TextBlock
                    {
                        Text = m.Item2,
                        FontFamily = UiFont,
                        FontSize = 10.5,
                        FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                        Foreground = Brush(active ? PrimaryColor : SecondaryColor),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                if (!active)
                {
                    pill.MouseEnter += delegate { pill.Background = hover; };
                    pill.MouseLeave += delegate { pill.Background = MediaBrushes.Transparent; };
                }
                pill.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    context.SetTheme(mode);
                };
                segGrid.Children.Add(pill);
            }

            var segHost = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brush(dark ? MediaColor.FromArgb(0x32, 0x00, 0x00, 0x00) : MediaColor.FromArgb(0x10, 0x00, 0x00, 0x00)),
                BorderBrush = Brush(dark ? MediaColor.FromArgb(0x1E, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x16, 0x00, 0x00, 0x00)),
                BorderThickness = new Thickness(1),
                Child = segGrid
            };
            Grid.SetColumn(segHost, 1);
            grid.Children.Add(segHost);
            return grid;
        }

        private FrameworkElement BuildAutoStartSettingRow()
        {
            var enabled = context.IsAutoStartEnabled();
            var grid = new Grid { Height = 34, Margin = new Thickness(4, 2, 4, 2), Background = MediaBrushes.Transparent, Cursor = WpfCursors.Hand };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var label = new TextBlock
            {
                Text = "开机自动启动",
                FontFamily = UiFont,
                FontSize = 11.2,
                Foreground = Brush(PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(label, 0);
            grid.Children.Add(label);

            var knob = new Ellipse
            {
                Width = 14,
                Height = 14,
                Fill = MediaBrushes.White,
                HorizontalAlignment = enabled ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 2, 0)
            };
            var toggle = new Border
            {
                Width = 34,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = enabled
                    ? Brush(AccentColor)
                    : Brush(dark ? MediaColor.FromArgb(0x30, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x28, 0x00, 0x00, 0x00)),
                Child = knob
            };
            Grid.SetColumn(toggle, 1);
            grid.Children.Add(toggle);

            grid.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                context.SetAutoStart(!enabled);
                RefreshActiveTab(false);
            };
            return grid;
        }

        private void HandleHotkeyRecord(KeyEventArgs e)
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
            {
                return;
            }

            if (key == Key.Escape)
            {
                recordingHotkey = false;
                hotkeyErrorMessage = null;
                RefreshActiveTab(false);
                return;
            }

            uint modifiers = 0;
            var mods = Keyboard.Modifiers;
            if ((mods & ModifierKeys.Control) != 0) modifiers |= HotkeyWindow.ModControl;
            if ((mods & ModifierKeys.Alt) != 0) modifiers |= HotkeyWindow.ModAlt;
            if ((mods & ModifierKeys.Shift) != 0) modifiers |= HotkeyWindow.ModShift;

            var vkey = (uint)KeyInterop.VirtualKeyFromKey(key);
            var ok = context.UpdateHotkey(modifiers, vkey, recordingInputHotkey);
            recordingHotkey = false;
            hotkeyErrorMessage = ok ? null : "快捷键注册失败，可能已被其他程序占用";
            RefreshActiveTab(false);
        }

        private void BuildOutputTab()
        {
            OutputDeviceState defOut = null;
            try { defOut = AudioControls.GetDefaultOutput(); }
            catch (COMException) { }

            defaultOutputId = defOut != null && defOut.CanAdjust ? defOut.Id : null;
            var title = defOut != null && !string.IsNullOrEmpty(defOut.Name) ? defOut.Name : "输出音量";
            var vol = defOut != null ? defOut.Volume : 0;
            var muted = defOut != null && defOut.Muted;
            var canAdjust = defOut != null && defOut.CanAdjust;

            activeMasterBar = CreateVolumeRow(
                title, null, vol, vol, muted, canAdjust, false, false,
                delegate(int newVal)
                {
                    var id = defaultOutputId;
                    if (id == null) return;
                    try { AudioControls.SetOutputVolume(id, newVal); }
                    catch (COMException) { }
                    context.SyncTrayIcon();
                },
                delegate(bool nextMute)
                {
                    var id = defaultOutputId;
                    if (id == null) return;
                    try { AudioControls.SetOutputMute(id, nextMute); }
                    catch (COMException) { }
                    context.SyncTrayIcon();
                    RefreshActiveTab(false);
                });
            masterHost.Children.Add(activeMasterBar);

            var devices = context.Devices;
            if (devices == null || devices.Count == 0)
            {
                listStack.Children.Add(CreateEmptyText("未找到可用的输出设备"));
                return;
            }

            foreach (var device in devices)
            {
                var dev = device;
                var isCurrent = string.Equals(dev.Id, context.CurrentDeviceId, StringComparison.Ordinal);
                var inCycle = context.Config.CycleDeviceIds.Contains(dev.Id);
                var dotColor = ToMediaColor(GetDeviceColor(dev.Id));
                listStack.Children.Add(CreateDeviceRow(
                    dev.Name,
                    isCurrent,
                    inCycle,
                    dotColor,
                    delegate { context.SelectDevice(dev.Id); },
                    delegate(bool chk) { context.ToggleCycleDevice(dev.Id, chk); },
                    delegate(FrameworkElement anchor) { ShowColorPopup(anchor, dev.Id); }));
            }
        }

        private void BuildInputTab()
        {
            IReadOnlyList<InputDeviceState> inputs = null;
            try { inputs = AudioControls.GetInputs(); }
            catch (COMException) { }

            var defIn = inputs == null ? null : inputs.FirstOrDefault(item => item.IsDefault);
            defaultInputId = defIn != null ? defIn.Id : null;
            var title = defIn != null && !string.IsNullOrEmpty(defIn.Name) ? defIn.Name : "输入音量";
            var vol = defIn != null ? defIn.Volume : 0;
            var muted = defIn != null && defIn.Muted;
            var canAdjust = defIn != null && defIn.CanAdjust;

            activeMasterBar = CreateVolumeRow(
                title, null, vol, vol, muted, canAdjust, false, true,
                delegate(int newVal)
                {
                    var id = defaultInputId;
                    if (id == null) return;
                    try { AudioControls.SetInputVolume(id, newVal); }
                    catch (COMException) { }
                },
                delegate(bool nextMute)
                {
                    var id = defaultInputId;
                    if (id == null) return;
                    try { AudioControls.SetInputMute(id, nextMute); }
                    catch (COMException) { }
                    RefreshActiveTab(false);
                });
            masterHost.Children.Add(activeMasterBar);

            if (inputs == null || inputs.Count == 0)
            {
                listStack.Children.Add(CreateEmptyText("未找到可用的输入设备"));
                return;
            }

            foreach (var item in inputs.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(x => x.Id, StringComparer.Ordinal))
            {
                var dev = item;
                var inCycle = context.IsInputCycleDevice(dev.Id);
                var dotColor = ToMediaColor(GetDeviceColor(dev.Id, dev.Name));
                listStack.Children.Add(CreateDeviceRow(
                    dev.Name,
                    dev.IsDefault,
                    inCycle,
                    dotColor,
                    delegate
                    {
                        try { context.SelectInputDevice(dev.Id); }
                        catch (COMException) { }
                        RefreshActiveTab(false);
                    },
                    delegate(bool chk)
                    {
                        try { context.ToggleInputCycleDevice(dev.Id, chk); }
                        catch (COMException) { }
                    },
                    delegate(FrameworkElement anchor) { ShowColorPopup(anchor, dev.Id, dev.Name); }));
            }
        }

        private void BuildMixerTab()
        {
            var apps = new List<ApplicationVolumeState>();
            try
            {
                var found = AudioControls.GetApplications();
                if (found != null) apps.AddRange(found);
            }
            catch (COMException) { }

            if (apps.Count == 0)
            {
                listStack.Children.Add(CreateEmptyText("暂无应用音频会话"));
                return;
            }

            var visibleApps = apps
                .Where(a => !context.IsMixerAppHidden(a.Id))
                .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(a => a.Id, StringComparer.Ordinal)
                .ToList();
            var hiddenApps = apps
                .Where(a => context.IsMixerAppHidden(a.Id))
                .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(a => a.Id, StringComparer.Ordinal)
                .ToList();

            if (visibleApps.Count == 0 && hiddenApps.Count == 0)
            {
                listStack.Children.Add(CreateEmptyText("暂无应用音频会话"));
                return;
            }

            if (visibleApps.Count == 0)
            {
                listStack.Children.Add(CreateEmptyText("当前应用均已隐藏，点击下方展开恢复"));
            }

            for (var i = 0; i < visibleApps.Count; i++)
            {
                var app = visibleApps[i];
                var icon = GetAppIcon(app.ExecutablePath);
                var row = CreateVolumeRow(
                    app.Name, icon, app.MinVolume, app.MaxVolume, app.Muted, true, app.MixedMute, false,
                    delegate(int newVal)
                    {
                        try { AudioControls.SetApplicationVolume(app.Id, newVal); }
                        catch (COMException) { }
                    },
                    delegate(bool nextMute)
                    {
                        try { AudioControls.SetApplicationMute(app.Id, nextMute); }
                        catch (COMException) { }
                        RefreshActiveTab(false);
                    },
                    i < visibleApps.Count - 1,
                    delegate
                    {
                        context.SetMixerAppHidden(app.Id, true);
                        RefreshActiveTab(false);
                    },
                    false);
                listStack.Children.Add(row);
            }

            if (hiddenApps.Count > 0)
            {
                listStack.Children.Add(BuildHiddenMixerHeader(hiddenApps.Count));
                if (hiddenMixerExpanded)
                {
                    for (var i = 0; i < hiddenApps.Count; i++)
                    {
                        var app = hiddenApps[i];
                        var icon = GetAppIcon(app.ExecutablePath);
                        var row = CreateVolumeRow(
                            app.Name, icon, app.MinVolume, app.MaxVolume, app.Muted, true, app.MixedMute, false,
                            delegate(int newVal)
                            {
                                try { AudioControls.SetApplicationVolume(app.Id, newVal); }
                                catch (COMException) { }
                            },
                            delegate(bool nextMute)
                            {
                                try { AudioControls.SetApplicationMute(app.Id, nextMute); }
                                catch (COMException) { }
                                RefreshActiveTab(false);
                            },
                            i < hiddenApps.Count - 1,
                            delegate
                            {
                                context.SetMixerAppHidden(app.Id, false);
                                RefreshActiveTab(false);
                            },
                            true);
                        row.Opacity = 0.78;
                        listStack.Children.Add(row);
                    }
                }
            }
        }

        private FrameworkElement BuildHiddenMixerHeader(int hiddenCount)
        {
            var hoverBg = Brush(dark ? MediaColor.FromArgb(0x18, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x10, 0x00, 0x00, 0x00));
            var grid = new Grid { Height = 26 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var chevron = new TextBlock
            {
                Text = hiddenMixerExpanded ? "\uE70D" : "\uE76C",
                FontFamily = new MediaFontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 8.5,
                Foreground = Brush(SecondaryColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(chevron, 0);
            grid.Children.Add(chevron);

            var label = new TextBlock
            {
                Text = string.Format("已隐藏应用 ({0})", hiddenCount),
                FontFamily = UiFont,
                FontSize = 10.5,
                Foreground = Brush(SecondaryColor),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2, 0, 8, 0)
            };
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            var line = new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brush(dark ? MediaColor.FromArgb(0x1C, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x16, 0x00, 0x00, 0x00)),
                SnapsToDevicePixels = true
            };
            Grid.SetColumn(line, 2);
            grid.Children.Add(line);

            var host = new Border
            {
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 6, 0, 2),
                Padding = new Thickness(4, 0, 4, 0),
                Background = MediaBrushes.Transparent,
                Cursor = WpfCursors.Hand,
                Child = grid
            };
            host.MouseEnter += delegate { host.Background = hoverBg; };
            host.MouseLeave += delegate { host.Background = MediaBrushes.Transparent; };
            host.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                hiddenMixerExpanded = !hiddenMixerExpanded;
                RefreshActiveTab(false);
            };
            return host;
        }

        private FlyoutVolumeBar CreateVolumeRow(
            string title,
            BitmapSource appIcon,
            int minLevel,
            int maxLevel,
            bool isMuted,
            bool canAdjust,
            bool mixedMute,
            bool isMicrophone,
            Action<int> onCommit,
            Action<bool> onToggleMute,
            bool showBottomDivider = true,
            Action onHide = null,
            bool isHiddenItem = false)
        {
            var bar = new FlyoutVolumeBar(
                title, appIcon, minLevel, maxLevel, isMuted, canAdjust, isMicrophone, dark, showBottomDivider,
                delegate(bool dragging) { isDraggingSlider = dragging; },
                onCommit,
                onToggleMute,
                onHide,
                isHiddenItem);
            return bar;
        }

        private FrameworkElement CreateDeviceRow(
            string name,
            bool isCurrent,
            bool isChecked,
            MediaColor? dotColor,
            Action onSelect,
            Action<bool> onToggleCycle,
            Action<FrameworkElement> onDotClick)
        {
            var normalBg = isCurrent
                ? Brush(dark ? MediaColor.FromArgb(0x2E, 0x4F, 0xB3, 0xBF) : MediaColor.FromArgb(0x24, 0x38, 0x95, 0xA3))
                : MediaBrushes.Transparent;
            var hoverBg = Brush(dark ? MediaColor.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x10, 0x00, 0x00, 0x00));

            var grid = new Grid { Height = 30 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Checkbox tile for hotkey cycle
            var checkedState = isChecked;
            var checkMark = new TextBlock
            {
                Text = "\uE73E",
                FontFamily = new MediaFontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = MediaBrushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = checkedState ? Visibility.Visible : Visibility.Collapsed
            };
            var checkBox = new Border
            {
                Width = 14,
                Height = 14,
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1.1),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = WpfCursors.Hand,
                Child = checkMark
            };
            Action updateCheckVisual = delegate
            {
                checkBox.Background = checkedState
                    ? Brush(AccentColor)
                    : Brush(dark ? MediaColor.FromArgb(0x14, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xAA, 0xFF, 0xFF, 0xFF));
                checkBox.BorderBrush = checkedState
                    ? Brush(AccentColor)
                    : Brush(dark ? MediaColor.FromArgb(0x45, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x36, 0x00, 0x00, 0x00));
                checkMark.Visibility = checkedState ? Visibility.Visible : Visibility.Collapsed;
            };
            updateCheckVisual();
            checkBox.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                checkedState = !checkedState;
                updateCheckVisual();
                onToggleCycle(checkedState);
            };
            Grid.SetColumn(checkBox, 0);
            grid.Children.Add(checkBox);

            var title = new TextBlock
            {
                Text = name,
                FontFamily = UiFont,
                FontSize = 11.2,
                FontWeight = isCurrent ? FontWeights.Medium : FontWeights.Normal,
                Foreground = Brush(PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 6, 0),
                ToolTip = name
            };
            Grid.SetColumn(title, 1);
            grid.Children.Add(title);

            if (dotColor.HasValue && onDotClick != null)
            {
                var dot = new Ellipse
                {
                    Width = 9,
                    Height = 9,
                    Fill = Brush(dotColor.Value),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var dotBtn = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Background = MediaBrushes.Transparent,
                    Cursor = WpfCursors.Hand,
                    ToolTip = "设置设备颜色",
                    Child = dot
                };
                dotBtn.MouseEnter += delegate { dotBtn.Background = hoverBg; };
                dotBtn.MouseLeave += delegate { dotBtn.Background = MediaBrushes.Transparent; };
                dotBtn.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    onDotClick(dotBtn);
                };
                Grid.SetColumn(dotBtn, 2);
                grid.Children.Add(dotBtn);
            }

            var rowBorder = new Border
            {
                CornerRadius = new CornerRadius(7),
                Margin = new Thickness(0, 1, 0, 1),
                Padding = new Thickness(4, 0, 4, 0),
                Background = normalBg,
                Cursor = WpfCursors.Hand,
                Child = grid
            };
            rowBorder.MouseEnter += delegate { if (!isCurrent) rowBorder.Background = hoverBg; };
            rowBorder.MouseLeave += delegate { rowBorder.Background = normalBg; };
            rowBorder.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onSelect();
            };
            return rowBorder;
        }

        private void ShowColorPopup(FrameworkElement anchor, string deviceId, string deviceName = null)
        {
            var currentMark = GetDeviceMark(deviceId, deviceName);
            var screenPt = anchor.PointToScreen(new MediaPoint(anchor.ActualWidth / 2.0, anchor.ActualHeight));
            var physAnchor = new System.Drawing.Point((int)Math.Round(screenPt.X), (int)Math.Round(screenPt.Y));

            var stack = new StackPanel { Margin = new Thickness(8, 8, 8, 8) };
            var hoverBg = Brush(dark ? MediaColor.FromArgb(0x24, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x14, 0x00, 0x00, 0x00));
            var ringBrush = Brush(dark ? MediaColor.FromArgb(0xE0, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xCC, 0x20, 0x20, 0x24));

            // 5x2 circular swatch grid
            var grid = new UniformGrid { Columns = 5, Margin = new Thickness(2, 2, 2, 4) };
            foreach (var kv in context.KnownColors)
            {
                var colorKey = kv.Key;
                var swatch = ToMediaColor(kv.Value);
                var selected = string.Equals(currentMark, colorKey, StringComparison.OrdinalIgnoreCase);

                var dot = new Ellipse
                {
                    Width = 14,
                    Height = 14,
                    Fill = Brush(swatch),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var ring = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    BorderThickness = new Thickness(selected ? 1.6 : 0),
                    BorderBrush = selected ? ringBrush : MediaBrushes.Transparent,
                    Background = MediaBrushes.Transparent,
                    Margin = new Thickness(2),
                    Cursor = WpfCursors.Hand,
                    ToolTip = GetColorDisplayName(colorKey),
                    Child = dot
                };
                ring.MouseEnter += delegate { ring.Background = hoverBg; };
                ring.MouseLeave += delegate { ring.Background = MediaBrushes.Transparent; };
                ring.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    colorWindow.Hide();
                    context.ApplyDeviceMark(deviceId, colorKey, deviceName);
                    RefreshActiveTab(false);
                    Activate();
                };
                grid.Children.Add(ring);
            }
            stack.Children.Add(grid);

            stack.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(4, 2, 4, 4),
                Background = Brush(dark ? MediaColor.FromArgb(0x20, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x18, 0x00, 0x00, 0x00))
            });

            // Clear color action
            stack.Children.Add(BuildColorActionItem(
                "\uE711",
                "无颜色标记",
                string.IsNullOrWhiteSpace(currentMark),
                hoverBg,
                delegate
                {
                    colorWindow.Hide();
                    context.ApplyDeviceMark(deviceId, null, deviceName);
                    RefreshActiveTab(false);
                    Activate();
                }));

            // Custom color picker action (opens modern inline HSV board inside same acrylic window)
            var isCustom = !string.IsNullOrWhiteSpace(currentMark) && currentMark.StartsWith("#", StringComparison.Ordinal);
            stack.Children.Add(BuildColorActionItem(
                "\uE790",
                isCustom ? "自定义 (" + currentMark + ")" : "自定义颜色…",
                isCustom,
                hoverBg,
                delegate
                {
                    ShowInlineHsvPicker(deviceId, deviceName, physAnchor);
                }));

            colorWindow.ShowAcrylic(stack, physAnchor, dark, AcrylicOpacityPercent, delegate
            {
                if (!IsActive && IsVisible) HideFlyout();
            });
        }

        private void ShowInlineHsvPicker(string deviceId, string deviceName, System.Drawing.Point physAnchor)
        {
            var initial = ToMediaColor(GetDeviceColor(deviceId, deviceName));
            var host = new StackPanel { Margin = new Thickness(6) };
            var picker = new ModernHsvColorPicker(initial, dark, delegate(MediaColor picked)
            {
                colorWindow.Hide();
                var hex = string.Format("#{0:X2}{1:X2}{2:X2}", picked.R, picked.G, picked.B);
                context.ApplyDeviceMark(deviceId, hex, deviceName);
                RefreshActiveTab(false);
                Activate();
            }, delegate
            {
                colorWindow.Hide();
                Activate();
            });
            host.Children.Add(picker);
            colorWindow.ShowAcrylic(host, physAnchor, dark, AcrylicOpacityPercent, delegate
            {
                if (!IsActive && IsVisible) HideFlyout();
            });
        }

        private Border BuildColorActionItem(string glyph, string label, bool selected, MediaBrush hoverBg, Action onClick)
        {
            var row = new Grid { Height = 26, Margin = new Thickness(2, 0, 2, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var icon = new TextBlock
            {
                Text = glyph,
                FontFamily = new MediaFontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
                FontSize = 11,
                Foreground = Brush(SecondaryColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(icon, 0);
            row.Children.Add(icon);

            var txt = new TextBlock
            {
                Text = label,
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = Brush(PrimaryColor),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(txt, 1);
            row.Children.Add(txt);

            var border = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = selected ? hoverBg : MediaBrushes.Transparent,
                Cursor = WpfCursors.Hand,
                Child = row
            };
            border.MouseEnter += delegate { border.Background = hoverBg; };
            border.MouseLeave += delegate { border.Background = selected ? hoverBg : MediaBrushes.Transparent; };
            border.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onClick();
            };
            return border;
        }

        private TextBlock CreateEmptyText(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = UiFont,
                FontSize = 11.5,
                Foreground = Brush(SecondaryColor),
                Margin = new Thickness(6, 12, 6, 12)
            };
        }

        private string GetDeviceMark(string deviceId, string fallbackName = null)
        {
            var mark = context.Config.Marks.FirstOrDefault(m => string.Equals(m.DeviceId, deviceId, StringComparison.OrdinalIgnoreCase));
            if (mark == null)
            {
                var name = fallbackName;
                if (string.IsNullOrWhiteSpace(name))
                {
                    var device = context.Devices.FirstOrDefault(d => string.Equals(d.Id, deviceId, StringComparison.OrdinalIgnoreCase));
                    if (device != null) name = device.Name;
                }
                if (!string.IsNullOrWhiteSpace(name))
                {
                    mark = context.Config.Marks.FirstOrDefault(m => string.Equals(m.DeviceName, name, StringComparison.Ordinal));
                }
            }
            return mark == null ? null : mark.ColorName;
        }

        private System.Drawing.Color GetDeviceColor(string deviceId, string fallbackName = null)
        {
            var mark = GetDeviceMark(deviceId, fallbackName);
            System.Drawing.Color color;
            return context.TryResolveColor(mark, out color) ? color : System.Drawing.Color.FromArgb(132, 132, 138);
        }

        private static string GetColorDisplayName(string colorName)
        {
            switch (colorName)
            {
                case "Blue": return "蓝色";
                case "Cyan": return "青色";
                case "Teal": return "蓝绿";
                case "Green": return "绿色";
                case "Yellow": return "黄色";
                case "Orange": return "橙色";
                case "Red": return "红色";
                case "Pink": return "粉色";
                case "Purple": return "紫色";
                case "Slate": return "银灰";
                default: return colorName;
            }
        }

        private static BitmapSource GetAppIcon(string executablePath)
        {
            if (string.IsNullOrEmpty(executablePath)) return null;
            BitmapSource cached;
            if (AppIconCache.TryGetValue(executablePath, out cached)) return cached;

            BitmapSource result = null;
            try
            {
                if (File.Exists(executablePath))
                {
                    using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(executablePath))
                    {
                        if (icon != null)
                        {
                            result = Imaging.CreateBitmapSourceFromHIcon(
                                icon.Handle,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromWidthAndHeight(36, 36));
                            result.Freeze();
                        }
                    }
                }
            }
            catch { }
            AppIconCache[executablePath] = result;
            return result;
        }

        private MediaColor PrimaryColor
        {
            get { return dark ? MediaColor.FromArgb(0xF0, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xE6, 0x00, 0x00, 0x00); }
        }

        private MediaColor SecondaryColor
        {
            get { return dark ? MediaColor.FromArgb(0xA6, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x9C, 0x00, 0x00, 0x00); }
        }

        private MediaColor AccentColor
        {
            get { return dark ? MediaColor.FromRgb(0x4F, 0xB3, 0xBF) : MediaColor.FromRgb(0x2E, 0x8E, 0x9C); }
        }

        private static MediaColor ToMediaColor(System.Drawing.Color c)
        {
            return MediaColor.FromArgb(c.A, c.R, c.G, c.B);
        }

        private static SolidColorBrush Brush(MediaColor color)
        {
            var b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        }

        private Style CreateSlimScrollBarStyle()
        {
            const string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>" +
                "<Setter Property='Width' Value='6'/>" +
                "<Setter Property='MinWidth' Value='6'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'>" +
                "<Setter.Value>" +
                "<ControlTemplate TargetType='ScrollBar'>" +
                "<Track Name='PART_Track' IsDirectionReversed='True'>" +
                "<Track.Thumb>" +
                "<Thumb>" +
                "<Thumb.Template>" +
                "<ControlTemplate TargetType='Thumb'>" +
                "<Border CornerRadius='3' Background='#66888890' Margin='1,2,1,2'/>" +
                "</ControlTemplate>" +
                "</Thumb.Template>" +
                "</Thumb>" +
                "</Track.Thumb>" +
                "</Track>" +
                "</ControlTemplate>" +
                "</Setter.Value>" +
                "</Setter>" +
                "</Style>";
            return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
        }
    }

    internal sealed class FlyoutVolumeBar : StackPanel
    {
        private static readonly MediaFontFamily UiFont = new MediaFontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");
        private static readonly MediaFontFamily SymbolFont = new MediaFontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        private readonly TextBlock valueLabel;
        private readonly Border trackHost;
        private readonly Border fillBar;
        private readonly Ellipse thumbDot;
        private readonly Action<bool> onDraggingChanged;
        private readonly Action<int> onCommit;
        private readonly bool canAdjust;
        private int currentValue;
        private bool dragging;

        public FlyoutVolumeBar(
            string title,
            BitmapSource appIcon,
            int minLevel,
            int maxLevel,
            bool isMuted,
            bool canAdjust,
            bool isMicrophone,
            bool dark,
            bool showDivider,
            Action<bool> onDraggingChanged,
            Action<int> onCommit,
            Action<bool> onToggleMute,
            Action onHide = null,
            bool isHiddenItem = false)
        {
            this.canAdjust = canAdjust;
            this.currentValue = minLevel;
            this.onDraggingChanged = onDraggingChanged;
            this.onCommit = onCommit;

            Margin = new Thickness(0, 2, 0, 2);
            Background = MediaBrushes.Transparent;

            var primary = Brush(dark ? MediaColor.FromArgb(0xF0, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xE6, 0x00, 0x00, 0x00));
            var secondary = Brush(dark ? MediaColor.FromArgb(0xA8, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x98, 0x00, 0x00, 0x00));
            var accent = Brush(dark ? MediaColor.FromRgb(0x4F, 0xB3, 0xBF) : MediaColor.FromRgb(0x2E, 0x8E, 0x9C));
            var mutedColor = Brush(dark ? MediaColor.FromRgb(0xFF, 0x8A, 0x94) : MediaColor.FromRgb(0xC4, 0x2B, 0x1C));
            var trackBg = Brush(dark ? MediaColor.FromArgb(0x2E, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x20, 0x00, 0x00, 0x00));
            var hoverBg = Brush(dark ? MediaColor.FromArgb(0x1C, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x12, 0x00, 0x00, 0x00));

            // Header row: [optional app icon] + title + [optional hover hide btn] + bold percentage
            var header = new Grid { Margin = new Thickness(4, 2, 4, 2), Background = MediaBrushes.Transparent };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titlePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (appIcon != null)
            {
                var img = new System.Windows.Controls.Image
                {
                    Source = appIcon,
                    Width = 16,
                    Height = 16,
                    Margin = new Thickness(0, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                titlePanel.Children.Add(img);
            }
            var nameText = new TextBlock
            {
                Text = title,
                FontFamily = UiFont,
                FontSize = 11.2,
                Foreground = primary,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = appIcon != null ? 185 : 210,
                ToolTip = title
            };
            titlePanel.Children.Add(nameText);
            Grid.SetColumn(titlePanel, 0);
            header.Children.Add(titlePanel);

            if (onHide != null)
            {
                var hideGlyph = new TextBlock
                {
                    Text = isHiddenItem ? "\uE7B3" : "\uED1A",
                    FontFamily = SymbolFont,
                    FontSize = 11,
                    Foreground = isHiddenItem ? accent : secondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var hideBtn = new Border
                {
                    Width = 22,
                    Height = 20,
                    CornerRadius = new CornerRadius(4),
                    Background = MediaBrushes.Transparent,
                    Cursor = WpfCursors.Hand,
                    Margin = new Thickness(4, 0, 0, 0),
                    ToolTip = isHiddenItem ? "恢复显示到混音列表" : "隐藏此应用（移入底部折叠区）",
                    Opacity = isHiddenItem ? 1.0 : 0.35,
                    Child = hideGlyph
                };
                hideBtn.MouseEnter += delegate { hideBtn.Background = hoverBg; hideBtn.Opacity = 1.0; hideGlyph.Foreground = primary; };
                hideBtn.MouseLeave += delegate { hideBtn.Background = MediaBrushes.Transparent; hideGlyph.Foreground = isHiddenItem ? accent : secondary; };
                hideBtn.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    onHide();
                };
                Grid.SetColumn(hideBtn, 1);
                header.Children.Add(hideBtn);

                if (!isHiddenItem)
                {
                    MouseEnter += delegate { hideBtn.Opacity = 1.0; };
                    MouseLeave += delegate { hideBtn.Opacity = 0.35; };
                }
            }

            var mixed = minLevel != maxLevel;
            var pctText = canAdjust ? (mixed ? minLevel + "–" + maxLevel + "%" : minLevel + "%") : "不可调";
            valueLabel = new TextBlock
            {
                Text = pctText,
                FontFamily = UiFont,
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                Foreground = primary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };
            Grid.SetColumn(valueLabel, 2);
            header.Children.Add(valueLabel);
            Children.Add(header);

            // Control row: mute icon button + slim capsule slider
            var row = new Grid { Height = 24, Margin = new Thickness(2, 1, 4, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var muteGlyph = isMicrophone
                ? (isMuted ? "\uF781" : "\uE720")
                : (isMuted ? "\uE74F" : "\uE767");
            var muteIcon = new TextBlock
            {
                Text = muteGlyph,
                FontFamily = SymbolFont,
                FontSize = 13,
                Foreground = isMuted ? mutedColor : secondary,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var muteBtn = new Border
            {
                Width = 24,
                Height = 24,
                CornerRadius = new CornerRadius(5),
                Background = MediaBrushes.Transparent,
                Cursor = canAdjust ? WpfCursors.Hand : WpfCursors.Arrow,
                ToolTip = isMuted ? "取消静音" : "静音",
                Child = muteIcon
            };
            if (canAdjust)
            {
                muteBtn.MouseEnter += delegate { muteBtn.Background = hoverBg; };
                muteBtn.MouseLeave += delegate { muteBtn.Background = MediaBrushes.Transparent; };
                muteBtn.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    onToggleMute(!isMuted);
                };
            }
            Grid.SetColumn(muteBtn, 0);
            row.Children.Add(muteBtn);

            var sliderGrid = new Grid
            {
                Background = MediaBrushes.Transparent,
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = canAdjust ? WpfCursors.Hand : WpfCursors.Arrow
            };
            trackHost = new Border
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = trackBg,
                VerticalAlignment = VerticalAlignment.Center,
                ClipToBounds = true
            };
            fillBar = new Border
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = accent,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            trackHost.Child = fillBar;
            sliderGrid.Children.Add(trackHost);

            thumbDot = new Ellipse
            {
                Width = 11,
                Height = 11,
                Fill = MediaBrushes.White,
                Stroke = accent,
                StrokeThickness = 1.8,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Hidden,
                IsHitTestVisible = false
            };
            sliderGrid.Children.Add(thumbDot);

            sliderGrid.SizeChanged += delegate { UpdateVisual(); };
            if (canAdjust)
            {
                sliderGrid.MouseEnter += delegate { thumbDot.Visibility = Visibility.Visible; UpdateVisual(); };
                sliderGrid.MouseLeave += delegate { if (!dragging) thumbDot.Visibility = Visibility.Hidden; };
                sliderGrid.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
                {
                    dragging = true;
                    onDraggingChanged(true);
                    sliderGrid.CaptureMouse();
                    thumbDot.Visibility = Visibility.Visible;
                    ApplyPointerX(e.GetPosition(sliderGrid).X, sliderGrid.ActualWidth);
                    e.Handled = true;
                };
                sliderGrid.MouseMove += delegate(object sender, MouseEventArgs e)
                {
                    if (dragging)
                    {
                        ApplyPointerX(e.GetPosition(sliderGrid).X, sliderGrid.ActualWidth);
                    }
                };
                sliderGrid.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    if (!dragging) return;
                    ApplyPointerX(e.GetPosition(sliderGrid).X, sliderGrid.ActualWidth);
                    dragging = false;
                    sliderGrid.ReleaseMouseCapture();
                    onDraggingChanged(false);
                    if (!sliderGrid.IsMouseOver) thumbDot.Visibility = Visibility.Hidden;
                    onCommit(currentValue);
                    e.Handled = true;
                };
                sliderGrid.LostMouseCapture += delegate
                {
                    if (dragging)
                    {
                        dragging = false;
                        onDraggingChanged(false);
                        thumbDot.Visibility = Visibility.Hidden;
                    }
                };
            }

            Grid.SetColumn(sliderGrid, 1);
            row.Children.Add(sliderGrid);
            Children.Add(row);

            if (showDivider)
            {
                Children.Add(new Border
                {
                    Height = 1,
                    Margin = new Thickness(4, 2, 4, 2),
                    Background = Brush(dark ? MediaColor.FromArgb(0x16, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x14, 0x00, 0x00, 0x00)),
                    SnapsToDevicePixels = true
                });
            }
        }

        private void ApplyPointerX(double x, double width)
        {
            if (width <= 1) return;
            var pct = (int)Math.Round(Math.Max(0, Math.Min(100, x * 100.0 / width)));
            currentValue = pct;
            valueLabel.Text = pct + "%";
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            var width = trackHost.ActualWidth;
            if (width <= 0) return;
            var ratio = Math.Max(0.0, Math.Min(1.0, currentValue / 100.0));
            var fillW = currentValue == 0 ? 0 : Math.Max(6, width * ratio);
            fillBar.Width = Math.Min(width, fillW);
            var thumbX = Math.Max(0, Math.Min(width - thumbDot.Width, width * ratio - thumbDot.Width / 2.0));
            thumbDot.Margin = new Thickness(thumbX, 0, 0, 0);
        }

        private static SolidColorBrush Brush(MediaColor color)
        {
            var b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        }
    }

    internal sealed class ModernHsvColorPicker : StackPanel
    {
        private const double BoardWidth = 196;
        private const double BoardHeight = 128;
        private const double HueHeight = 14;
        private static readonly MediaFontFamily UiFont = new MediaFontFamily("Segoe UI Variable Text, Segoe UI, Microsoft YaHei UI");

        private double hue; // 0..360
        private double sat; // 0..1
        private double val; // 0..1
        private bool draggingBoard;
        private bool draggingHue;
        private bool updatingHex;

        private readonly Border hueFillLayer;
        private readonly Ellipse boardCursor;
        private readonly Ellipse hueCursor;
        private readonly Ellipse previewDot;
        private readonly TextBox hexBox;

        public ModernHsvColorPicker(MediaColor initial, bool dark, Action<MediaColor> onApply, Action onCancel)
        {
            Width = BoardWidth + 8;
            Margin = new Thickness(4);
            RgbToHsv(initial.R, initial.G, initial.B, out hue, out sat, out val);

            var primary = Brush(dark ? MediaColor.FromArgb(0xF0, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xE6, 0x00, 0x00, 0x00));
            var borderBrush = Brush(dark ? MediaColor.FromArgb(0x28, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0x22, 0x00, 0x00, 0x00));
            var inputBg = Brush(dark ? MediaColor.FromArgb(0x1C, 0xFF, 0xFF, 0xFF) : MediaColor.FromArgb(0xE6, 0xFF, 0xFF, 0xFF));
            var accent = Brush(dark ? MediaColor.FromRgb(0x4F, 0xB3, 0xBF) : MediaColor.FromRgb(0x2E, 0x8E, 0x9C));

            // 1. 2D Saturation / Value board
            var boardCanvas = new Grid
            {
                Width = BoardWidth,
                Height = BoardHeight,
                Cursor = WpfCursors.Cross,
                ClipToBounds = true
            };
            hueFillLayer = new Border { CornerRadius = new CornerRadius(6) };
            var satGrad = new LinearGradientBrush(Colors.White, MediaColor.FromArgb(0, 255, 255, 255), new MediaPoint(0, 0.5), new MediaPoint(1, 0.5));
            var satLayer = new Border { CornerRadius = new CornerRadius(6), Background = satGrad };
            var valGrad = new LinearGradientBrush(MediaColor.FromArgb(0, 0, 0, 0), Colors.Black, new MediaPoint(0.5, 0), new MediaPoint(0.5, 1));
            var valLayer = new Border { CornerRadius = new CornerRadius(6), Background = valGrad, BorderBrush = borderBrush, BorderThickness = new Thickness(1) };

            boardCursor = new Ellipse
            {
                Width = 12,
                Height = 12,
                Stroke = MediaBrushes.White,
                StrokeThickness = 2,
                Fill = MediaBrushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };

            boardCanvas.Children.Add(hueFillLayer);
            boardCanvas.Children.Add(satLayer);
            boardCanvas.Children.Add(valLayer);
            boardCanvas.Children.Add(boardCursor);

            Action<MediaPoint> pickBoard = delegate(MediaPoint pt)
            {
                sat = Math.Max(0, Math.Min(1, pt.X / BoardWidth));
                val = Math.Max(0, Math.Min(1, 1.0 - pt.Y / BoardHeight));
                SyncVisuals(true);
            };
            boardCanvas.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                draggingBoard = true;
                boardCanvas.CaptureMouse();
                pickBoard(e.GetPosition(boardCanvas));
                e.Handled = true;
            };
            boardCanvas.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (draggingBoard) pickBoard(e.GetPosition(boardCanvas));
            };
            boardCanvas.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (draggingBoard)
                {
                    draggingBoard = false;
                    boardCanvas.ReleaseMouseCapture();
                    e.Handled = true;
                }
            };
            Children.Add(boardCanvas);

            // 2. Rainbow Hue Slider
            var hueGrid = new Grid
            {
                Width = BoardWidth,
                Height = HueHeight + 4,
                Margin = new Thickness(0, 8, 0, 8),
                Cursor = WpfCursors.Hand,
                Background = MediaBrushes.Transparent
            };
            var rainbow = new LinearGradientBrush { StartPoint = new MediaPoint(0, 0.5), EndPoint = new MediaPoint(1, 0.5) };
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(255, 0, 0), 0.00));
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(255, 255, 0), 0.17));
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(0, 255, 0), 0.33));
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(0, 255, 255), 0.50));
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(0, 0, 255), 0.67));
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(255, 0, 255), 0.83));
            rainbow.GradientStops.Add(new GradientStop(MediaColor.FromRgb(255, 0, 0), 1.00));

            hueGrid.Children.Add(new Border
            {
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Background = rainbow,
                VerticalAlignment = VerticalAlignment.Center
            });
            hueCursor = new Ellipse
            {
                Width = 14,
                Height = 14,
                Stroke = MediaBrushes.White,
                StrokeThickness = 2,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            hueGrid.Children.Add(hueCursor);

            Action<double> pickHue = delegate(double x)
            {
                hue = Math.Max(0, Math.Min(359.9, x / BoardWidth * 360.0));
                SyncVisuals(true);
            };
            hueGrid.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                draggingHue = true;
                hueGrid.CaptureMouse();
                pickHue(e.GetPosition(hueGrid).X);
                e.Handled = true;
            };
            hueGrid.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (draggingHue) pickHue(e.GetPosition(hueGrid).X);
            };
            hueGrid.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                if (draggingHue)
                {
                    draggingHue = false;
                    hueGrid.ReleaseMouseCapture();
                    e.Handled = true;
                }
            };
            Children.Add(hueGrid);

            // 3. Preview dot + Hex input + Apply button
            var footer = new Grid { Width = BoardWidth, Height = 26 };
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            previewDot = new Ellipse
            {
                Width = 18,
                Height = 18,
                Stroke = borderBrush,
                StrokeThickness = 1,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(previewDot, 0);
            footer.Children.Add(previewDot);

            hexBox = new TextBox
            {
                FontFamily = UiFont,
                FontSize = 11,
                Foreground = primary,
                CaretBrush = primary,
                Background = inputBg,
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(1),
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(6, 0, 6, 0),
                Margin = new Thickness(2, 1, 6, 1),
                MaxLength = 7
            };
            hexBox.TextChanged += delegate
            {
                if (updatingHex) return;
                var txt = (hexBox.Text ?? "").Trim();
                if (txt.Length == 7 && txt.StartsWith("#", StringComparison.Ordinal))
                {
                    try
                    {
                        var dc = System.Drawing.ColorTranslator.FromHtml(txt);
                        RgbToHsv(dc.R, dc.G, dc.B, out hue, out sat, out val);
                        SyncVisuals(false);
                    }
                    catch { }
                }
            };
            Grid.SetColumn(hexBox, 1);
            footer.Children.Add(hexBox);

            var applyBtn = new Border
            {
                Height = 24,
                Padding = new Thickness(10, 0, 10, 0),
                CornerRadius = new CornerRadius(5),
                Background = accent,
                Cursor = WpfCursors.Hand,
                Child = new TextBlock
                {
                    Text = "应用",
                    FontFamily = UiFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = MediaBrushes.White,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            applyBtn.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                onApply(HsvToRgb(hue, sat, val));
            };
            Grid.SetColumn(applyBtn, 2);
            footer.Children.Add(applyBtn);

            Children.Add(footer);
            SyncVisuals(true);
        }

        private void SyncVisuals(bool updateHexText)
        {
            var pureHue = HsvToRgb(hue, 1.0, 1.0);
            var current = HsvToRgb(hue, sat, val);
            hueFillLayer.Background = Brush(pureHue);
            hueCursor.Fill = Brush(pureHue);
            previewDot.Fill = Brush(current);

            var bx = Math.Max(0, Math.Min(BoardWidth - boardCursor.Width, sat * BoardWidth - boardCursor.Width / 2.0));
            var by = Math.Max(0, Math.Min(BoardHeight - boardCursor.Height, (1.0 - val) * BoardHeight - boardCursor.Height / 2.0));
            boardCursor.Margin = new Thickness(bx, by, 0, 0);

            var hx = Math.Max(0, Math.Min(BoardWidth - hueCursor.Width, (hue / 360.0) * BoardWidth - hueCursor.Width / 2.0));
            hueCursor.Margin = new Thickness(hx, 0, 0, 0);

            if (updateHexText)
            {
                updatingHex = true;
                try { hexBox.Text = string.Format("#{0:X2}{1:X2}{2:X2}", current.R, current.G, current.B); }
                finally { updatingHex = false; }
            }
        }

        private static MediaColor HsvToRgb(double h, double s, double v)
        {
            var c = v * s;
            var x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            var m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return MediaColor.FromRgb(
                (byte)Math.Round((r + m) * 255),
                (byte)Math.Round((g + m) * 255),
                (byte)Math.Round((b + m) * 255));
        }

        private static void RgbToHsv(byte rByte, byte gByte, byte bByte, out double h, out double s, out double v)
        {
            var r = rByte / 255.0;
            var g = gByte / 255.0;
            var b = bByte / 255.0;
            var max = Math.Max(r, Math.Max(g, b));
            var min = Math.Min(r, Math.Min(g, b));
            var delta = max - min;
            h = 0;
            if (delta > 1e-6)
            {
                if (max == r) h = 60.0 * (((g - b) / delta) % 6.0);
                else if (max == g) h = 60.0 * (((b - r) / delta) + 2.0);
                else h = 60.0 * (((r - g) / delta) + 4.0);
            }
            if (h < 0) h += 360.0;
            s = max <= 1e-6 ? 0 : delta / max;
            v = max;
        }

        private static SolidColorBrush Brush(MediaColor color)
        {
            var b = new SolidColorBrush(color);
            b.Freeze();
            return b;
        }
    }

    internal sealed class ColorFlyoutWindow : WpfWindow
    {
        private readonly Grid root = new Grid { Background = MediaBrushes.Transparent };
        private bool isClosed;
        private Action onDeactivatedCallback;

        public bool IsClosed { get { return isClosed; } }

        public ColorFlyoutWindow()
        {
            WindowStyle = WindowStyle.None;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            AllowsTransparency = false;
            Background = MediaBrushes.Transparent;
            SizeToContent = SizeToContent.WidthAndHeight;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            Left = -32000;
            Top = -32000;
            Content = root;

            Deactivated += delegate
            {
                if (IsVisible) Hide();
                if (onDeactivatedCallback != null)
                {
                    var cb = onDeactivatedCallback;
                    Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { cb(); }));
                }
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Hide();
                    e.Handled = true;
                }
            };
            Closed += delegate { isClosed = true; };
        }

        public void ShowAcrylic(UIElement content, System.Drawing.Point physAnchor, bool dark, int opacityPercent, Action onDeactivated)
        {
            if (isClosed) return;
            onDeactivatedCallback = onDeactivated;
            root.Children.Clear();
            root.Children.Add(content);

            if (!IsVisible)
            {
                Left = -32000;
                Top = -32000;
                Show();
            }

            var metrics = AcrylicChrome.GetMonitorMetrics(physAnchor);
            var wpfScale = 1.0;
            var source = PresentationSource.FromVisual(this);
            if (source != null && source.CompositionTarget != null)
            {
                wpfScale = source.CompositionTarget.TransformToDevice.M11;
            }
            if (wpfScale <= 0) wpfScale = 1.0;
            var ratio = metrics.Scale / wpfScale;
            if (Math.Abs(ratio - 1.0) > 0.01)
            {
                var st = new ScaleTransform(ratio, ratio);
                st.Freeze();
                root.LayoutTransform = st;
            }
            else
            {
                root.LayoutTransform = Transform.Identity;
            }

            root.Background = MediaBrushes.Transparent;
            var handle = new WindowInteropHelper(this).Handle;
            AcrylicChrome.HideFromAltTab(handle);
            AcrylicChrome.ApplyAcrylic(handle, dark, opacityPercent);
            UpdateLayout();

            var rect = AcrylicChrome.GetWindowPhysicalRect(handle);
            var physW = Math.Max(rect.Right - rect.Left, (int)Math.Ceiling(ActualWidth * wpfScale));
            var physH = Math.Max(rect.Bottom - rect.Top, (int)Math.Ceiling(ActualHeight * wpfScale));
            var gap = (int)Math.Round(6.0 * metrics.Scale);

            var workLeft = (int)Math.Round(metrics.WorkLeft);
            var workTop = (int)Math.Round(metrics.WorkTop);
            var workRight = (int)Math.Round(metrics.WorkRight);
            var workBottom = (int)Math.Round(metrics.WorkBottom);

            var x = Math.Max(workLeft + gap, Math.Min(physAnchor.X - physW / 2, workRight - physW - gap));
            var y = physAnchor.Y + gap;
            if (y + physH > workBottom - gap) y = physAnchor.Y - physH - (int)Math.Round(24.0 * metrics.Scale);
            y = Math.Max(workTop + gap, Math.Min(y, workBottom - physH - gap));

            AcrylicChrome.MoveWindowPhysical(handle, x, y);
            Activate();
        }
    }

    internal static class AcrylicChrome
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWCP_ROUND = 2;
        private const int WCA_ACCENT_POLICY = 19;
        private const int ACCENT_ENABLE_BLURBEHIND = 3;
        private const int ACCENT_ENABLE_ACRYLICBLURBEHIND = 4;
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_APPWINDOW = 0x00040000;

        public struct MonitorMetrics
        {
            public double WorkLeft;
            public double WorkTop;
            public double WorkRight;
            public double WorkBottom;
            public double Scale;
        }

        public static void ApplyAcrylic(IntPtr handle, bool dark, int opacityPercent)
        {
            if (handle == IntPtr.Zero) return;

            var darkMode = dark ? 1 : 0;
            DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));

            var round = DWMWCP_ROUND;
            DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));

            // Remove the default dark DWM window border around borderless flyouts (same as Quo).
            var noBorder = unchecked((int)0xFFFFFFFE);
            DwmSetWindowAttribute(handle, DWMWA_BORDER_COLOR, ref noBorder, sizeof(int));

            var source = HwndSource.FromHwnd(handle);
            if (source != null && source.CompositionTarget != null)
            {
                source.CompositionTarget.BackgroundColor = Colors.Transparent;
            }

            var margins = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea(handle, ref margins);

            var clamped = Math.Max(5, Math.Min(98, opacityPercent));
            var alpha = (uint)Math.Max(1, Math.Min(255, (int)Math.Round(clamped / 100.0 * 255.0)));
            var tint = (alpha << 24) | (dark ? 0x001E1E20u : 0x00FAF8F8u);
            var accent = new ACCENT_POLICY
            {
                AccentState = ACCENT_ENABLE_ACRYLICBLURBEHIND,
                AccentFlags = 2,
                GradientColor = tint,
                AnimationId = 0
            };
            var size = Marshal.SizeOf(typeof(ACCENT_POLICY));
            var ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(accent, ptr, false);
                var data = new WINDOWCOMPOSITIONATTRIBDATA
                {
                    Attribute = WCA_ACCENT_POLICY,
                    Data = ptr,
                    SizeOfData = size
                };
                SetWindowCompositionAttribute(handle, ref data);
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        public static void HideFromAltTab(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            var style = GetWindowLongPtr(handle, GWL_EXSTYLE).ToInt64();
            style = (style | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
            SetWindowLongPtr(handle, GWL_EXSTYLE, new IntPtr(style));
        }

        public static MonitorMetrics GetMonitorMetrics(System.Drawing.Point physicalPoint)
        {
            var pt = new POINT { X = physicalPoint.X, Y = physicalPoint.Y };
            var monitor = MonitorFromPoint(pt, 2);
            var info = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfoW(monitor, ref info);
            var scale = 1.0;
            uint dpiX, dpiY;
            if (monitor != IntPtr.Zero && GetDpiForMonitor(monitor, 0, out dpiX, out dpiY) == 0 && dpiX > 0)
            {
                scale = dpiX / 96.0;
            }
            return new MonitorMetrics
            {
                WorkLeft = info.rcWork.Left,
                WorkTop = info.rcWork.Top,
                WorkRight = info.rcWork.Right,
                WorkBottom = info.rcWork.Bottom,
                Scale = scale
            };
        }

        public static RECT GetWindowPhysicalRect(IntPtr handle)
        {
            RECT r;
            GetWindowRect(handle, out r);
            return r;
        }

        public static void MoveWindowPhysical(IntPtr handle, int x, int y)
        {
            SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010);
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MARGINS { public int Left, Right, Top, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct ACCENT_POLICY { public int AccentState, AccentFlags; public uint GradientColor; public int AnimationId; }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWCOMPOSITIONATTRIBDATA { public int Attribute; public IntPtr Data; public int SizeOfData; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public int dwFlags; }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("dwmapi.dll")]
        private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WINDOWCOMPOSITIONATTRIBDATA data);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(POINT pt, int dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
    }
}
