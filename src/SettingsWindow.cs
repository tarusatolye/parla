using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DisplayDimmer
{
    internal enum SettingsTab
    {
        Displays,
        Presets,
        Schedules,
        AppRules,
        Triggers,
        Hotkeys,
        General,
        About
    }

    internal class SettingsWindow : Window
    {
        private readonly DisplayManager _displayManager;
        private readonly Action<AppSettings, bool> _onApplySettings;
        private readonly Action<PresetItem> _onApplyPresetNow;
        private readonly Action _onRefreshDisplays;
        private readonly Action _onSwitchToAllDisplays;
        private readonly Action<bool> _onRecordingStateChanged;

        private AppSettings _draft;
        private TarusPalette _pal;
        private SettingsTab _activeTab = SettingsTab.Displays;
        private bool _generalAppearanceSubTab = false;
        private string _selectedScopeFilter = "__ALL__";
        private string _expandedTriggerKey = "";
        private string _expandedHotkeyId = "";
        private string _recordingHotkeyId = "";
        private bool _confirmingHotkeyReset = false;
        private bool _confirmingPresetReset = false;

        public bool IsRecordingHotkey
        {
            get { return !string.IsNullOrEmpty(_recordingHotkeyId); }
        }

        private readonly DispatcherTimer _autoApplyTimer;
        private bool _pendingRebuildDisplayList = false;

        private readonly Dictionary<SettingsTab, Button> _navButtons = new Dictionary<SettingsTab, Button>();
        private readonly Dictionary<SettingsTab, TextBlock> _navLabels = new Dictionary<SettingsTab, TextBlock>();
        private readonly Dictionary<SettingsTab, Path> _navIcons = new Dictionary<SettingsTab, Path>();

        private Border _windowCard;
        private ScrollViewer _contentScroll;

        private static readonly Dictionary<SettingsTab, string> NavIconPaths = new Dictionary<SettingsTab, string>
        {
            { SettingsTab.Displays, "M2,3 L14,3 L14,11 L2,11 Z M6,11 L6,13.5 M10,11 L10,13.5 M4.5,13.5 L11.5,13.5" },
            { SettingsTab.Presets, "M8,2 L14.5,5.5 L8,9 L1.5,5.5 Z M1.5,8.5 L8,12 L14.5,8.5 M1.5,11.5 L8,15 L14.5,11.5" },
            { SettingsTab.Schedules, "M2.5,3.5 L13.5,3.5 L13.5,14 L2.5,14 Z M5,1.5 L5,4.5 M11,1.5 L11,4.5 M2.5,6.8 L13.5,6.8" },
            { SettingsTab.AppRules, "M2,2.5 L14,2.5 L14,13.5 L2,13.5 Z M2,5.8 L14,5.8 M5,9.5 L7.2,11.5 L11.2,7.8" },
            { SettingsTab.Triggers, "M8,2 A6,6 0 1 0 14,8 M8,4.5 L8,8.2 L10.5,9.8 M11.5,2 L10,5.2 L12.5,5.2 L11,8" },
            { SettingsTab.Hotkeys, "M1.5,4 L14.5,4 L14.5,12.5 L1.5,12.5 Z M4,6.5 L5.2,6.5 M7.2,6.5 L8.4,6.5 M10.4,6.5 L11.6,6.5 M4.5,9.8 L11.5,9.8" },
            { SettingsTab.General, "M2,4.5 L14,4.5 M2,8.5 L14,8.5 M2,12.5 L14,12.5 M5,3 L5,6 M11,7 L11,10 M7,11 L7,14" },
            { SettingsTab.About, "M8,2 A6,6 0 1 0 8.01,2 Z M8,7 L8,11.5 M8,4.6 L8,5.4" }
        };

        private static readonly Tuple<uint, string>[] CommonKeys = new Tuple<uint, string>[]
        {
            new Tuple<uint, string>(0x21, "Page Up"),
            new Tuple<uint, string>(0x22, "Page Down"),
            new Tuple<uint, string>(0x26, "Up"),
            new Tuple<uint, string>(0x28, "Down"),
            new Tuple<uint, string>(0x25, "Left"),
            new Tuple<uint, string>(0x27, "Right"),
            new Tuple<uint, string>(0x52, "R"),
            new Tuple<uint, string>(0x70, "F1"),
            new Tuple<uint, string>(0x71, "F2"),
            new Tuple<uint, string>(0x72, "F3"),
            new Tuple<uint, string>(0x73, "F4"),
            new Tuple<uint, string>(0x74, "F5"),
            new Tuple<uint, string>(0x75, "F6"),
            new Tuple<uint, string>(0x76, "F7"),
            new Tuple<uint, string>(0x77, "F8"),
            new Tuple<uint, string>(0x78, "F9"),
            new Tuple<uint, string>(0x79, "F10"),
            new Tuple<uint, string>(0x7A, "F11"),
            new Tuple<uint, string>(0x7B, "F12")
        };

        public SettingsWindow(
            DisplayManager displayManager,
            AppSettings currentSettings,
            Action<AppSettings, bool> onApplySettings,
            Action<PresetItem> onApplyPresetNow,
            Action onRefreshDisplays,
            Action onSwitchToAllDisplays,
            Action<bool> onRecordingStateChanged)
        {
            _displayManager = displayManager;
            _draft = SettingsManager.Clone(currentSettings);
            _onApplySettings = onApplySettings;
            _onApplyPresetNow = onApplyPresetNow;
            _onRefreshDisplays = onRefreshDisplays;
            _onSwitchToAllDisplays = onSwitchToAllDisplays;
            _onRecordingStateChanged = onRecordingStateChanged;

            Title = "Parla · " + Strings.Get("Settings");
            Width = 760;
            Height = 570;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = TarusPalette.UiFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed);
            Icon = IconFactory.CreateWpfAppIcon(128);

            _autoApplyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _autoApplyTimer.Tick += delegate
            {
                _autoApplyTimer.Stop();
                CommitNow(_pendingRebuildDisplayList);
                _pendingRebuildDisplayList = false;
            };

            Closing += delegate
            {
                SetRecordingHotkey("");
                if (_autoApplyTimer.IsEnabled)
                {
                    _autoApplyTimer.Stop();
                    CommitNow(_pendingRebuildDisplayList);
                    _pendingRebuildDisplayList = false;
                }
            };

            PreviewKeyDown += OnSettingsPreviewKeyDown;
            PreviewMouseWheel += OnSettingsPreviewMouseWheel;
            PreviewMouseDown += OnSettingsPreviewMouseDown;

            RebuildThemeAndShell(false);
            Loaded += delegate { ThemeResources.AnimateTarusEntry(_windowCard); };
        }

        private void SetRecordingHotkey(string hotkeyId)
        {
            string next = hotkeyId ?? "";
            if (_recordingHotkeyId == next) return;
            _recordingHotkeyId = next;
            if (_onRecordingStateChanged != null)
            {
                _onRecordingStateChanged(!string.IsNullOrEmpty(_recordingHotkeyId));
            }
        }

        private HotkeyBinding FindHotkeyById(string id)
        {
            if (string.IsNullOrEmpty(id) || _draft == null || _draft.Hotkeys == null) return null;
            foreach (HotkeyBinding h in _draft.Hotkeys)
            {
                if (string.Equals(h.Id, id, StringComparison.OrdinalIgnoreCase)) return h;
            }
            return null;
        }

        private void OnSettingsPreviewKeyDown(object sender, KeyEventArgs e)
        {
            Key actualKey = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (!IsRecordingHotkey)
            {
                if (actualKey == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
                return;
            }

            e.Handled = true;

            // Escape exits recording without changing the binding
            if (actualKey == Key.Escape)
            {
                SetRecordingHotkey("");
                RenderActiveTab();
                return;
            }

            // Ignore bare modifier keys while user holds them to press another key or scroll mouse
            if (actualKey == Key.LeftCtrl || actualKey == Key.RightCtrl ||
                actualKey == Key.LeftAlt || actualKey == Key.RightAlt ||
                actualKey == Key.LeftShift || actualKey == Key.RightShift ||
                actualKey == Key.LWin || actualKey == Key.RWin)
            {
                return;
            }

            int vk = KeyInterop.VirtualKeyFromKey(actualKey);
            if (vk <= 0) return;

            HotkeyBinding hk = FindHotkeyById(_recordingHotkeyId);
            if (hk != null)
            {
                ModifierKeys mods = Keyboard.Modifiers;
                hk.InputType = "Key";
                hk.Ctrl = (mods & ModifierKeys.Control) != 0;
                hk.Alt = (mods & ModifierKeys.Alt) != 0;
                hk.Shift = (mods & ModifierKeys.Shift) != 0;
                hk.VirtualKey = (uint)vk;
                hk.KeyName = FormatWpfKeyName(actualKey);
            }

            SetRecordingHotkey("");
            CommitNow(false);
            RenderActiveTab();
        }

        private void OnSettingsPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (!IsRecordingHotkey) return;
            e.Handled = true;

            HotkeyBinding hk = FindHotkeyById(_recordingHotkeyId);
            if (hk != null)
            {
                ModifierKeys mods = Keyboard.Modifiers;
                hk.InputType = e.Delta > 0 ? "WheelUp" : "WheelDown";
                hk.Ctrl = (mods & ModifierKeys.Control) != 0;
                hk.Alt = (mods & ModifierKeys.Alt) != 0;
                hk.Shift = (mods & ModifierKeys.Shift) != 0;
                hk.VirtualKey = 0;
                hk.KeyName = "";
            }

            SetRecordingHotkey("");
            CommitNow(false);
            RenderActiveTab();
        }

        private void OnSettingsPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!IsRecordingHotkey) return;
            if (e.ChangedButton != MouseButton.Middle &&
                e.ChangedButton != MouseButton.XButton1 &&
                e.ChangedButton != MouseButton.XButton2)
            {
                return;
            }

            e.Handled = true;
            HotkeyBinding hk = FindHotkeyById(_recordingHotkeyId);
            if (hk != null)
            {
                ModifierKeys mods = Keyboard.Modifiers;
                if (e.ChangedButton == MouseButton.Middle) hk.InputType = "MiddleClick";
                else if (e.ChangedButton == MouseButton.XButton1) hk.InputType = "XButton1";
                else hk.InputType = "XButton2";

                hk.Ctrl = (mods & ModifierKeys.Control) != 0;
                hk.Alt = (mods & ModifierKeys.Alt) != 0;
                hk.Shift = (mods & ModifierKeys.Shift) != 0;
                hk.VirtualKey = 0;
                hk.KeyName = "";
            }

            SetRecordingHotkey("");
            CommitNow(false);
            RenderActiveTab();
        }

        private static string FormatWpfKeyName(Key k)
        {
            switch (k)
            {
                case Key.PageUp: return "Page Up";
                case Key.PageDown: return "Page Down";
                case Key.Up: return "Up";
                case Key.Down: return "Down";
                case Key.Left: return "Left";
                case Key.Right: return "Right";
                case Key.Space: return "Space";
                case Key.Return: return "Enter";
                case Key.Back: return "Backspace";
                case Key.OemPlus: return "+";
                case Key.OemMinus: return "-";
                default:
                    string name = k.ToString();
                    if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
                        return name.Substring(1);
                    return name;
            }
        }

        public void RefreshThemeFromSystem()
        {
            if (TarusPalette.NormalizeThemeId(_draft.ThemeMode) == "system")
            {
                RebuildThemeAndShell(true);
            }
        }

        private void CommitDebounced(bool refreshDisplays)
        {
            if (refreshDisplays) _pendingRebuildDisplayList = true;
            _autoApplyTimer.Stop();
            _autoApplyTimer.Start();
        }

        private void CommitNow(bool refreshDisplays)
        {
            _autoApplyTimer.Stop();
            _pendingRebuildDisplayList = false;

            Strings.Current = _draft.Language == "en" ? AppLanguage.English : AppLanguage.Turkish;
            SettingsManager.SetStartupEnabled(_draft.StartWithWindows, _draft.StartInTray);
            SettingsManager.Save(_draft);

            if (_onApplySettings != null)
            {
                _onApplySettings(SettingsManager.Clone(_draft), refreshDisplays);
            }
        }

        private void RebuildThemeAndShell(bool preserveTab)
        {
            SettingsTab prevTab = _activeTab;
            double savedScroll = (preserveTab && _contentScroll != null) ? _contentScroll.VerticalOffset : 0.0;
            double savedLeft = Left;
            double savedTop = Top;
            bool hadPosition = IsLoaded;

            _pal = TarusPalette.Create(_draft.ThemeMode, _draft.AccentColorHex);

            Resources.MergedDictionaries.Clear();
            Resources.MergedDictionaries.Add(ThemeResources.CreateResourceDictionary(_pal));

            _navButtons.Clear();
            _navLabels.Clear();
            _navIcons.Clear();

            BuildShell();
            if (hadPosition)
            {
                Left = savedLeft;
                Top = savedTop;
            }
            SelectTab(preserveTab ? prevTab : SettingsTab.Displays);

            if (preserveTab && savedScroll > 0)
            {
                ScrollViewer sv = _contentScroll;
                sv.ScrollToVerticalOffset(savedScroll);
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                {
                    if (_contentScroll == sv) sv.ScrollToVerticalOffset(savedScroll);
                }));
            }
        }

        private void BuildShell()
        {
            Grid outer = new Grid { Margin = new Thickness(12) };

            Border shadowPlate = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(_pal.WindowBg),
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    BlurRadius = 22,
                    ShadowDepth = 6,
                    Opacity = _pal.IsLight ? 0.22 : 0.52,
                    Color = Colors.Black
                }
            };

            _windowCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(_pal.WindowBg),
                BorderBrush = new SolidColorBrush(_pal.WindowBorder),
                BorderThickness = new Thickness(1)
            };

            Grid mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // --- Header Bar ---
            Border headerBar = new Border
            {
                Background = new SolidColorBrush(_pal.HeaderBg),
                BorderBrush = new SolidColorBrush(_pal.Divider),
                BorderThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(11, 11, 0, 0),
                Padding = new Thickness(14, 0, 10, 0)
            };
            headerBar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Image logo = new Image
            {
                Source = IconFactory.CreateWpfIcon(128, _pal.IsLight),
                Width = 20,
                Height = 20,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 9, 0)
            };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.Fant);
            Grid.SetColumn(logo, 0);
            header.Children.Add(logo);

            StackPanel titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = "Parla",
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = " · Tarus",
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button minBtn = CreateVectorHeaderButton("M3,8 L13,8");
            minBtn.Click += delegate { WindowState = WindowState.Minimized; };
            Button closeIconBtn = CreateVectorHeaderButton("M3.5,3.5 L12.5,12.5 M12.5,3.5 L3.5,12.5");
            closeIconBtn.Margin = new Thickness(2, 0, 0, 0);
            closeIconBtn.Click += delegate { Close(); };
            winBtns.Children.Add(minBtn);
            winBtns.Children.Add(closeIconBtn);
            Grid.SetColumn(winBtns, 2);
            header.Children.Add(winBtns);

            headerBar.Child = header;
            Grid.SetRow(headerBar, 0);
            mainGrid.Children.Add(headerBar);

            // --- Body: Sidebar + Full-Height Content Panel (NO Close/Apply footer — auto-apply!) ---
            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(184) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border sidebarFrame = new Border
            {
                Background = new SolidColorBrush(_pal.SidebarBg),
                BorderBrush = new SolidColorBrush(_pal.Divider),
                BorderThickness = new Thickness(0, 0, 1, 0),
                CornerRadius = new CornerRadius(0, 0, 0, 11),
                Padding = new Thickness(10, 10, 10, 12)
            };

            Grid sidebar = new Grid();
            sidebar.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            sidebar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            StackPanel topNav = new StackPanel();
            topNav.Children.Add(CreateNavButton(SettingsTab.Displays, "NavDisplays"));
            topNav.Children.Add(CreateNavButton(SettingsTab.Presets, "NavPresets"));
            topNav.Children.Add(CreateSidebarDivider());
            topNav.Children.Add(CreateNavButton(SettingsTab.Schedules, "NavSchedules"));
            topNav.Children.Add(CreateNavButton(SettingsTab.AppRules, "NavAppRules"));
            topNav.Children.Add(CreateNavButton(SettingsTab.Triggers, "NavTriggers"));
            topNav.Children.Add(CreateNavButton(SettingsTab.Hotkeys, "NavHotkeys"));
            topNav.Children.Add(CreateSidebarDivider());
            topNav.Children.Add(CreateNavButton(SettingsTab.General, "NavGeneral"));
            Grid.SetRow(topNav, 0);
            sidebar.Children.Add(topNav);

            Button aboutBtn = CreateNavButton(SettingsTab.About, "NavAbout");
            Grid.SetRow(aboutBtn, 1);
            sidebar.Children.Add(aboutBtn);

            sidebarFrame.Child = sidebar;
            Grid.SetColumn(sidebarFrame, 0);
            body.Children.Add(sidebarFrame);

            // Full-height right content card
            Border contentFrame = new Border
            {
                Margin = new Thickness(14, 12, 14, 14),
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(_pal.ContentBg),
                BorderBrush = new SolidColorBrush(_pal.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(16, 14, 10, 14)
            };

            _contentScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 8, 0)
            };
            contentFrame.Child = _contentScroll;

            Grid.SetColumn(contentFrame, 1);
            body.Children.Add(contentFrame);

            Grid.SetRow(body, 1);
            mainGrid.Children.Add(body);

            _windowCard.Child = mainGrid;
            outer.Children.Add(shadowPlate);
            outer.Children.Add(_windowCard);
            Content = outer;
        }

        private Button CreateVectorHeaderButton(string pathData)
        {
            Path icon = new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(_pal.TextMuted),
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 11,
                Height = 11,
                Stretch = Stretch.Uniform
            };
            Button btn = new Button
            {
                Content = icon,
                Style = (Style)Resources["HeaderIconButton"]
            };
            btn.MouseEnter += delegate { icon.Stroke = new SolidColorBrush(_pal.TextWhite); };
            btn.MouseLeave += delegate { icon.Stroke = new SolidColorBrush(_pal.TextMuted); };
            return btn;
        }

        private Border CreateSidebarDivider()
        {
            return new Border
            {
                Height = 1,
                Background = new SolidColorBrush(_pal.Divider),
                Margin = new Thickness(6, 7, 6, 7)
            };
        }

        private Button CreateNavButton(SettingsTab tab, string stringKey)
        {
            StackPanel content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Path icon = new Path
            {
                Data = Geometry.Parse(NavIconPaths[tab]),
                Stroke = new SolidColorBrush(_pal.TextMuted),
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };

            TextBlock label = new TextBlock
            {
                Text = Strings.Get(stringKey),
                Foreground = new SolidColorBrush(_pal.TextSecondary),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };

            content.Children.Add(icon);
            content.Children.Add(label);

            Button btn = new Button
            {
                Content = content,
                Height = 34,
                Margin = new Thickness(0, 1.5, 0, 1.5),
                Cursor = Cursors.Hand,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };

            ControlTemplate tmpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            borderFactory.SetValue(Border.PaddingProperty, new Thickness(10, 0, 10, 0));
            borderFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            FrameworkElementFactory cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            borderFactory.AppendChild(cpFactory);
            tmpl.VisualTree = borderFactory;
            btn.Template = tmpl;

            btn.MouseEnter += delegate
            {
                if (_activeTab != tab) btn.Background = new SolidColorBrush(_pal.NavHoverBg);
            };
            btn.MouseLeave += delegate
            {
                if (_activeTab != tab) btn.Background = Brushes.Transparent;
            };
            btn.Click += delegate { SelectTab(tab); };

            _navButtons[tab] = btn;
            _navLabels[tab] = label;
            _navIcons[tab] = icon;
            return btn;
        }

        private void RefreshNavLocalization()
        {
            Title = "Parla · " + Strings.Get("Settings");
            _navLabels[SettingsTab.Displays].Text = Strings.Get("NavDisplays");
            _navLabels[SettingsTab.Presets].Text = Strings.Get("NavPresets");
            _navLabels[SettingsTab.Schedules].Text = Strings.Get("NavSchedules");
            _navLabels[SettingsTab.AppRules].Text = Strings.Get("NavAppRules");
            _navLabels[SettingsTab.Triggers].Text = Strings.Get("NavTriggers");
            _navLabels[SettingsTab.Hotkeys].Text = Strings.Get("NavHotkeys");
            _navLabels[SettingsTab.General].Text = Strings.Get("NavGeneral");
            _navLabels[SettingsTab.About].Text = Strings.Get("NavAbout");
        }

        public void VerifyAllTabs()
        {
            SettingsTab[] all = new SettingsTab[]
            {
                SettingsTab.Displays, SettingsTab.Presets, SettingsTab.Schedules,
                SettingsTab.AppRules, SettingsTab.Triggers, SettingsTab.Hotkeys,
                SettingsTab.General, SettingsTab.About
            };
            foreach (SettingsTab tab in all)
            {
                SelectTab(tab);
                UpdateLayout();
            }
            _generalAppearanceSubTab = true;
            SelectTab(SettingsTab.General);
            UpdateLayout();

            // Verify all 9 ozluk + System themes render cleanly
            foreach (ThemeDescriptor td in TarusPalette.GetAllThemes())
            {
                _draft.ThemeMode = td.Id;
                _draft.AccentColorHex = "";
                RebuildThemeAndShell(true);
                UpdateLayout();
            }
        }

        private void SelectTab(SettingsTab tab)
        {
            bool changedTab = (_activeTab != tab);
            if (tab != SettingsTab.Hotkeys)
            {
                if (IsRecordingHotkey) SetRecordingHotkey("");
                _confirmingHotkeyReset = false;
            }
            if (tab != SettingsTab.Presets)
            {
                _confirmingPresetReset = false;
            }
            _activeTab = tab;

            foreach (KeyValuePair<SettingsTab, Button> kv in _navButtons)
            {
                bool active = kv.Key == tab;
                kv.Value.Background = active ? new SolidColorBrush(_pal.Accent) : Brushes.Transparent;
                _navLabels[kv.Key].Foreground = active
                    ? Brushes.White
                    : new SolidColorBrush(_pal.TextSecondary);
                _navLabels[kv.Key].FontWeight = active ? FontWeights.Medium : FontWeights.Normal;
                _navIcons[kv.Key].Stroke = active
                    ? Brushes.White
                    : new SolidColorBrush(_pal.TextMuted);
            }

            RenderActiveTab(!changedTab);
        }

        private void RenderActiveTab()
        {
            RenderActiveTab(true);
        }

        private void RenderActiveTab(bool preserveScroll)
        {
            double savedScroll = (preserveScroll && _contentScroll != null) ? _contentScroll.VerticalOffset : 0.0;

            switch (_activeTab)
            {
                case SettingsTab.Displays: _contentScroll.Content = BuildDisplaysTab(); break;
                case SettingsTab.Presets: _contentScroll.Content = BuildPresetsTab(); break;
                case SettingsTab.Schedules: _contentScroll.Content = BuildSchedulesTab(); break;
                case SettingsTab.AppRules: _contentScroll.Content = BuildAppRulesTab(); break;
                case SettingsTab.Triggers: _contentScroll.Content = BuildTriggersTab(); break;
                case SettingsTab.Hotkeys: _contentScroll.Content = BuildHotkeysTab(); break;
                case SettingsTab.General: _contentScroll.Content = BuildGeneralTab(); break;
                case SettingsTab.About: _contentScroll.Content = BuildAboutTab(); break;
            }

            if (_contentScroll != null)
            {
                if (preserveScroll && savedScroll > 0)
                {
                    ScrollViewer sv = _contentScroll;
                    sv.UpdateLayout();
                    sv.ScrollToVerticalOffset(savedScroll);
                    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
                    {
                        if (_contentScroll == sv) sv.ScrollToVerticalOffset(savedScroll);
                    }));
                }
                else if (!preserveScroll)
                {
                    _contentScroll.ScrollToTop();
                }
            }
        }

        // =====================================================================
        // TAB 1: DISPLAYS
        // =====================================================================
        private UIElement BuildDisplaysTab()
        {
            StackPanel root = new StackPanel();
            List<DisplayDevice> devices = _displayManager.GetDisplaysSnapshot();

            foreach (DisplayDevice dev in devices)
            {
                DisplayDevice capturedDev = dev;
                DisplayProfileConfig profile = _draft.GetOrCreateDisplayProfile(capturedDev.DeviceName);

                Border card = CreateSectionCard();
                StackPanel sp = new StackPanel();

                string gpuText = string.IsNullOrEmpty(capturedDev.GpuAdapterName)
                    ? capturedDev.GetModeDescription()
                    : (Strings.Get("ConnectedTo") + " " + capturedDev.GpuAdapterName);

                sp.Children.Add(new TextBlock
                {
                    Text = gpuText,
                    Foreground = new SolidColorBrush(_pal.TextMuted),
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 0, 3)
                });

                int schCount = CountSchedulesForDisplay(capturedDev.DeviceName);
                int ruleCount = CountRulesForDisplay(capturedDev.DeviceName);
                string ruleSummary = (schCount == 0 && ruleCount == 0)
                    ? Strings.Get("NoSchedulesOrRules")
                    : Strings.Format("DisplayRulesSummary", schCount, ruleCount);

                sp.Children.Add(new TextBlock
                {
                    Text = ruleSummary,
                    Foreground = new SolidColorBrush(_pal.TextPrimary),
                    FontSize = 12,
                    Margin = new Thickness(0, 0, 0, 10)
                });

                TextBox nameBox = new TextBox
                {
                    Style = (Style)Resources["DarkTextBox"],
                    Text = string.IsNullOrEmpty(profile.CustomName) ? capturedDev.GetDisplayLabel() : profile.CustomName,
                    Height = 33,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                string defaultLabel = capturedDev.GetDisplayLabel();
                nameBox.TextChanged += delegate
                {
                    string txt = (nameBox.Text ?? "").Trim();
                    profile.CustomName = txt == defaultLabel ? "" : txt;
                    CommitDebounced(true);
                };
                sp.Children.Add(nameBox);

                // Toggle 1: Brightness control enabled
                StackPanel row1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 9) };
                CheckBox enabledToggle = new CheckBox
                {
                    Style = (Style)Resources["Win11ToggleSwitch"],
                    IsChecked = profile.Enabled
                };
                enabledToggle.Click += delegate
                {
                    profile.Enabled = enabledToggle.IsChecked == true;
                    CommitNow(true);
                };
                row1.Children.Add(enabledToggle);
                row1.Children.Add(new TextBlock
                {
                    Text = Strings.Get("BrightnessControlEnabled"),
                    Foreground = new SolidColorBrush(_pal.TextWhite),
                    FontSize = 12.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(11, 0, 0, 0)
                });
                sp.Children.Add(row1);

                // Toggle 2: Use hardware brightness (DDC/CI)
                StackPanel row2 = new StackPanel { Orientation = Orientation.Horizontal };
                CheckBox ddcToggle = new CheckBox
                {
                    Style = (Style)Resources["Win11ToggleSwitch"],
                    IsChecked = profile.UseHardwareDdcCi && capturedDev.HardwareDdcSupported,
                    IsEnabled = capturedDev.HardwareDdcSupported
                };
                ddcToggle.Click += delegate
                {
                    profile.UseHardwareDdcCi = ddcToggle.IsChecked == true;
                    CommitNow(true);
                    RenderActiveTab();
                };
                row2.Children.Add(ddcToggle);
                row2.Children.Add(new TextBlock
                {
                    Text = Strings.Get("UseHardwareDdc") + (capturedDev.HardwareDdcSupported ? "" : " (" + Strings.Get("ModeSoftware") + ")"),
                    Foreground = new SolidColorBrush(capturedDev.HardwareDdcSupported ? _pal.TextPrimary : _pal.TextMuted),
                    FontSize = 12.5,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(11, 0, 0, 0)
                });
                sp.Children.Add(row2);

                if (capturedDev.SupportsInputSwitching)
                {
                    sp.Children.Add(new Border
                    {
                        Height = 1,
                        Background = new SolidColorBrush(_pal.CardBorder),
                        Margin = new Thickness(0, 12, 0, 10)
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = Strings.Get("InputSourceLabel"),
                        Foreground = new SolidColorBrush(_pal.TextWhite),
                        FontSize = 12.5,
                        FontWeight = FontWeights.Medium
                    });
                    sp.Children.Add(new TextBlock
                    {
                        Text = Strings.Get("InputSourceSub"),
                        Foreground = new SolidColorBrush(_pal.TextMuted),
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 0, 8)
                    });

                    List<uint> inputCodes = (capturedDev.SupportedInputCodes != null && capturedDev.SupportedInputCodes.Count > 0)
                        ? capturedDev.SupportedInputCodes
                        : _displayManager.GetAvailableInputCodes(capturedDev);
                    foreach (uint rawCode in inputCodes)
                    {
                        uint code = rawCode;
                        InputAliasItem alias = profile.GetOrCreateInputAlias(code);
                        bool isCurrent = capturedDev.CurrentInputCode == code;

                        Grid inRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                        inRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        inRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                        inRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(122) });
                        inRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                        inRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                        CheckBox visCb = new CheckBox
                        {
                            Style = (Style)Resources["ModernCheckBox"],
                            IsChecked = alias.Enabled,
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        visCb.Click += delegate
                        {
                            alias.Enabled = visCb.IsChecked == true;
                            CommitNow(true);
                        };
                        Grid.SetColumn(visCb, 0);
                        inRow.Children.Add(visCb);

                        Button switchBtn = new Button
                        {
                            Content = DisplayManager.GetStandardInputName(code),
                            Style = (Style)Resources[isCurrent ? "AccentButton" : "PillChoiceButton"],
                            Height = 28,
                            HorizontalContentAlignment = HorizontalAlignment.Center
                        };
                        switchBtn.Click += delegate
                        {
                            _displayManager.SetInputSource(capturedDev, code);
                            CommitNow(true);
                            RenderActiveTab();
                        };
                        Grid.SetColumn(switchBtn, 2);
                        inRow.Children.Add(switchBtn);

                        TextBox aliasBox = new TextBox
                        {
                            Style = (Style)Resources["DarkTextBox"],
                            Height = 28,
                            Text = alias.CustomName ?? "",
                            ToolTip = Strings.Get("InputAliasHint")
                        };
                        aliasBox.TextChanged += delegate
                        {
                            alias.CustomName = (aliasBox.Text ?? "").Trim();
                            CommitDebounced(true);
                        };
                        Grid.SetColumn(aliasBox, 4);
                        inRow.Children.Add(aliasBox);

                        sp.Children.Add(inRow);
                    }
                }

                card.Child = sp;
                root.Children.Add(card);
            }

            // Interactive "+" Linked Display Group / Scan Displays Button
            StackPanel groupArea = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 22, 0, 12)
            };

            Button plusBtn = new Button
            {
                Width = 60,
                Height = 60,
                Content = "+",
                FontSize = 32,
                FontWeight = FontWeights.Light,
                Style = (Style)Resources["DarkActionButton"],
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10),
                ToolTip = devices.Count > 1 ? Strings.Get("ActivateAllGroup") : Strings.Get("ScanDisplays")
            };
            plusBtn.Click += delegate
            {
                if (devices.Count > 1)
                {
                    if (_onSwitchToAllDisplays != null) _onSwitchToAllDisplays();
                }
                else
                {
                    if (_onRefreshDisplays != null) _onRefreshDisplays();
                    RenderActiveTab();
                }
            };
            groupArea.Children.Add(plusBtn);

            groupArea.Children.Add(new TextBlock
            {
                Text = devices.Count > 1
                    ? Strings.Format("LinkedGroupReady", devices.Count)
                    : Strings.Get("ConnectAnotherDisplay"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 12,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 340
            });
            root.Children.Add(groupArea);

            return root;
        }

        private UIElement CreateSplitResetControl(bool isConfirming, Action onStartConfirm, Action onConfirm, Action onCancel)
        {
            Grid slot = new Grid
            {
                Width = 176,
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!isConfirming)
            {
                Button resetDefBtn = new Button
                {
                    Content = Strings.Get("ResetHotkeysToDefaults"),
                    Style = (Style)Resources["DarkActionButton"],
                    Height = 34,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Center
                };
                resetDefBtn.Click += delegate { if (onStartConfirm != null) onStartConfirm(); };
                slot.Children.Add(resetDefBtn);
            }
            else
            {
                slot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                slot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                slot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Button cancelBtn = new Button
                {
                    Content = Strings.Get("Reject"),
                    Style = (Style)Resources["DarkActionButton"],
                    Height = 34,
                    Padding = new Thickness(6, 0, 6, 0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Center
                };
                cancelBtn.Click += delegate { if (onCancel != null) onCancel(); };
                Grid.SetColumn(cancelBtn, 0);
                slot.Children.Add(cancelBtn);

                Button confirmBtn = new Button
                {
                    Content = Strings.Get("Confirm"),
                    Style = (Style)Resources["PrimaryBlueButton"],
                    Height = 34,
                    Padding = new Thickness(6, 0, 6, 0),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Center
                };
                confirmBtn.Click += delegate { if (onConfirm != null) onConfirm(); };
                Grid.SetColumn(confirmBtn, 2);
                slot.Children.Add(confirmBtn);
            }

            return slot;
        }

        // =====================================================================
        // TAB 2: PRESETS
        // =====================================================================
        private UIElement BuildPresetsTab()
        {
            StackPanel root = new StackPanel();
            root.Children.Add(CreateTabHeader(Strings.Get("NavPresets"), Strings.Get("PresetsSubtitle")));

            root.Children.Add(BuildTestScreenCalibrationCard());

            // Top action bar: directly below header and above cards
            Grid topActionRow = new Grid { Margin = new Thickness(0, 0, 0, 12), Height = 34 };
            topActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement resetSlot = CreateSplitResetControl(
                _confirmingPresetReset,
                delegate
                {
                    _confirmingPresetReset = true;
                    RenderActiveTab();
                },
                delegate
                {
                    _confirmingPresetReset = false;
                    _draft.ResetPresetsToDefaults();
                    CommitNow(false);
                    RenderActiveTab();
                },
                delegate
                {
                    _confirmingPresetReset = false;
                    RenderActiveTab();
                });
            Grid.SetColumn(resetSlot, 0);
            topActionRow.Children.Add(resetSlot);

            Button addBtn = new Button
            {
                Content = Strings.Get("AddPreset"),
                Style = (Style)Resources["PrimaryBlueButton"],
                Height = 34,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 136
            };
            addBtn.Click += delegate
            {
                _confirmingPresetReset = false;
                _draft.Presets.Add(new PresetItem
                {
                    Name = Strings.IsTurkish ? ("Ön Ayar " + (_draft.Presets.Count + 1)) : ("Preset " + (_draft.Presets.Count + 1)),
                    Brightness = 60,
                    ApplyBrightness = true,
                    Contrast = 50,
                    ApplyContrast = false,
                    Temperature = 4500,
                    ApplyTemperature = true,
                    DefaultBrightness = 60,
                    DefaultApplyBrightness = true,
                    DefaultContrast = 50,
                    DefaultApplyContrast = false,
                    DefaultTemperature = 4500,
                    DefaultApplyTemperature = true
                });
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(addBtn, 2);
            topActionRow.Children.Add(addBtn);

            root.Children.Add(topActionRow);

            for (int i = 0; i < _draft.Presets.Count; i++)
            {
                root.Children.Add(BuildPresetCard(_draft.Presets[i]));
            }

            return root;
        }

        private Border BuildTestScreenCalibrationCard()
        {
            Border card = CreateSectionCard();
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(new TextBlock
            {
                Text = Strings.Get("TestScreenTitle"),
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold
            });
            left.Children.Add(new TextBlock
            {
                Text = Strings.Get("TestScreenDesc"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 14, 0)
            });

            // Mini grayscale swatch preview strip inside card
            Grid previewStrip = new Grid { Height = 10, Margin = new Thickness(0, 10, 14, 0) };
            int[] steps = new int[] { 0, 12, 25, 40, 55, 70, 85, 100 };
            for (int i = 0; i < steps.Length; i++)
            {
                previewStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                byte v = (byte)Math.Round(steps[i] * 2.55);
                Border cell = new Border { Background = new SolidColorBrush(Color.FromRgb(v, v, v)) };
                Grid.SetColumn(cell, i);
                previewStrip.Children.Add(cell);
            }
            left.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(4),
                ClipToBounds = true,
                BorderBrush = new SolidColorBrush(_pal.ControlBorder),
                BorderThickness = new Thickness(1),
                Child = previewStrip
            });

            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            Button openBtn = new Button
            {
                Style = (Style)Resources["PrimaryBlueButton"],
                Content = Strings.Get("TestScreenOpen"),
                VerticalAlignment = VerticalAlignment.Center,
                Height = 34,
                Padding = new Thickness(16, 0, 16, 0)
            };
            openBtn.Click += delegate
            {
                try
                {
                    TestScreenWindow w = new TestScreenWindow(_displayManager, _draft, null, _pal, delegate
                    {
                        Window ownerWindow = Application.Current != null ? Application.Current.MainWindow : null;
                        MainWindow mw = ownerWindow as MainWindow;
                        if (mw != null)
                        {
                            mw.Dispatcher.BeginInvoke(new Action(mw.RefreshExternalChangesNow));
                        }
                    });
                    w.Owner = this;
                    w.ShowDialog();
                }
                catch { }
            };
            Grid.SetColumn(openBtn, 1);
            g.Children.Add(openBtn);

            card.Child = g;
            return card;
        }

        private Border BuildPresetCard(PresetItem preset)
        {
            Border card = CreateSectionCard();
            StackPanel sp = new StackPanel();

            Grid topRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox nameBox = new TextBox { Style = (Style)Resources["DarkTextBox"], Text = preset.Name, Height = 30 };
            nameBox.TextChanged += delegate { preset.Name = nameBox.Text; CommitDebounced(false); };
            Grid.SetColumn(nameBox, 0);
            topRow.Children.Add(nameBox);

            Button applyNowBtn = new Button { Content = Strings.Get("ApplyNow"), Style = (Style)Resources["PillChoiceButton"], Height = 30 };
            applyNowBtn.Click += delegate
            {
                CommitNow(false);
                if (_onApplyPresetNow != null) _onApplyPresetNow(preset);
            };
            Grid.SetColumn(applyNowBtn, 2);
            topRow.Children.Add(applyNowBtn);

            Button delBtn = CreateVectorHeaderButton("M3.5,3.5 L12.5,12.5 M12.5,3.5 L3.5,12.5");
            delBtn.Width = 28;
            delBtn.Height = 28;
            delBtn.Click += delegate
            {
                _draft.Presets.Remove(preset);
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(delBtn, 4);
            topRow.Children.Add(delBtn);
            sp.Children.Add(topRow);

            ComboBox targetCombo = BuildDisplayTargetCombo(preset.TargetDisplay, false, delegate(string val) { preset.TargetDisplay = val; CommitNow(false); });
            targetCombo.Margin = new Thickness(0, 0, 0, 10);
            sp.Children.Add(targetCombo);

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Brightness"), preset.ApplyBrightness, preset.Brightness, 0, 100, 1, false,
                delegate(bool en) { preset.ApplyBrightness = en; CommitNow(false); },
                delegate(int val) { preset.Brightness = val; CommitDebounced(false); }));

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Contrast"), preset.ApplyContrast, preset.Contrast, 0, 100, 1, false,
                delegate(bool en) { preset.ApplyContrast = en; CommitNow(false); },
                delegate(int val) { preset.Contrast = val; CommitDebounced(false); }));

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Temperature"), preset.ApplyTemperature, preset.Temperature, 2700, 10300, 100, true,
                delegate(bool en) { preset.ApplyTemperature = en; CommitNow(false); },
                delegate(int val) { preset.Temperature = val; CommitDebounced(false); }));

            card.Child = sp;
            return card;
        }

        // =====================================================================
        // TAB 3: SCHEDULES
        // =====================================================================
        private UIElement BuildSchedulesTab()
        {
            StackPanel root = new StackPanel();
            string sub = _draft.Schedules.Count == 0
                ? Strings.Get("NoSchedulesYet")
                : Strings.Format("SchedulesCount", _draft.Schedules.Count);
            root.Children.Add(CreateTabHeader(Strings.Get("NavSchedules"), sub));

            Grid topBar = new Grid { Margin = new Thickness(0, 0, 0, 12), Height = 34 };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ComboBox filter = BuildDisplayTargetCombo(_selectedScopeFilter, false, delegate(string val)
            {
                _selectedScopeFilter = val;
                RenderActiveTab();
            });
            filter.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(filter, 0);
            topBar.Children.Add(filter);

            Button addBtn = new Button
            {
                Content = Strings.Get("AddSchedule"),
                Style = (Style)Resources["PrimaryBlueButton"],
                Height = 34,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 136
            };
            addBtn.Click += delegate
            {
                _draft.Schedules.Add(new ScheduleItem
                {
                    TargetDisplay = _selectedScopeFilter,
                    Time = _draft.Schedules.Count == 0 ? "21:00" : "08:00",
                    Brightness = _draft.Schedules.Count == 0 ? 35 : 85,
                    ApplyTemperature = true,
                    Temperature = _draft.Schedules.Count == 0 ? 3800 : 6500
                });
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(addBtn, 2);
            topBar.Children.Add(addBtn);
            root.Children.Add(topBar);

            List<ScheduleItem> visible = new List<ScheduleItem>();
            foreach (ScheduleItem sch in _draft.Schedules)
            {
                if (_selectedScopeFilter == "__ALL__" || sch.TargetDisplay == _selectedScopeFilter || sch.TargetDisplay == "__ALL__")
                    visible.Add(sch);
            }

            if (visible.Count == 0)
            {
                Border emptyBox = CreateSectionCard();
                emptyBox.Child = new TextBlock { Text = Strings.Get("EmptySchedulesHint"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 12 };
                root.Children.Add(emptyBox);
            }
            else
            {
                foreach (ScheduleItem sch in visible) root.Children.Add(BuildScheduleCard(sch));
            }

            return root;
        }

        private Border BuildScheduleCard(ScheduleItem sch)
        {
            Border card = CreateSectionCard();
            StackPanel sp = new StackPanel();

            Grid headerRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            CheckBox enToggle = new CheckBox { Style = (Style)Resources["Win11ToggleSwitch"], IsChecked = sch.Enabled };
            enToggle.Click += delegate { sch.Enabled = enToggle.IsChecked == true; CommitNow(false); };
            Grid.SetColumn(enToggle, 0);
            headerRow.Children.Add(enToggle);

            TextBox timeBox = new TextBox
            {
                Style = (Style)Resources["DarkTextBox"],
                Text = sch.Time,
                FontFamily = TarusPalette.MonoFont,
                Height = 32,
                ToolTip = Strings.Get("TimeLabel")
            };
            timeBox.TextChanged += delegate { sch.Time = timeBox.Text.Trim(); CommitDebounced(false); };
            Grid.SetColumn(timeBox, 2);
            headerRow.Children.Add(timeBox);

            ComboBox target = BuildDisplayTargetCombo(sch.TargetDisplay, false, delegate(string val) { sch.TargetDisplay = val; CommitNow(false); });
            target.Height = 32;
            Grid.SetColumn(target, 4);
            headerRow.Children.Add(target);

            Button testBtn = new Button { Content = Strings.Get("TestNow"), Style = (Style)Resources["PillChoiceButton"], Height = 30 };
            testBtn.Click += delegate
            {
                _displayManager.ApplyLevelsToTargets(
                    sch.TargetDisplay,
                    sch.ApplyBrightness, sch.Brightness,
                    sch.ApplyContrast, sch.Contrast,
                    sch.ApplyTemperature, sch.Temperature,
                    null);
            };
            Grid.SetColumn(testBtn, 6);
            headerRow.Children.Add(testBtn);

            Button del = CreateVectorHeaderButton("M3.5,3.5 L12.5,12.5 M12.5,3.5 L3.5,12.5");
            del.Width = 28;
            del.Height = 28;
            del.Click += delegate
            {
                _draft.Schedules.Remove(sch);
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(del, 8);
            headerRow.Children.Add(del);
            sp.Children.Add(headerRow);

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Brightness"), sch.ApplyBrightness, sch.Brightness, 0, 100, 1, false,
                delegate(bool en) { sch.ApplyBrightness = en; CommitNow(false); },
                delegate(int v) { sch.Brightness = v; CommitDebounced(false); }));

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Temperature"), sch.ApplyTemperature, sch.Temperature, 2700, 10300, 100, true,
                delegate(bool en) { sch.ApplyTemperature = en; CommitNow(false); },
                delegate(int v) { sch.Temperature = v; CommitDebounced(false); }));

            card.Child = sp;
            return card;
        }

        // =====================================================================
        // TAB 4: APP RULES
        // =====================================================================
        private UIElement BuildAppRulesTab()
        {
            StackPanel root = new StackPanel();
            string sub = _draft.AppRules.Count == 0
                ? Strings.Get("NoAppRulesYet")
                : Strings.Format("AppRulesCount", _draft.AppRules.Count);
            root.Children.Add(CreateTabHeader(Strings.Get("NavAppRules"), sub));

            Grid topBar = new Grid { Margin = new Thickness(0, 0, 0, 12), Height = 34 };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            ComboBox filter = BuildDisplayTargetCombo(_selectedScopeFilter, false, delegate(string val)
            {
                _selectedScopeFilter = val;
                RenderActiveTab();
            });
            filter.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(filter, 0);
            topBar.Children.Add(filter);

            Button addBtn = new Button
            {
                Content = Strings.Get("AddRule"),
                Style = (Style)Resources["PrimaryBlueButton"],
                Height = 34,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 136
            };
            addBtn.Click += delegate
            {
                _draft.AppRules.Add(new AppRuleItem
                {
                    TargetDisplay = _selectedScopeFilter,
                    ProcessName = "vlc.exe",
                    Brightness = 100,
                    ApplyBrightness = true
                });
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(addBtn, 2);
            topBar.Children.Add(addBtn);
            root.Children.Add(topBar);

            if (_draft.AppRules.Count == 0)
            {
                Border emptyBox = CreateSectionCard();
                emptyBox.Child = new TextBlock { Text = Strings.Get("EmptyAppRulesHint"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 12 };
                root.Children.Add(emptyBox);
            }
            else
            {
                foreach (AppRuleItem rule in _draft.AppRules)
                {
                    if (_selectedScopeFilter != "__ALL__" && rule.TargetDisplay != _selectedScopeFilter && rule.TargetDisplay != "__ALL__")
                        continue;
                    root.Children.Add(BuildAppRuleCard(rule));
                }
            }

            return root;
        }

        private Border BuildAppRuleCard(AppRuleItem rule)
        {
            Border card = CreateSectionCard();
            StackPanel sp = new StackPanel();

            Grid headerRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            CheckBox enToggle = new CheckBox { Style = (Style)Resources["Win11ToggleSwitch"], IsChecked = rule.Enabled };
            enToggle.Click += delegate { rule.Enabled = enToggle.IsChecked == true; CommitNow(false); };
            Grid.SetColumn(enToggle, 0);
            headerRow.Children.Add(enToggle);

            TextBox procBox = new TextBox
            {
                Style = (Style)Resources["DarkTextBox"],
                Text = rule.ProcessName,
                FontFamily = TarusPalette.MonoFont,
                Height = 32,
                ToolTip = Strings.Get("ProcessNameLabel")
            };
            procBox.TextChanged += delegate { rule.ProcessName = procBox.Text.Trim(); CommitDebounced(false); };
            Grid.SetColumn(procBox, 2);
            headerRow.Children.Add(procBox);

            Button pickBtn = new Button { Content = Strings.Get("PickRunningApp"), Style = (Style)Resources["PillChoiceButton"], Height = 32 };
            pickBtn.Click += delegate
            {
                ContextMenu cm = new ContextMenu();
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (Process p in Process.GetProcesses())
                    {
                        try
                        {
                            if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(p.ProcessName) && seen.Add(p.ProcessName))
                            {
                                string exeName = p.ProcessName + ".exe";
                                MenuItem mi = new MenuItem { Header = exeName };
                                mi.Click += delegate { procBox.Text = exeName; };
                                cm.Items.Add(mi);
                            }
                        }
                        catch { }
                    }
                }
                catch { }
                if (cm.Items.Count > 0)
                {
                    cm.PlacementTarget = pickBtn;
                    cm.IsOpen = true;
                }
            };
            Grid.SetColumn(pickBtn, 4);
            headerRow.Children.Add(pickBtn);

            Button del = CreateVectorHeaderButton("M3.5,3.5 L12.5,12.5 M12.5,3.5 L3.5,12.5");
            del.Width = 28;
            del.Height = 28;
            del.Click += delegate
            {
                _draft.AppRules.Remove(rule);
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(del, 6);
            headerRow.Children.Add(del);
            sp.Children.Add(headerRow);

            ComboBox target = BuildDisplayTargetCombo(rule.TargetDisplay, false, delegate(string val) { rule.TargetDisplay = val; CommitNow(false); });
            target.Height = 32;
            target.Margin = new Thickness(0, 0, 0, 10);
            sp.Children.Add(target);

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Brightness"), rule.ApplyBrightness, rule.Brightness, 0, 100, 1, false,
                delegate(bool en) { rule.ApplyBrightness = en; CommitNow(false); },
                delegate(int v) { rule.Brightness = v; CommitDebounced(false); }));

            sp.Children.Add(BuildOptionalLevelSlider(
                Strings.Get("Temperature"), rule.ApplyTemperature, rule.Temperature, 2700, 10300, 100, true,
                delegate(bool en) { rule.ApplyTemperature = en; CommitNow(false); },
                delegate(int v) { rule.Temperature = v; CommitDebounced(false); }));

            card.Child = sp;
            return card;
        }

        // =====================================================================
        // TAB 5: TRIGGERS
        // =====================================================================
        private UIElement BuildTriggersTab()
        {
            StackPanel root = new StackPanel();
            TriggerSettings t = _draft.Triggers;

            int activeCount = (t.IdleEnabled ? 1 : 0) + (t.LockEnabled ? 1 : 0) + (t.LowBatteryEnabled ? 1 : 0) + (t.BatteryPowerEnabled ? 1 : 0);
            string sub = activeCount == 0 ? Strings.Get("NoTriggersEnabled") : Strings.Format("TriggersEnabledCount", activeCount);
            root.Children.Add(CreateTabHeader(Strings.Get("NavTriggers"), sub));

            root.Children.Add(BuildTriggerCard(
                "idle",
                "M8,2 A6,6 0 1 0 14,8 M8,4.5 L8,8 L10.5,9.5",
                Strings.Get("TriggerIdle"),
                Strings.Format("TriggerIdleDesc", t.IdleMinutes, t.IdleBrightness),
                t.IdleEnabled,
                delegate(bool v) { t.IdleEnabled = v; CommitNow(false); RenderActiveTab(); },
                delegate(TextBlock subtitleTb)
                {
                    StackPanel details = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                    details.Children.Add(BuildLabeledSliderRow(Strings.Get("TriggerMinutes"), t.IdleMinutes, 1, 60, Strings.IsTurkish ? " dk" : " min",
                        delegate(int v)
                        {
                            t.IdleMinutes = v;
                            subtitleTb.Text = Strings.Format("TriggerIdleDesc", t.IdleMinutes, t.IdleBrightness);
                            CommitDebounced(false);
                        }));
                    details.Children.Add(BuildLabeledSliderRow(Strings.Get("TriggerTargetBright"), t.IdleBrightness, 5, 80, "%",
                        delegate(int v)
                        {
                            t.IdleBrightness = v;
                            subtitleTb.Text = Strings.Format("TriggerIdleDesc", t.IdleMinutes, t.IdleBrightness);
                            CommitDebounced(false);
                        }));
                    return details;
                }));

            root.Children.Add(BuildTriggerCard(
                "lock",
                "M3.5,7.5 L12.5,7.5 L12.5,14 L3.5,14 Z M5.2,7.5 L5.2,5 A2.8,2.8 0 0 1 10.8,5 L10.8,7.5",
                Strings.Get("TriggerLock"),
                Strings.Format("TriggerLockDesc", t.LockBrightness),
                t.LockEnabled,
                delegate(bool v) { t.LockEnabled = v; CommitNow(false); RenderActiveTab(); },
                delegate(TextBlock subtitleTb)
                {
                    StackPanel details = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                    details.Children.Add(BuildLabeledSliderRow(Strings.Get("TriggerTargetBright"), t.LockBrightness, 0, 60, "%",
                        delegate(int v)
                        {
                            t.LockBrightness = v;
                            subtitleTb.Text = Strings.Format("TriggerLockDesc", t.LockBrightness);
                            CommitDebounced(false);
                        }));
                    return details;
                }));

            root.Children.Add(BuildTriggerCard(
                "lowbat",
                "M2,5 L12.5,5 L12.5,11.5 L2,11.5 Z M12.5,7 L14,7 L14,9.5 L12.5,9.5 M4.2,7 L4.2,9.5",
                Strings.Get("TriggerLowBattery"),
                Strings.Format("TriggerLowBatteryDesc", t.LowBatteryThreshold, t.LowBatteryBrightness),
                t.LowBatteryEnabled,
                delegate(bool v) { t.LowBatteryEnabled = v; CommitNow(false); RenderActiveTab(); },
                delegate(TextBlock subtitleTb)
                {
                    StackPanel details = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                    details.Children.Add(BuildLabeledSliderRow(Strings.Get("TriggerThreshold"), t.LowBatteryThreshold, 5, 50, "%",
                        delegate(int v)
                        {
                            t.LowBatteryThreshold = v;
                            subtitleTb.Text = Strings.Format("TriggerLowBatteryDesc", t.LowBatteryThreshold, t.LowBatteryBrightness);
                            CommitDebounced(false);
                        }));
                    details.Children.Add(BuildLabeledSliderRow(Strings.Get("TriggerTargetBright"), t.LowBatteryBrightness, 10, 80, "%",
                        delegate(int v)
                        {
                            t.LowBatteryBrightness = v;
                            subtitleTb.Text = Strings.Format("TriggerLowBatteryDesc", t.LowBatteryThreshold, t.LowBatteryBrightness);
                            CommitDebounced(false);
                        }));
                    return details;
                }));

            root.Children.Add(BuildTriggerCard(
                "batpower",
                "M2,5 L12.5,5 L12.5,11.5 L2,11.5 Z M12.5,7 L14,7 L14,9.5 L12.5,9.5 M4,7 L9,7 L9,9.5 L4,9.5",
                Strings.Get("TriggerBatteryPower"),
                Strings.Format("TriggerBatteryPowerDesc", t.BatteryPowerBrightness),
                t.BatteryPowerEnabled,
                delegate(bool v) { t.BatteryPowerEnabled = v; CommitNow(false); RenderActiveTab(); },
                delegate(TextBlock subtitleTb)
                {
                    StackPanel details = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                    details.Children.Add(BuildLabeledSliderRow(Strings.Get("TriggerTargetBright"), t.BatteryPowerBrightness, 10, 90, "%",
                        delegate(int v)
                        {
                            t.BatteryPowerBrightness = v;
                            subtitleTb.Text = Strings.Format("TriggerBatteryPowerDesc", t.BatteryPowerBrightness);
                            CommitDebounced(false);
                        }));
                    return details;
                }));

            root.Children.Add(new TextBlock
            {
                Text = Strings.Get("TriggerFooterNote"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 8, 2, 4)
            });

            return root;
        }

        private Border BuildTriggerCard(
            string key,
            string iconData,
            string title,
            string subtitle,
            bool isEnabled,
            Action<bool> onToggle,
            Func<TextBlock, UIElement> buildDetails)
        {
            Border card = CreateSectionCard();
            StackPanel sp = new StackPanel();

            Grid row = new Grid { Cursor = Cursors.Hand, Background = Brushes.Transparent };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });

            Path icon = new Path
            {
                Data = Geometry.Parse(iconData),
                Stroke = new SolidColorBrush(_pal.TextMuted),
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(icon, 0);
            row.Children.Add(icon);

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textCol.Children.Add(new TextBlock { Text = title, Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 13, FontWeight = FontWeights.Medium });
            TextBlock subtitleTbControl = new TextBlock { Text = subtitle, Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) };
            textCol.Children.Add(subtitleTbControl);
            Grid.SetColumn(textCol, 1);
            row.Children.Add(textCol);

            CheckBox toggle = new CheckBox { Style = (Style)Resources["Win11ToggleSwitch"], IsChecked = isEnabled };
            toggle.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                onToggle(toggle.IsChecked == true);
            };
            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);

            bool expanded = _expandedTriggerKey == key;
            TextBlock chevron = new TextBlock
            {
                Text = expanded ? "⌄" : "›",
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(chevron, 3);
            row.Children.Add(chevron);

            row.MouseLeftButtonUp += delegate
            {
                _expandedTriggerKey = expanded ? "" : key;
                RenderActiveTab();
            };

            sp.Children.Add(row);
            if (expanded && buildDetails != null) sp.Children.Add(buildDetails(subtitleTbControl));

            card.Child = sp;
            return card;
        }

        // =====================================================================
        // TAB 6: HOTKEYS
        // =====================================================================
        private UIElement BuildHotkeysTab()
        {
            StackPanel root = new StackPanel();
            root.Children.Add(CreateTabHeader(
                Strings.Get("NavHotkeys"),
                Strings.Format("HotkeysAddedCount", _draft.Hotkeys.Count)));

            // Top action bar: directly below header and above cards
            Grid topActionRow = new Grid { Margin = new Thickness(0, 0, 0, 12), Height = 34 };
            topActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topActionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            UIElement resetSlot = CreateSplitResetControl(
                _confirmingHotkeyReset,
                delegate
                {
                    _confirmingHotkeyReset = true;
                    RenderActiveTab();
                },
                delegate
                {
                    _confirmingHotkeyReset = false;
                    _expandedHotkeyId = "";
                    SetRecordingHotkey("");
                    _draft.ResetHotkeysToDefaults();
                    CommitNow(false);
                    RenderActiveTab();
                },
                delegate
                {
                    _confirmingHotkeyReset = false;
                    RenderActiveTab();
                });
            Grid.SetColumn(resetSlot, 0);
            topActionRow.Children.Add(resetSlot);

            Button addBtn = new Button
            {
                Content = Strings.Get("AddHotkey"),
                Style = (Style)Resources["PrimaryBlueButton"],
                Height = 34,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 136
            };
            addBtn.Click += delegate
            {
                _confirmingHotkeyReset = false;
                HotkeyBinding created = new HotkeyBinding
                {
                    Enabled = true,
                    InputType = "Key",
                    Ctrl = false,
                    Alt = false,
                    Shift = false,
                    VirtualKey = 0,
                    KeyName = "",
                    Action = "BrightnessUp",
                    Step = 10,
                    TargetDisplay = "__ALL__"
                };
                _draft.Hotkeys.Add(created);
                _expandedHotkeyId = created.Id;
                SetRecordingHotkey("");
                CommitNow(false);
                RenderActiveTab();
            };
            Grid.SetColumn(addBtn, 2);
            topActionRow.Children.Add(addBtn);

            root.Children.Add(topActionRow);

            foreach (HotkeyBinding hk in _draft.Hotkeys) root.Children.Add(BuildHotkeyCard(hk));

            return root;
        }

        private Border BuildHotkeyCard(HotkeyBinding hk)
        {
            Border card = CreateSectionCard();
            StackPanel sp = new StackPanel();
            bool expanded = _expandedHotkeyId == hk.Id;

            Grid row = new Grid { Cursor = Cursors.Hand, Background = Brushes.Transparent };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(32) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });

            Path icon = new Path
            {
                Data = Geometry.Parse(NavIconPaths[SettingsTab.Hotkeys]),
                Stroke = new SolidColorBrush(_pal.TextMuted),
                StrokeThickness = 1.4,
                Width = 18,
                Height = 18,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(icon, 0);
            row.Children.Add(icon);

            string targetLabel = GetDisplayTargetLabel(hk.TargetDisplay);
            string desc;
            if (hk.Action == "CycleModes" || hk.Action == "SwitchDisplay")
            {
                desc = Strings.FormatAction(hk.Action);
            }
            else if (hk.Action == "SetInput")
            {
                string inLabel = ResolveHotkeyInputName(hk.TargetDisplay, hk.InputCode);
                desc = string.Format("{0} · {1} · {2}", Strings.FormatAction(hk.Action), inLabel, targetLabel);
            }
            else if (hk.Action == "ResetLevels" || hk.Action == "CycleInput" || hk.Action == "PreviousInput")
            {
                desc = string.Format("{0} · {1}", Strings.FormatAction(hk.Action), targetLabel);
            }
            else if (hk.Action == "SetBrightnessPercent")
            {
                desc = string.Format("{0} · %{1} · {2}", Strings.FormatAction(hk.Action), Math.Max(0, Math.Min(100, hk.Step)), targetLabel);
            }
            else
            {
                desc = string.Format("{0} · {1}% · {2}", Strings.FormatAction(hk.Action), hk.Step, targetLabel);
            }

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textCol.Children.Add(new TextBlock
            {
                Text = hk.GetShortcutDisplay(),
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontFamily = TarusPalette.MonoFont,
                FontSize = 12.5,
                FontWeight = FontWeights.Medium
            });
            TextBlock descTb = new TextBlock { Text = desc, Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5, Margin = new Thickness(0, 2, 0, 0) };
            textCol.Children.Add(descTb);
            Grid.SetColumn(textCol, 1);
            row.Children.Add(textCol);

            CheckBox toggle = new CheckBox { Style = (Style)Resources["Win11ToggleSwitch"], IsChecked = hk.Enabled };
            toggle.Click += delegate(object s, RoutedEventArgs e)
            {
                e.Handled = true;
                hk.Enabled = toggle.IsChecked == true;
                CommitNow(false);
            };
            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);

            TextBlock chevron = new TextBlock
            {
                Text = expanded ? "⌄" : "›",
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 16,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(chevron, 3);
            row.Children.Add(chevron);

            row.MouseLeftButtonUp += delegate
            {
                _expandedHotkeyId = expanded ? "" : hk.Id;
                RenderActiveTab();
            };
            sp.Children.Add(row);

            if (expanded)
            {
                StackPanel editor = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };

                // Interactive Shortcut Recorder Input Box (click -> "Kayıt başladı...", captures keyboard or mouse wheel, Esc cancels)
                bool isRecording = string.Equals(_recordingHotkeyId, hk.Id, StringComparison.OrdinalIgnoreCase);

                Border recorderBox = new Border
                {
                    Height = 36,
                    CornerRadius = new CornerRadius(6),
                    Background = isRecording
                        ? new SolidColorBrush(Color.FromArgb(38, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B))
                        : new SolidColorBrush(_pal.InputBg),
                    BorderBrush = isRecording
                        ? new SolidColorBrush(_pal.Accent)
                        : new SolidColorBrush(_pal.CardBorder),
                    BorderThickness = new Thickness(isRecording ? 1.8 : 1),
                    Padding = new Thickness(11, 0, 11, 0),
                    Margin = new Thickness(0, 0, 0, 10),
                    Cursor = Cursors.Hand
                };

                Grid recGrid = new Grid();
                recGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                recGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock recMainText = new TextBlock
                {
                    Text = isRecording ? Strings.Get("HotkeyRecording") : hk.GetShortcutDisplay(),
                    Foreground = isRecording
                        ? new SolidColorBrush(_pal.TextWhite)
                        : new SolidColorBrush(_pal.TextWhite),
                    FontFamily = isRecording ? TarusPalette.UiFont : TarusPalette.MonoFont,
                    FontSize = isRecording ? 12 : 12.5,
                    FontWeight = isRecording ? FontWeights.Medium : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(recMainText, 0);
                recGrid.Children.Add(recMainText);

                if (!isRecording)
                {
                    TextBlock hintTb = new TextBlock
                    {
                        Text = Strings.Get("HotkeyClickHint"),
                        Foreground = new SolidColorBrush(_pal.TextMuted),
                        FontSize = 11,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(8, 0, 0, 0)
                    };
                    Grid.SetColumn(hintTb, 1);
                    recGrid.Children.Add(hintTb);
                }

                recorderBox.Child = recGrid;
                recorderBox.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SetRecordingHotkey(isRecording ? "" : hk.Id);
                    RenderActiveTab();
                    Focus();
                };
                editor.Children.Add(recorderBox);

                // Action + Step/Percent + Target row
                bool needsStep = hk.Action != "ResetLevels" && hk.Action != "CycleModes" && hk.Action != "SwitchDisplay" && hk.Action != "CycleInput" && hk.Action != "SetInput" && hk.Action != "PreviousInput";
                bool needsTarget = hk.Action != "CycleModes" && hk.Action != "SwitchDisplay";

                Grid actGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(needsStep ? 8 : 0) });
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(needsStep ? 84 : 0) });
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(needsTarget ? 8 : 0) });
                actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = needsTarget ? new GridLength(1, GridUnitType.Star) : new GridLength(0) });

                string[] actionIds = new string[]
                {
                    "BrightnessUp", "BrightnessDown",
                    "ContrastUp", "ContrastDown",
                    "TempWarmer", "TempCooler",
                    "SetBrightnessPercent", "CycleModes",
                    "SwitchDisplay", "CycleInput", "SetInput", "PreviousInput",
                    "ResetLevels"
                };
                ComboBox actCombo = new ComboBox { Style = (Style)Resources["DarkComboBox"], Height = 30 };
                int selAct = 0;
                for (int i = 0; i < actionIds.Length; i++)
                {
                    actCombo.Items.Add(Strings.FormatAction(actionIds[i]));
                    if (actionIds[i] == hk.Action) selAct = i;
                }
                actCombo.SelectedIndex = selAct;
                actCombo.SelectionChanged += delegate
                {
                    if (actCombo.SelectedIndex >= 0)
                    {
                        string prevAction = hk.Action;
                        hk.Action = actionIds[actCombo.SelectedIndex];
                        if (hk.Action == "SetBrightnessPercent" && prevAction != "SetBrightnessPercent")
                        {
                            if (hk.Step < 0 || hk.Step > 100) hk.Step = 80;
                        }
                        CommitNow(false);
                        RenderActiveTab();
                    }
                };
                Grid.SetColumn(actCombo, 0);
                actGrid.Children.Add(actCombo);

                if (hk.Action == "SetBrightnessPercent")
                {
                    Grid pctWrap = new Grid { Height = 30 };
                    pctWrap.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    pctWrap.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    TextBox pctBox = new TextBox
                    {
                        Style = (Style)Resources["DarkTextBox"],
                        Height = 30,
                        Text = Math.Max(0, Math.Min(100, hk.Step)).ToString(),
                        FontFamily = TarusPalette.MonoFont,
                        TextAlignment = TextAlignment.Center,
                        MaxLength = 3
                    };
                    pctBox.TextChanged += delegate
                    {
                        int parsed;
                        if (int.TryParse((pctBox.Text ?? "").Trim(), out parsed))
                        {
                            hk.Step = Math.Max(0, Math.Min(100, parsed));
                            descTb.Text = string.Format("{0} · %{1} · {2}", Strings.FormatAction(hk.Action), hk.Step, targetLabel);
                            CommitDebounced(false);
                        }
                    };
                    pctBox.LostFocus += delegate
                    {
                        int parsed;
                        if (!int.TryParse((pctBox.Text ?? "").Trim(), out parsed)) parsed = hk.Step;
                        hk.Step = Math.Max(0, Math.Min(100, parsed));
                        pctBox.Text = hk.Step.ToString();
                        CommitNow(false);
                    };
                    Grid.SetColumn(pctBox, 0);
                    pctWrap.Children.Add(pctBox);

                    TextBlock pctSign = new TextBlock
                    {
                        Text = "%",
                        Foreground = new SolidColorBrush(_pal.TextMuted),
                        FontFamily = TarusPalette.MonoFont,
                        FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(5, 0, 0, 0)
                    };
                    Grid.SetColumn(pctSign, 1);
                    pctWrap.Children.Add(pctSign);

                    Grid.SetColumn(pctWrap, 2);
                    actGrid.Children.Add(pctWrap);
                }
                else if (needsStep)
                {
                    int[] steps = new int[] { 5, 10, 15, 20 };
                    ComboBox stepCombo = new ComboBox { Style = (Style)Resources["DarkComboBox"], Height = 30, FontFamily = TarusPalette.MonoFont };
                    int selStep = 1;
                    for (int i = 0; i < steps.Length; i++)
                    {
                        stepCombo.Items.Add(steps[i] + "%");
                        if (steps[i] == hk.Step) selStep = i;
                    }
                    stepCombo.SelectedIndex = selStep;
                    stepCombo.SelectionChanged += delegate
                    {
                        if (stepCombo.SelectedIndex >= 0)
                        {
                            hk.Step = steps[stepCombo.SelectedIndex];
                            CommitNow(false);
                            RenderActiveTab();
                        }
                    };
                    Grid.SetColumn(stepCombo, 2);
                    actGrid.Children.Add(stepCombo);
                }

                if (needsTarget)
                {
                    ComboBox targetCombo = BuildDisplayTargetCombo(hk.TargetDisplay, true, delegate(string val)
                    {
                        hk.TargetDisplay = val;
                        CommitNow(false);
                        RenderActiveTab();
                    });
                    targetCombo.Height = 30;
                    Grid.SetColumn(targetCombo, 4);
                    actGrid.Children.Add(targetCombo);
                }
                editor.Children.Add(actGrid);

                if (hk.Action == "SetInput")
                {
                    List<uint> choiceCodes = GetHotkeyInputChoices(hk.TargetDisplay);
                    ComboBox inputCombo = new ComboBox { Style = (Style)Resources["DarkComboBox"], Height = 30, Margin = new Thickness(0, 0, 0, 10) };
                    int selIn = 0;
                    uint targetCode = hk.InputCode != 0 ? hk.InputCode : 0x11;
                    for (int i = 0; i < choiceCodes.Count; i++)
                    {
                        uint c = choiceCodes[i];
                        inputCombo.Items.Add(ResolveHotkeyInputName(hk.TargetDisplay, c));
                        if (c == targetCode) selIn = i;
                    }
                    inputCombo.SelectedIndex = selIn;
                    inputCombo.SelectionChanged += delegate
                    {
                        if (inputCombo.SelectedIndex >= 0 && inputCombo.SelectedIndex < choiceCodes.Count)
                        {
                            hk.InputCode = choiceCodes[inputCombo.SelectedIndex];
                            CommitNow(false);
                            RenderActiveTab();
                        }
                    };
                    editor.Children.Add(inputCombo);
                }

                Button delBtn = new Button { Content = Strings.Get("Delete"), Style = (Style)Resources["PillChoiceButton"], HorizontalAlignment = HorizontalAlignment.Right };
                delBtn.Click += delegate
                {
                    _draft.Hotkeys.Remove(hk);
                    CommitNow(false);
                    RenderActiveTab();
                };
                editor.Children.Add(delBtn);

                sp.Children.Add(editor);
            }

            card.Child = sp;
            return card;
        }

        // =====================================================================
        // TAB 7: GENERAL (Behavior + Appearance with ALL 9 ozluk Themes)
        // =====================================================================
        private UIElement BuildGeneralTab()
        {
            StackPanel root = new StackPanel();

            Border segBorder = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(_pal.CardBg),
                BorderBrush = new SolidColorBrush(_pal.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 0, 14)
            };
            Grid segGrid = new Grid();
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            segGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button behBtn = CreateSegmentButton(Strings.Get("TabBehavior"), !_generalAppearanceSubTab);
            behBtn.Click += delegate { _generalAppearanceSubTab = false; RenderActiveTab(); };
            Grid.SetColumn(behBtn, 0);
            segGrid.Children.Add(behBtn);

            Button appBtn = CreateSegmentButton(Strings.Get("TabAppearance"), _generalAppearanceSubTab);
            appBtn.Click += delegate { _generalAppearanceSubTab = true; RenderActiveTab(); };
            Grid.SetColumn(appBtn, 1);
            segGrid.Children.Add(appBtn);

            segBorder.Child = segGrid;
            root.Children.Add(segBorder);

            if (!_generalAppearanceSubTab) BuildGeneralBehaviorSection(root);
            else BuildGeneralAppearanceSection(root);

            return root;
        }

        private void BuildGeneralBehaviorSection(StackPanel root)
        {
            Border appCard = CreateSectionCard();
            StackPanel appSp = new StackPanel();
            appSp.Children.Add(CreateGroupTitle(Strings.Get("AppBehaviorTitle"), Strings.Get("AppBehaviorDesc")));

            appSp.Children.Add(CreateInlineToggleRow(Strings.Get("StartWithWindows"), _draft.StartWithWindows, delegate(bool v)
            {
                _draft.StartWithWindows = v;
                CommitNow(false);
            }));

            StackPanel launchRadios = new StackPanel { Margin = new Thickness(18, 2, 0, 10) };
            launchRadios.Children.Add(new TextBlock
            {
                Text = Strings.Get("LaunchBehavior"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 0, 6)
            });

            RadioButton rbTray = new RadioButton
            {
                Content = Strings.Get("StartInTray"),
                Style = (Style)Resources["ModernRadioButton"],
                GroupName = "LaunchBehavior",
                IsChecked = _draft.StartInTray,
                Margin = new Thickness(0, 0, 0, 6)
            };
            rbTray.Click += delegate { _draft.StartInTray = true; CommitNow(false); };

            RadioButton rbWin = new RadioButton
            {
                Content = Strings.Get("ShowWindow"),
                Style = (Style)Resources["ModernRadioButton"],
                GroupName = "LaunchBehavior",
                IsChecked = !_draft.StartInTray
            };
            rbWin.Click += delegate { _draft.StartInTray = false; CommitNow(false); };

            launchRadios.Children.Add(rbTray);
            launchRadios.Children.Add(rbWin);
            appSp.Children.Add(launchRadios);

            appSp.Children.Add(CreateInlineToggleRow(Strings.Get("ShowTrayIcon"), _draft.ShowTrayIcon, delegate(bool v)
            {
                _draft.ShowTrayIcon = v;
                CommitNow(false);
            }));

            CheckBox cbAutoHide = new CheckBox
            {
                Content = Strings.Get("AutoHideFromTray"),
                Style = (Style)Resources["ModernCheckBox"],
                IsChecked = _draft.AutoHideFlyout,
                Margin = new Thickness(18, 2, 0, 8)
            };
            cbAutoHide.Click += delegate { _draft.AutoHideFlyout = cbAutoHide.IsChecked == true; CommitNow(false); };
            appSp.Children.Add(cbAutoHide);

            appSp.Children.Add(CreateInlineToggleRow(Strings.Get("BrieflyShowOnChange"), _draft.BrieflyShowOnLevelChange, delegate(bool v)
            {
                _draft.BrieflyShowOnLevelChange = v;
                CommitNow(false);
            }));
            int scrollStep = (_draft.TrayScrollStep >= 1 && _draft.TrayScrollStep <= 25) ? _draft.TrayScrollStep : 5;
            appSp.Children.Add(BuildLabeledSliderRow(Strings.Get("TrayScrollStepLabel"), scrollStep, 1, 25, "%", delegate(int v)
            {
                _draft.TrayScrollStep = v;
                CommitDebounced(false);
            }));
            appCard.Child = appSp;
            root.Children.Add(appCard);

            Border brightCard = CreateSectionCard();
            StackPanel brightSp = new StackPanel();
            brightSp.Children.Add(CreateGroupTitle(Strings.Get("BrightnessBehaviorTitle"), Strings.Get("BrightnessBehaviorDesc")));
            brightSp.Children.Add(CreateModernCheckRow(Strings.Get("ReapplyOnLaunch"), _draft.ReapplySavedBrightnessOnLaunch, delegate(bool v) { _draft.ReapplySavedBrightnessOnLaunch = v; CommitNow(false); }));
            brightSp.Children.Add(CreateModernCheckRow(Strings.Get("RestoreHwOnExit"), _draft.RestoreHardwareBrightnessOnExit, delegate(bool v) { _draft.RestoreHardwareBrightnessOnExit = v; CommitNow(false); }));
            brightSp.Children.Add(CreateModernCheckRow(Strings.Get("KeepGroupDiff"), _draft.KeepBrightnessDifferencesInGroup, delegate(bool v) { _draft.KeepBrightnessDifferencesInGroup = v; CommitNow(false); }));
            brightSp.Children.Add(CreateModernCheckRow(Strings.Get("ExtraSoftProtect"), _draft.ExtraSoftwareDimmingProtection, delegate(bool v) { _draft.ExtraSoftwareDimmingProtection = v; CommitNow(false); }));
            brightCard.Child = brightSp;
            root.Children.Add(brightCard);

            Border autoCard = CreateSectionCard();
            StackPanel autoSp = new StackPanel();
            autoSp.Children.Add(CreateGroupTitle(Strings.Get("AutomationTitle"), Strings.Get("AutomationDesc")));
            autoSp.Children.Add(CreateInlineToggleRow(Strings.Get("NavSchedules"), _draft.EnableSchedules, delegate(bool v) { _draft.EnableSchedules = v; CommitNow(false); }));
            autoSp.Children.Add(CreateInlineToggleRow(Strings.Get("NavAppRules"), _draft.EnableAppRules, delegate(bool v) { _draft.EnableAppRules = v; CommitNow(false); }));
            autoSp.Children.Add(CreateInlineToggleRow(Strings.Get("NavTriggers"), _draft.EnableTriggers, delegate(bool v) { _draft.EnableTriggers = v; CommitNow(false); }));
            autoSp.Children.Add(CreateInlineToggleRow(Strings.Get("NavHotkeys"), _draft.EnableHotkeys, delegate(bool v) { _draft.EnableHotkeys = v; CommitNow(false); }));
            autoCard.Child = autoSp;
            root.Children.Add(autoCard);

            Border enhCard = CreateSectionCard();
            StackPanel enhSp = new StackPanel();
            enhSp.Children.Add(CreateGroupTitle(Strings.Get("AdvancedTitle"), ""));
            enhSp.Children.Add(CreateModernCheckRow(Strings.Get("UseEnhancedDimming"), _draft.UseEnhancedSoftwareDimming, delegate(bool v) { _draft.UseEnhancedSoftwareDimming = v; CommitNow(false); }));
            enhSp.Children.Add(CreateModernCheckRow(Strings.Get("UseOverlayForTemp"), _draft.UseOverlayForTemperature, delegate(bool v) { _draft.UseOverlayForTemperature = v; CommitNow(true); }));
            enhCard.Child = enhSp;
            root.Children.Add(enhCard);
        }

        private void BuildGeneralAppearanceSection(StackPanel root)
        {
            // Tarus Ecosystem 3-Column Theme Grid (ozluk/tarus-standartlar.md)
            root.Children.Add(CreateGroupTitle(Strings.Get("ThemeLabel"), Strings.Get("ThemeDesc")));

            UniformGrid themeGrid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 2, 0, 14) };
            string currentThemeId = TarusPalette.NormalizeThemeId(_draft.ThemeMode);

            foreach (ThemeDescriptor td in TarusPalette.GetAllThemes())
            {
                ThemeDescriptor captured = td;
                bool active = string.Equals(currentThemeId, captured.Id, StringComparison.OrdinalIgnoreCase);

                Border card = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Background = active
                        ? new SolidColorBrush(Color.FromArgb(30, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B))
                        : new SolidColorBrush(_pal.CardBg),
                    BorderBrush = active
                        ? new SolidColorBrush(_pal.Accent)
                        : new SolidColorBrush(_pal.CardBorder),
                    BorderThickness = new Thickness(active ? 1.5 : 1),
                    Padding = new Thickness(8, 7, 8, 7),
                    Margin = new Thickness(0, 0, 8, 8),
                    Cursor = Cursors.Hand
                };

                Grid g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                // Compact 40x28 split swatch (50% --bg + 50% --card + 14x5 --accent pill)
                Border swatch = new Border
                {
                    Width = 40,
                    Height = 28,
                    CornerRadius = new CornerRadius(5),
                    BorderBrush = new SolidColorBrush(_pal.ControlBorder),
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                Grid swGrid = new Grid();
                swGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                swGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Border bgHalf = new Border { Background = new SolidColorBrush(captured.BgPreview) };
                Grid.SetColumn(bgHalf, 0);
                swGrid.Children.Add(bgHalf);
                Border cardHalf = new Border { Background = new SolidColorBrush(captured.CardPreview) };
                Grid.SetColumn(cardHalf, 1);
                swGrid.Children.Add(cardHalf);
                Border accentPill = new Border
                {
                    Width = 14,
                    Height = 5,
                    CornerRadius = new CornerRadius(2.5),
                    Background = new SolidColorBrush(captured.AccentPreview),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumnSpan(accentPill, 2);
                swGrid.Children.Add(accentPill);
                swatch.Child = swGrid;
                Grid.SetColumn(swatch, 0);
                g.Children.Add(swatch);

                TextBlock nameTb = new TextBlock
                {
                    Text = Strings.Get(captured.NameKey),
                    Foreground = new SolidColorBrush(_pal.TextWhite),
                    FontSize = 12,
                    FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(nameTb, 1);
                g.Children.Add(nameTb);

                if (active)
                {
                    TextBlock chk = new TextBlock
                    {
                        Text = "✓",
                        Foreground = new SolidColorBrush(_pal.Accent),
                        FontSize = 12,
                        FontWeight = FontWeights.Bold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(4, 0, 0, 0)
                    };
                    Grid.SetColumn(chk, 2);
                    g.Children.Add(chk);
                }

                card.Child = g;
                card.MouseLeftButtonUp += delegate
                {
                    _draft.ThemeMode = captured.Id;
                    _draft.AccentColorHex = ""; // Use the selected ozluk theme's authentic accent
                    CommitNow(false);
                    RebuildThemeAndShell(true);
                };

                themeGrid.Children.Add(card);
            }
            root.Children.Add(themeGrid);

            root.Children.Add(CreateContentDivider());

            // Flyout window style selector: Tarus (default) / Windows
            root.Children.Add(CreateGroupTitle(Strings.Get("FlyoutStyleLabel"), Strings.Get("FlyoutStyleDesc")));
            StackPanel flyoutStyleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 14) };
            flyoutStyleRow.Children.Add(CreateChoicePill(Strings.Get("FlyoutStyleTarus"), _draft.FlyoutStyle != "windows", delegate
            {
                _draft.FlyoutStyle = "tarus";
                CommitNow(false);
                RenderActiveTab();
            }));
            flyoutStyleRow.Children.Add(CreateChoicePill(Strings.Get("FlyoutStyleWindows"), _draft.FlyoutStyle == "windows", delegate
            {
                _draft.FlyoutStyle = "windows";
                CommitNow(false);
                RenderActiveTab();
            }));
            root.Children.Add(flyoutStyleRow);

            root.Children.Add(CreateContentDivider());

            // Language selector
            root.Children.Add(CreateGroupTitle(Strings.Get("LanguageLabel"), Strings.Get("LanguageDesc")));
            StackPanel langRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 14) };
            langRow.Children.Add(CreateChoicePill("Türkçe", _draft.Language == "tr", delegate
            {
                _draft.Language = "tr";
                Strings.Current = AppLanguage.Turkish;
                CommitNow(false);
                RefreshNavLocalization();
                RenderActiveTab();
            }));
            langRow.Children.Add(CreateChoicePill("English", _draft.Language == "en", delegate
            {
                _draft.Language = "en";
                Strings.Current = AppLanguage.English;
                CommitNow(false);
                RefreshNavLocalization();
                RenderActiveTab();
            }));
            root.Children.Add(langRow);

            root.Children.Add(CreateContentDivider());

            // Flyout Opacity slider
            int opPct = (int)Math.Round(_draft.FlyoutOpacity * 100.0);
            root.Children.Add(BuildLabeledSliderRow(Strings.Get("FlyoutOpacityLabel"), opPct, 80, 100, "%", delegate(int v)
            {
                _draft.FlyoutOpacity = v / 100.0;
                CommitDebounced(false);
            }));

            root.Children.Add(CreateContentDivider());

            // Accent Color override swatches + "Theme default" pill
            root.Children.Add(CreateGroupTitle(Strings.Get("AccentColorLabel"), ""));
            StackPanel swatchRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 0, 14) };
            Button defAccentBtn = CreateChoicePill(Strings.Get("ThemeAccentDefault"), string.IsNullOrEmpty(_draft.AccentColorHex), delegate
            {
                _draft.AccentColorHex = "";
                CommitNow(false);
                RebuildThemeAndShell(true);
            });
            swatchRow.Children.Add(defAccentBtn);

            string[] colors = new string[] { "#2F6FEB", "#287B52", "#059669", "#EA580C", "#D946EF", "#B45309" };
            foreach (string hex in colors)
            {
                string capturedHex = hex;
                bool selected = string.Equals(_draft.AccentColorHex, capturedHex, StringComparison.OrdinalIgnoreCase);
                Color swColor = (Color)ColorConverter.ConvertFromString(capturedHex);
                Border sw = new Border
                {
                    Width = 26,
                    Height = 26,
                    CornerRadius = new CornerRadius(13),
                    Background = new SolidColorBrush(swColor),
                    BorderBrush = selected ? new SolidColorBrush(_pal.TextWhite) : Brushes.Transparent,
                    BorderThickness = new Thickness(2.2),
                    Margin = new Thickness(0, 0, 8, 0),
                    Cursor = Cursors.Hand
                };
                sw.MouseLeftButtonUp += delegate
                {
                    _draft.AccentColorHex = capturedHex;
                    CommitNow(false);
                    RebuildThemeAndShell(true);
                };
                swatchRow.Children.Add(sw);
            }
            root.Children.Add(swatchRow);

            root.Children.Add(CreateModernCheckRow(Strings.Get("ShowModeBadgeLabel"), _draft.ShowModeBadge, delegate(bool v)
            {
                _draft.ShowModeBadge = v;
                CommitNow(false);
            }));
        }

        // =====================================================================
        // TAB 8: ABOUT
        // =====================================================================
        private UIElement BuildAboutTab()
        {
            StackPanel root = new StackPanel();

            Border heroCard = CreateSectionCard();
            StackPanel hero = new StackPanel { Orientation = Orientation.Horizontal };
            Border logoBox = new Border
            {
                Width = 46,
                Height = 46,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromRgb(30, 58, 138)),
                Margin = new Thickness(0, 0, 14, 0),
                Padding = new Thickness(8)
            };
            Image logo = new Image { Source = IconFactory.CreateWpfIcon(128, false) };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.Fant);
            logoBox.Child = logo;
            hero.Children.Add(logoBox);

            StackPanel heroText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel nameLine = new StackPanel { Orientation = Orientation.Horizontal };
            nameLine.Children.Add(new TextBlock
            {
                Text = "Parla",
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });
            nameLine.Children.Add(new TextBlock
            {
                Text = "  0.2.8",
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontFamily = TarusPalette.MonoFont,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            });
            heroText.Children.Add(nameLine);

            heroText.Children.Add(new TextBlock
            {
                Text = Strings.Get("AboutTagline"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 390,
                Margin = new Thickness(0, 3, 0, 0)
            });
            hero.Children.Add(heroText);
            heroCard.Child = hero;
            root.Children.Add(heroCard);

            Grid metaGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            metaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border licCard = CreateSectionCard();
            licCard.Margin = new Thickness(0);
            StackPanel licSp = new StackPanel();
            licSp.Children.Add(new TextBlock { Text = Strings.Get("AboutLicenseTitle"), Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 12.5, FontWeight = FontWeights.Medium });
            licSp.Children.Add(new TextBlock { Text = Strings.Get("AboutLicenseDesc"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 6) });
            licSp.Children.Add(new TextBlock { Text = Strings.Get("AboutCopyright"), Foreground = new SolidColorBrush(_pal.LinkBlue), FontFamily = TarusPalette.MonoFont, FontSize = 11 });
            licCard.Child = licSp;
            Grid.SetColumn(licCard, 0);
            metaGrid.Children.Add(licCard);

            Border engCard = CreateSectionCard();
            engCard.Margin = new Thickness(0);
            StackPanel engSp = new StackPanel();
            engSp.Children.Add(new TextBlock { Text = Strings.Get("AboutEngineTitle"), Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 12.5, FontWeight = FontWeights.Medium });
            engSp.Children.Add(new TextBlock { Text = Strings.Get("AboutEngineDesc"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 6) });
            engSp.Children.Add(new TextBlock { Text = Strings.Get("AboutPublisher"), Foreground = new SolidColorBrush(_pal.TextSecondary), FontSize = 11 });
            engCard.Child = engSp;
            Grid.SetColumn(engCard, 2);
            metaGrid.Children.Add(engCard);

            root.Children.Add(metaGrid);

            Grid bottomMetaGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            bottomMetaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomMetaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            bottomMetaGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border privCard = CreateSectionCard();
            privCard.Margin = new Thickness(0);
            StackPanel privSp = new StackPanel();
            privSp.Children.Add(new TextBlock { Text = Strings.Get("AboutPrivacyTitle"), Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 12.5, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap });
            privSp.Children.Add(new TextBlock { Text = Strings.Get("AboutPrivacyDesc"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });
            privCard.Child = privSp;
            Grid.SetColumn(privCard, 0);
            bottomMetaGrid.Children.Add(privCard);

            // Tarus Website & Feedback Links Card (same card surface as privCard)
            Border contactCard = CreateSectionCard();
            contactCard.Margin = new Thickness(0);
            StackPanel contactSp = new StackPanel();
            contactSp.Children.Add(new TextBlock { Text = Strings.Get("AboutContactTitle"), Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 12.5, FontWeight = FontWeights.Medium, TextWrapping = TextWrapping.Wrap });
            contactSp.Children.Add(new TextBlock { Text = Strings.Get("AboutContactDesc"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 10) });

            WrapPanel linksRow = new WrapPanel { Orientation = Orientation.Horizontal };

            Button webBtn = new Button
            {
                Content = "tarus.tr",
                Style = (Style)Resources["PillChoiceButton"],
                Foreground = new SolidColorBrush(_pal.LinkBlue),
                FontFamily = TarusPalette.MonoFont,
                Margin = new Thickness(0, 0, 8, 4),
                ToolTip = "https://tarus.tr"
            };
            webBtn.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo("https://tarus.tr") { UseShellExecute = true }); } catch { }
            };

            Button mailBtn = new Button
            {
                Content = "yazilim@tarus.tr",
                Style = (Style)Resources["PillChoiceButton"],
                Foreground = new SolidColorBrush(_pal.LinkBlue),
                FontFamily = TarusPalette.MonoFont,
                Margin = new Thickness(0, 0, 0, 4),
                ToolTip = "mailto:yazilim@tarus.tr"
            };
            mailBtn.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo("mailto:yazilim@tarus.tr") { UseShellExecute = true }); } catch { }
            };

            Button eulaBtn = new Button
            {
                Content = "Kullanım Sözleşmesi",
                Style = (Style)Resources["PillChoiceButton"],
                Foreground = new SolidColorBrush(_pal.LinkBlue),
                Margin = new Thickness(0, 0, 8, 4),
                ToolTip = "https://github.com/tarusatolye/parla/blob/main/KULLANIM-SOZLESMESI.md"
            };
            eulaBtn.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo("https://github.com/tarusatolye/parla/blob/main/KULLANIM-SOZLESMESI.md") { UseShellExecute = true }); } catch { }
            };

            linksRow.Children.Add(webBtn);
            linksRow.Children.Add(mailBtn);
            linksRow.Children.Add(eulaBtn);
            contactSp.Children.Add(linksRow);
            contactCard.Child = contactSp;
            Grid.SetColumn(contactCard, 2);
            bottomMetaGrid.Children.Add(contactCard);

            root.Children.Add(bottomMetaGrid);

            Border infoCard = CreateSectionCard();
            StackPanel infoSp = new StackPanel();
            infoSp.Children.Add(new TextBlock { Text = Strings.Get("AboutConfigPath"), Foreground = new SolidColorBrush(_pal.TextMuted), FontSize = 11.5 });
            infoSp.Children.Add(new TextBlock
            {
                Text = SettingsManager.ConfigJsonPath,
                Foreground = new SolidColorBrush(_pal.TextPrimary),
                FontFamily = TarusPalette.MonoFont,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 10)
            });

            Button openDirBtn = new Button { Content = Strings.Get("OpenConfigFolder"), Style = (Style)Resources["PillChoiceButton"], HorizontalAlignment = HorizontalAlignment.Left };
            openDirBtn.Click += delegate
            {
                try
                {
                    if (!System.IO.Directory.Exists(SettingsManager.SettingsDirectory))
                        System.IO.Directory.CreateDirectory(SettingsManager.SettingsDirectory);
                    Process.Start("explorer.exe", SettingsManager.SettingsDirectory);
                }
                catch { }
            };
            infoSp.Children.Add(openDirBtn);
            infoCard.Child = infoSp;
            root.Children.Add(infoCard);

            return root;
        }

        // =====================================================================
        // SHARED UI HELPERS
        // =====================================================================
        private Button CreateChoicePill(string text, bool selected, Action onClick)
        {
            Button btn = new Button
            {
                Content = text,
                Style = (Style)Resources["PillChoiceButton"],
                MinWidth = 84,
                Margin = new Thickness(0, 0, 8, 0)
            };
            if (selected)
            {
                btn.Background = new SolidColorBrush(_pal.Accent);
                btn.Foreground = Brushes.White;
            }
            btn.Click += delegate { onClick(); };
            return btn;
        }

        private StackPanel CreateTabHeader(string title, string subtitle)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            sp.Children.Add(new TextBlock { Text = title, Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 14.5, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(subtitle))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    Foreground = new SolidColorBrush(_pal.TextMuted),
                    FontSize = 11.8,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            return sp;
        }

        private StackPanel CreateGroupTitle(string title, string subtitle)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 9) };
            sp.Children.Add(new TextBlock { Text = title, Foreground = new SolidColorBrush(_pal.TextWhite), FontSize = 13.5, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(subtitle))
            {
                sp.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    Foreground = new SolidColorBrush(_pal.TextMuted),
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            return sp;
        }

        private Border CreateSectionCard()
        {
            return new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(_pal.CardBg),
                BorderBrush = new SolidColorBrush(_pal.CardBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(13, 11, 13, 11),
                Margin = new Thickness(0, 0, 0, 10)
            };
        }

        private Border CreateContentDivider()
        {
            return new Border
            {
                Height = 1,
                Background = new SolidColorBrush(_pal.Divider),
                Margin = new Thickness(0, 10, 0, 13)
            };
        }

        private Button CreateSegmentButton(string label, bool active)
        {
            Button btn = new Button
            {
                Content = label,
                Height = 29,
                FontSize = 12.5,
                Cursor = Cursors.Hand,
                Foreground = active ? new SolidColorBrush(_pal.TextWhite) : new SolidColorBrush(_pal.TextMuted),
                Background = active ? new SolidColorBrush(_pal.NavSelectedBg) : Brushes.Transparent,
                FontWeight = active ? FontWeights.Medium : FontWeights.Normal,
                BorderThickness = new Thickness(0)
            };
            ControlTemplate tmpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory b = new FrameworkElementFactory(typeof(Border));
            b.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            b.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            b.AppendChild(cp);
            tmpl.VisualTree = b;
            btn.Template = tmpl;
            return btn;
        }

        private Grid CreateInlineToggleRow(string label, bool isChecked, Action<bool> onChanged)
        {
            Grid g = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.Children.Add(new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(_pal.TextPrimary),
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0)
            });

            CheckBox tg = new CheckBox
            {
                Style = (Style)Resources["Win11ToggleSwitch"],
                IsChecked = isChecked,
                VerticalAlignment = VerticalAlignment.Center
            };
            tg.Click += delegate { onChanged(tg.IsChecked == true); };
            Grid.SetColumn(tg, 1);
            g.Children.Add(tg);
            return g;
        }

        private CheckBox CreateModernCheckRow(string label, bool isChecked, Action<bool> onChanged)
        {
            CheckBox cb = new CheckBox
            {
                Content = label,
                Style = (Style)Resources["ModernCheckBox"],
                IsChecked = isChecked,
                Margin = new Thickness(0, 0, 0, 8)
            };
            cb.Click += delegate { onChanged(cb.IsChecked == true); };
            return cb;
        }

        private StackPanel BuildOptionalLevelSlider(
            string label,
            bool enabled,
            int value,
            int min,
            int max,
            int tick,
            bool isTemp,
            Action<bool> onEnabledChanged,
            Action<int> onValueChanged)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };

            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            CheckBox cb = new CheckBox { Content = label, Style = (Style)Resources["ModernCheckBox"], IsChecked = enabled };
            Grid.SetColumn(cb, 0);
            top.Children.Add(cb);

            TextBlock valText = new TextBlock
            {
                Text = !enabled ? Strings.Get("LeaveUnchanged") : (isTemp ? Strings.FormatKelvin(value) : (value + "%")),
                Foreground = new SolidColorBrush(enabled ? _pal.TextPrimary : _pal.TextMuted),
                FontFamily = enabled ? TarusPalette.MonoFont : TarusPalette.UiFont,
                FontSize = 11.8,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(valText, 1);
            top.Children.Add(valText);
            sp.Children.Add(top);

            Slider sl = new Slider
            {
                Style = (Style)Resources[isTemp ? "TempSliderStyle" : "BlueSliderStyle"],
                Minimum = min,
                Maximum = max,
                Value = value,
                IsSnapToTickEnabled = tick > 1,
                TickFrequency = tick,
                IsEnabled = enabled,
                Margin = new Thickness(0, 3, 0, 0)
            };

            cb.Click += delegate
            {
                bool en = cb.IsChecked == true;
                sl.IsEnabled = en;
                int v = (int)Math.Round(sl.Value);
                valText.Text = !en ? Strings.Get("LeaveUnchanged") : (isTemp ? Strings.FormatKelvin(v) : (v + "%"));
                valText.Foreground = new SolidColorBrush(en ? _pal.TextPrimary : _pal.TextMuted);
                valText.FontFamily = en ? TarusPalette.MonoFont : TarusPalette.UiFont;
                onEnabledChanged(en);
            };

            sl.ValueChanged += delegate(object s, RoutedPropertyChangedEventArgs<double> e)
            {
                int v = tick > 1 ? ((int)Math.Round(e.NewValue / tick) * tick) : (int)Math.Round(e.NewValue);
                if (sl.IsEnabled) valText.Text = isTemp ? Strings.FormatKelvin(v) : (v + "%");
                onValueChanged(v);
            };
            sl.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2 && sl.IsEnabled)
                {
                    sl.Value = isTemp ? 6500 : 50;
                    e.Handled = true;
                }
            };

            sp.Children.Add(sl);
            return sp;
        }

        private StackPanel BuildLabeledSliderRow(string label, int value, int min, int max, string suffix, Action<int> onChanged)
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            top.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(_pal.TextPrimary), FontSize = 12 });
            TextBlock valTb = new TextBlock
            {
                Text = value + suffix,
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontFamily = TarusPalette.MonoFont,
                FontSize = 12
            };
            Grid.SetColumn(valTb, 1);
            top.Children.Add(valTb);
            sp.Children.Add(top);

            Slider sl = new Slider { Style = (Style)Resources["BlueSliderStyle"], Minimum = min, Maximum = max, Value = value, Margin = new Thickness(0, 2, 0, 0) };
            sl.ValueChanged += delegate(object s, RoutedPropertyChangedEventArgs<double> e)
            {
                int v = (int)Math.Round(e.NewValue);
                valTb.Text = v + suffix;
                onChanged(v);
            };
            sp.Children.Add(sl);
            return sp;
        }

        private ComboBox BuildDisplayTargetCombo(string currentValue, bool includeSelectedOption, Action<string> onChanged)
        {
            ComboBox cb = new ComboBox { Style = (Style)Resources["DarkComboBox"] };
            List<string> values = new List<string>();

            cb.Items.Add(Strings.Get("AllDisplays"));
            values.Add("__ALL__");

            if (includeSelectedOption)
            {
                cb.Items.Add(Strings.Get("SelectedDisplay"));
                values.Add("__SELECTED__");
            }

            foreach (DisplayDevice d in _displayManager.GetDisplaysSnapshot())
            {
                cb.Items.Add(d.GetDisplayLabel());
                values.Add(d.DeviceName);
            }

            int sel = values.FindIndex(delegate(string v) { return string.Equals(v, currentValue, StringComparison.OrdinalIgnoreCase); });
            cb.SelectedIndex = sel >= 0 ? sel : 0;

            cb.SelectionChanged += delegate
            {
                int idx = cb.SelectedIndex;
                if (idx >= 0 && idx < values.Count) onChanged(values[idx]);
            };
            return cb;
        }

        private string GetDisplayTargetLabel(string target)
        {
            if (string.IsNullOrEmpty(target) || target == "__ALL__") return Strings.Get("AllDisplays");
            if (target == "__SELECTED__") return Strings.Get("SelectedDisplay");
            foreach (DisplayDevice d in _displayManager.GetDisplaysSnapshot())
            {
                if (string.Equals(d.DeviceName, target, StringComparison.OrdinalIgnoreCase))
                    return d.GetDisplayLabel();
            }
            return target;
        }

        private List<uint> GetHotkeyInputChoices(string targetDisplay)
        {
            List<uint> list = new List<uint>();
            foreach (DisplayDevice d in _displayManager.GetDisplaysSnapshot())
            {
                if (string.Equals(d.DeviceName, targetDisplay, StringComparison.OrdinalIgnoreCase) && d.SupportsInputSwitching)
                {
                    foreach (uint c in _displayManager.GetAvailableInputCodes(d))
                    {
                        if (!list.Contains(c)) list.Add(c);
                    }
                    break;
                }
            }
            uint[] std = new uint[] { 0x11, 0x12, 0x13, 0x0F, 0x10, 0x1B, 0x03, 0x01 };
            foreach (uint c in std)
            {
                if (!list.Contains(c)) list.Add(c);
            }
            return list;
        }

        private string ResolveHotkeyInputName(string targetDisplay, uint code)
        {
            uint clean = (code != 0 ? code : 0x11) & 0xFF;
            foreach (DisplayDevice d in _displayManager.GetDisplaysSnapshot())
            {
                if (string.Equals(d.DeviceName, targetDisplay, StringComparison.OrdinalIgnoreCase))
                {
                    return _displayManager.GetInputDisplayName(d, clean);
                }
            }
            return DisplayManager.GetStandardInputName(clean);
        }

        private int CountSchedulesForDisplay(string deviceName)
        {
            int c = 0;
            foreach (ScheduleItem s in _draft.Schedules)
            {
                if (s.Enabled && (s.TargetDisplay == "__ALL__" || string.Equals(s.TargetDisplay, deviceName, StringComparison.OrdinalIgnoreCase)))
                    c++;
            }
            return c;
        }

        private int CountRulesForDisplay(string deviceName)
        {
            int c = 0;
            foreach (AppRuleItem r in _draft.AppRules)
            {
                if (r.Enabled && (r.TargetDisplay == "__ALL__" || string.Equals(r.TargetDisplay, deviceName, StringComparison.OrdinalIgnoreCase)))
                    c++;
            }
            return c;
        }
    }
}
