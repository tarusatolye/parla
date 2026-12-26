using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace DisplayDimmer
{
    internal class DisplayOptionItem
    {
        public bool IsAllDisplays { get; set; }
        public DisplayDevice Device { get; set; }
        public int TotalCount { get; set; }

        public override string ToString()
        {
            if (IsAllDisplays)
            {
                return string.Format("{0} ({1})", Strings.Get("AllDisplays"), TotalCount);
            }
            return Device != null ? Device.GetDisplayLabel() : Strings.Get("NoDisplays");
        }
    }

    internal class MainWindow : Window
    {
        private const int HOTKEY_BASE_ID = 2000;

        private readonly DisplayManager _displayManager;
        private readonly AutomationEngine _automationEngine;
        private readonly GlobalMouseHook _mouseHook;
        private AppSettings _settings;
        private TarusPalette _pal;
        private readonly uint _showInstanceMessage;

        private SettingsWindow _settingsWindow;

        private Forms.NotifyIcon _trayIcon;
        private Forms.ToolStripMenuItem _trayOpenItem;
        private Forms.ToolStripMenuItem _traySettingsItem;
        private Forms.ToolStripMenuItem _trayRefreshItem;
        private Forms.ToolStripMenuItem _trayWindowsDisplayItem;
        private Forms.ToolStripMenuItem _trayResetItem;
        private Forms.ToolStripMenuItem _trayExitItem;

        private HwndSource _hwndSource;
        private readonly Dictionary<int, HotkeyBinding> _registeredHotkeys = new Dictionary<int, HotkeyBinding>();

        private bool _isUpdatingUi = false;
        private bool _isClosingForExit = false;
        private bool _cleanedUp = false;
        private bool _hasBeenPositioned = false;
        private double _anchorRight = 0;
        private double _anchorWorkTop = 0;
        private double _anchorWorkBottom = 0;
        private DateTime _lastDeactivatedUtc = DateTime.MinValue;
        private int _lastGroupBrightness = 80;

        private readonly DispatcherTimer _toastTimer;
        private readonly DispatcherTimer _briefShowTimer;
        private readonly DispatcherTimer _displayChangeDebounce;
        private readonly DispatcherTimer _displayRetryTimer;
        private readonly DispatcherTimer _saveDebounceTimer;
        private readonly DispatcherTimer _liveSyncTimer;
        private int _syncTickCounter;
        private int _pendingTrayBrightDelta;
        private int _pendingTrayTempDelta;
        private int _trayScrollDispatchPending;
        private string _lastTopologySignature = "";
        private int _lastTrayRays = -1;
        private bool _lastTrayLight;
        private System.Windows.Shapes.Path _brightnessSunCore;
        private System.Windows.Shapes.Ellipse _brightnessEclipseDisc;
        private System.Windows.Shapes.Line[] _brightnessSunRays;

        // UI Controls
        private Border _cardBorder;
        private Image _appIconImg;
        private TextBlock _titleText;
        private Border _modeBadgeBorder;
        private TextBlock _modeBadgeText;
        private Button _refreshBtn;
        private Button _minimizeBtn;

        private StackPanel _displayTilesPanel;
        private readonly List<DisplayOptionItem> _displayOptions = new List<DisplayOptionItem>();
        private DisplayOptionItem _selectedDisplayOption;
        private StackPanel _winDisplayRowsPanel;
        private readonly List<WinDisplayRow> _winDisplayRows = new List<WinDisplayRow>();
        private Button _winLinkBtn;
        private bool _winLinkedAll = false;

        private class WinDisplayRow
        {
            public DisplayDevice Device;
            public Slider Slider;
            public TextBlock ValueText;
            public TextBlock NameText;
        }

        private bool IsWindowsFlyout
        {
            get { return _settings != null && string.Equals(_settings.FlyoutStyle, "windows", StringComparison.OrdinalIgnoreCase); }
        }
        private StackPanel _brightnessSection;
        private TextBlock _brightnessLabel;
        private TextBlock _brightnessValueText;
        private Slider _brightnessSlider;
        private StackPanel _contrastSection;
        private TextBlock _contrastLabel;
        private TextBlock _contrastValueText;
        private Slider _contrastSlider;
        private StackPanel _tempSection;
        private TextBlock _tempLabel;
        private TextBlock _tempValueText;
        private Slider _tempSlider;

        private Border _inputSection;
        private TextBlock _inputSectionLabel;
        private StackPanel _inputChipsPanel;

        private StackPanel _presetRowsPanel;
        private Border _presetStripContainer;
        private TextBlock _modesLabel;
        private Button _resetModeBtn;
        private Button _undoResetModeBtn;

        // Undo snapshot for mode reset
        private bool _hasUndoReset = false;
        private string _undoPresetId = "";
        private int _undoBrightness;
        private int _undoContrast;
        private int _undoTemperature;
        private bool _undoApplyBrightness;
        private bool _undoApplyContrast;
        private bool _undoApplyTemperature;

        private Button _settingsBtn;
        private Button _filterBtn;
        private Popup _filterPopup;
        private DateTime _filterPopupClosedUtc = DateTime.MinValue;
        private Border _filterMenuOverlay;
        private Border _toastBar;
        private TextBlock _toastText;
        private OsdPopupWindow _osdPopup;

        public MainWindow(AppSettings settings, uint showInstanceMessage, bool startMinimized)
        {
            _settings = settings;
            _showInstanceMessage = showInstanceMessage;
            _displayManager = new DisplayManager(_settings);
            _automationEngine = new AutomationEngine(_displayManager, _settings);
            _automationEngine.LevelsChangedByAutomation += OnLevelsChangedExternally;
            _mouseHook = new GlobalMouseHook();
            _mouseHook.MouseInputHandler = OnGlobalMouseInput;

            Title = "Parla";
            Width = 376;
            SizeToContent = SizeToContent.Height;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            FontFamily = TarusPalette.UiFont;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(this, TextHintingMode.Fixed);
            Icon = IconFactory.CreateWpfAppIcon(128);

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                if (_toastBar != null) _toastBar.Visibility = Visibility.Collapsed;
            };

            _briefShowTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            _briefShowTimer.Tick += delegate
            {
                _briefShowTimer.Stop();
                if (!IsMouseOver && IsVisible) Hide();
            };

            _displayChangeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _displayChangeDebounce.Tick += delegate
            {
                _displayChangeDebounce.Stop();
                RefreshDisplaysAndReapply(false);
                if (HasPendingExternalDdcProbe())
                {
                    _displayRetryTimer.Stop();
                    _displayRetryTimer.Start();
                }
            };

            _displayRetryTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2200) };
            _displayRetryTimer.Tick += delegate
            {
                _displayRetryTimer.Stop();
                RefreshDisplaysAndReapply(false);
            };

            _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(800) };
            _saveDebounceTimer.Tick += delegate
            {
                _saveDebounceTimer.Stop();
                SettingsManager.Save(_settings);
            };

            _liveSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _liveSyncTimer.Tick += OnLiveSyncTick;
            _liveSyncTimer.Start();

            InitializeTrayIcon();
            _mouseHook.AttachTrayIcon(_trayIcon);
            _mouseHook.Start();
            RebuildUiWithTheme();

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            SizeChanged += delegate { if (IsVisible && _hasBeenPositioned) AnchorToBottomRight(); };
            Deactivated += OnDeactivated;
            Closing += OnWindowClosing;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    Hide();
                    e.Handled = true;
                }
            };
            SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            SystemEvents.PowerModeChanged += OnSystemPowerModeChanged;
            SystemEvents.SessionSwitch += OnSystemSessionSwitch;

            if (startMinimized)
            {
                WindowInteropHelper helper = new WindowInteropHelper(this);
                helper.EnsureHandle();
                RefreshDisplays(false);
                _displayManager.ReapplySavedLevels();
                Hide();
            }
        }

        private void RebuildUiWithTheme()
        {
            _pal = IsWindowsFlyout
                ? TarusPalette.CreateWindowsFlyout()
                : TarusPalette.Create(_settings.ThemeMode, _settings.AccentColorHex);
            Resources.MergedDictionaries.Clear();
            Resources.MergedDictionaries.Add(ThemeResources.CreateResourceDictionary(_pal));

            BuildUi();
            ApplyLocalizedText();
            RebuildInputChips();
            RebuildPresetChips();
            ApplyTrayMenuTheme();
            if (_osdPopup != null)
            {
                _osdPopup.UpdateTheme(_pal, _settings.FlyoutOpacity);
            }
        }

        private void ApplyTrayMenuTheme()
        {
            if (_trayIcon != null && _trayIcon.ContextMenuStrip != null && _pal != null)
            {
                _trayIcon.ContextMenuStrip.Renderer = new TarusTrayMenuRenderer(_pal);
            }
        }

        private void BuildUi()
        {
            bool winMode = IsWindowsFlyout;
            Grid rootGrid = new Grid { Margin = new Thickness(12) };

            byte alpha = (byte)Math.Max(195, Math.Min(255, (int)Math.Round(_settings.FlyoutOpacity * 255.0)));
            Color bg = Color.FromArgb(alpha, _pal.WindowBg.R, _pal.WindowBg.G, _pal.WindowBg.B);
            CornerRadius cardRadius = new CornerRadius(winMode ? 6 : 12);

            // Sibling shadow plate so DropShadowEffect NEVER rasterizes text/controls into a blurry bitmap!
            Border shadowPlate = new Border
            {
                CornerRadius = cardRadius,
                Background = new SolidColorBrush(bg),
                IsHitTestVisible = false,
                Effect = new DropShadowEffect
                {
                    BlurRadius = 18,
                    ShadowDepth = 4,
                    Opacity = _pal.IsLight ? 0.20 : 0.48,
                    Color = Colors.Black
                }
            };

            _cardBorder = new Border
            {
                CornerRadius = cardRadius,
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(_pal.WindowBorder),
                BorderThickness = new Thickness(1),
                Padding = winMode ? new Thickness(18, 16, 18, 16) : new Thickness(16, 14, 16, 16)
            };

            StackPanel cardStack = new StackPanel();

            // Header Bar (draggable)
            Grid headerGrid = new Grid
            {
                Margin = new Thickness(0, 0, 0, winMode ? 14 : 12),
                Background = Brushes.Transparent
            };
            headerGrid.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            if (winMode)
            {
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                _appIconImg = null;
                _modeBadgeBorder = null;
                _modeBadgeText = null;
                _minimizeBtn = null;

                _titleText = new TextBlock
                {
                    Text = Strings.Get("WinFlyoutTitle"),
                    Foreground = new SolidColorBrush(_pal.TextWhite),
                    FontSize = 18,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(_titleText, 0);
                headerGrid.Children.Add(_titleText);

                StackPanel windowBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                _winLinkBtn = null;

                _filterBtn = CreateVectorHeaderButton("M 2.5,3.5 L 13.5,3.5 L 9.5,8.2 L 9.5,12.5 L 6.5,11.2 L 6.5,8.2 Z");
                _filterBtn.Margin = new Thickness(4, 0, 0, 0);
                _filterBtn.ToolTip = Strings.Get("FilterTooltip");
                _filterBtn.Click += delegate { ToggleFilterMenu(); };

                _refreshBtn = CreateVectorHeaderButton("M13,8 A5,5 0 1 1 11.5,4.5 M11.8,2.2 L12,5 L9.2,4.8");
                _refreshBtn.Margin = new Thickness(4, 0, 0, 0);
                _refreshBtn.Click += delegate { RefreshDisplaysAndReapply(true); };

                _settingsBtn = CreateVectorHeaderButton(
                    "M 10.02,5.08 L 10.21,1.86 L 13.79,1.86 L 13.98,5.08 A 7.2,7.2 0 0 1 17,6.82 L 19.89,5.38 L 21.68,8.48 L 18.99,10.26 A 7.2,7.2 0 0 1 18.99,13.74 L 21.68,15.52 L 19.89,18.62 L 17,17.18 A 7.2,7.2 0 0 1 13.98,18.92 L 13.79,22.14 L 10.21,22.14 L 10.02,18.92 A 7.2,7.2 0 0 1 7,17.18 L 4.11,18.62 L 2.32,15.52 L 5.01,13.74 A 7.2,7.2 0 0 1 5.01,10.26 L 2.32,8.48 L 4.11,5.38 L 7,6.82 A 7.2,7.2 0 0 1 10.02,5.08 Z M 15.2,12 A 3.2,3.2 0 1 0 8.8,12 A 3.2,3.2 0 1 0 15.2,12");
                System.Windows.Shapes.Path gearPath = _settingsBtn.Content as System.Windows.Shapes.Path;
                if (gearPath != null)
                {
                    gearPath.Width = 15;
                    gearPath.Height = 15;
                    gearPath.StrokeThickness = 1.35;
                    gearPath.SnapsToDevicePixels = false;
                }
                _settingsBtn.Margin = new Thickness(4, 0, 0, 0);
                _settingsBtn.ToolTip = Strings.Get("Settings");
                _settingsBtn.Click += delegate { OpenSettingsWindow(); };

                windowBtns.Children.Add(_filterBtn);
                windowBtns.Children.Add(_refreshBtn);
                windowBtns.Children.Add(_settingsBtn);
                Grid.SetColumn(windowBtns, 1);
                headerGrid.Children.Add(windowBtns);
            }
            else
            {
                _winLinkBtn = null;
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                _appIconImg = new Image
                {
                    Source = IconFactory.CreateWpfIcon(128, _pal.IsLight),
                    Width = 21,
                    Height = 21,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 9, 0)
                };
                RenderOptions.SetBitmapScalingMode(_appIconImg, BitmapScalingMode.Fant);
                Grid.SetColumn(_appIconImg, 0);
                headerGrid.Children.Add(_appIconImg);

                StackPanel titleArea = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                _titleText = new TextBlock
                {
                    Text = "Parla",
                    Foreground = new SolidColorBrush(_pal.TextWhite),
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                titleArea.Children.Add(_titleText);

                _modeBadgeBorder = new Border
                {
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(Color.FromArgb(40, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(90, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B)),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(5, 1, 5, 1),
                    Margin = new Thickness(8, 1, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                _modeBadgeText = new TextBlock
                {
                    Text = "DDC/CI",
                    Foreground = new SolidColorBrush(_pal.LinkBlue),
                    FontFamily = TarusPalette.MonoFont,
                    FontSize = 10,
                    FontWeight = FontWeights.Medium
                };
                _modeBadgeBorder.Child = _modeBadgeText;
                titleArea.Children.Add(_modeBadgeBorder);
                Grid.SetColumn(titleArea, 1);
                headerGrid.Children.Add(titleArea);

                StackPanel windowBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

                // Clean, crisp minimal 6-tooth outlined gear icon (clear & uncluttered at 13.5px)
                _settingsBtn = CreateVectorHeaderButton(
                    "M 10.02,5.08 L 10.21,1.86 L 13.79,1.86 L 13.98,5.08 A 7.2,7.2 0 0 1 17,6.82 L 19.89,5.38 L 21.68,8.48 L 18.99,10.26 A 7.2,7.2 0 0 1 18.99,13.74 L 21.68,15.52 L 19.89,18.62 L 17,17.18 A 7.2,7.2 0 0 1 13.98,18.92 L 13.79,22.14 L 10.21,22.14 L 10.02,18.92 A 7.2,7.2 0 0 1 7,17.18 L 4.11,18.62 L 2.32,15.52 L 5.01,13.74 A 7.2,7.2 0 0 1 5.01,10.26 L 2.32,8.48 L 4.11,5.38 L 7,6.82 A 7.2,7.2 0 0 1 10.02,5.08 Z M 15.2,12 A 3.2,3.2 0 1 0 8.8,12 A 3.2,3.2 0 1 0 15.2,12");
                System.Windows.Shapes.Path gearPath = _settingsBtn.Content as System.Windows.Shapes.Path;
                if (gearPath != null)
                {
                    gearPath.Width = 13.5;
                    gearPath.Height = 13.5;
                    gearPath.StrokeThickness = 1.35;
                    gearPath.SnapsToDevicePixels = false;
                }
                _settingsBtn.ToolTip = Strings.Get("Settings");
                _settingsBtn.Click += delegate { OpenSettingsWindow(); };

                // Filter button: between Settings (left) and Refresh Displays (right)
                _filterBtn = CreateVectorHeaderButton("M 2.5,3.5 L 13.5,3.5 L 9.5,8.2 L 9.5,12.5 L 6.5,11.2 L 6.5,8.2 Z");
                _filterBtn.Margin = new Thickness(2, 0, 0, 0);
                _filterBtn.ToolTip = Strings.Get("FilterTooltip");
                _filterBtn.Click += delegate { ToggleFilterMenu(); };

                _refreshBtn = CreateVectorHeaderButton("M13,8 A5,5 0 1 1 11.5,4.5 M11.8,2.2 L12,5 L9.2,4.8");
                _refreshBtn.Margin = new Thickness(2, 0, 0, 0);
                _refreshBtn.Click += delegate { RefreshDisplaysAndReapply(true); };

                _minimizeBtn = CreateVectorHeaderButton("M3,8 L13,8");
                _minimizeBtn.Margin = new Thickness(2, 0, 0, 0);
                _minimizeBtn.Click += delegate { CloseFilterMenu(); Hide(); };

                windowBtns.Children.Add(_settingsBtn);
                windowBtns.Children.Add(_filterBtn);
                windowBtns.Children.Add(_refreshBtn);
                windowBtns.Children.Add(_minimizeBtn);
                Grid.SetColumn(windowBtns, 2);
                headerGrid.Children.Add(windowBtns);
            }
            cardStack.Children.Add(headerGrid);

            // Windows-style per-display rows container
            _winDisplayRowsPanel = new StackPanel
            {
                Margin = new Thickness(0, 0, 0, 4),
                Visibility = winMode ? Visibility.Visible : Visibility.Collapsed
            };
            cardStack.Children.Add(_winDisplayRowsPanel);

            // Display Tiles Container (replaces dropdown listbox with sleek selectable boxes + All box)
            _displayTilesPanel = new StackPanel
            {
                Margin = new Thickness(0, 0, 0, 14),
                Visibility = winMode ? Visibility.Collapsed : Visibility.Visible
            };
            cardStack.Children.Add(_displayTilesPanel);

            // Brightness section
            _brightnessSection = new StackPanel();
            _brightnessSection.Children.Add(CreateBrightnessSliderHeader(out _brightnessLabel, out _brightnessValueText, delegate { _brightnessSlider.Value = 50; }));
            _brightnessSlider = new Slider
            {
                Style = (Style)Resources["BlueSliderStyle"],
                Minimum = 0,
                Maximum = 100,
                Value = 80,
                SmallChange = 1,
                LargeChange = 10,
                Margin = new Thickness(0, 4, 0, 12)
            };
            _brightnessSlider.ValueChanged += OnBrightnessSliderChanged;
            AttachSliderMouseHelpers(_brightnessSlider, 5, 50);
            _brightnessSection.Children.Add(_brightnessSlider);
            cardStack.Children.Add(_brightnessSection);

            // Contrast section
            _contrastSection = new StackPanel();
            _contrastSection.Children.Add(CreateSliderHeader(out _contrastLabel, out _contrastValueText, delegate { _contrastSlider.Value = 50; }));
            _contrastSlider = new Slider
            {
                Style = (Style)Resources[winMode ? "WinSliderStyle" : "BlueSliderStyle"],
                Minimum = 0,
                Maximum = 100,
                Value = 50,
                SmallChange = 1,
                LargeChange = 10,
                Margin = new Thickness(0, 4, 0, 12)
            };
            _contrastSlider.ValueChanged += OnContrastSliderChanged;
            AttachSliderMouseHelpers(_contrastSlider, 5, 50);
            _contrastSection.Children.Add(_contrastSlider);
            cardStack.Children.Add(_contrastSection);

            // Temperature section (2700..10300 so 6500 K Neutral sits at exact 50% center)
            _tempSection = new StackPanel();
            _tempSection.Children.Add(CreateSliderHeader(out _tempLabel, out _tempValueText, delegate { _tempSlider.Value = 6500; }));
            _tempSlider = new Slider
            {
                Style = (Style)Resources["TempSliderStyle"],
                Minimum = 2700,
                Maximum = 10300,
                Value = 6500,
                SmallChange = 100,
                LargeChange = 500,
                IsSnapToTickEnabled = true,
                TickFrequency = 100,
                Margin = new Thickness(0, 4, 0, 14)
            };
            _tempSlider.ValueChanged += OnTempSliderChanged;
            AttachSliderMouseHelpers(_tempSlider, 200, 6500);
            _tempSection.Children.Add(_tempSlider);
            cardStack.Children.Add(_tempSection);

            // Input Source switcher section (DDC/CI VCP 0x60)
            _inputSection = new Border
            {
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            StackPanel inputWrap = new StackPanel();
            _inputSectionLabel = new TextBlock
            {
                Text = Strings.Get("InputSourceLabel"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Margin = new Thickness(0, 0, 0, 6)
            };
            inputWrap.Children.Add(_inputSectionLabel);
            _inputChipsPanel = new StackPanel();
            inputWrap.Children.Add(_inputChipsPanel);
            _inputSection.Child = inputWrap;
            cardStack.Children.Add(_inputSection);

            // Modes section right below Temperature: header row (Modlar + Sıfırla + Geri al + Ayarlar çarkı) + Flush-aligned mode rows
            _presetStripContainer = new Border
            {
                Margin = new Thickness(0, 0, 0, 0)
            };
            StackPanel modesStack = new StackPanel();

            Grid modesHeader = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            modesHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            modesHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _modesLabel = new TextBlock
            {
                Text = Strings.Get("ModesLabel"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_modesLabel, 0);
            modesHeader.Children.Add(_modesLabel);

            StackPanel modeActionBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            // Reset to baseline icon (|<-)
            _resetModeBtn = CreateVectorHeaderButton("M2.5,3 L2.5,13 M13.5,8 L5.5,8 M8.5,4.8 L5.3,8 L8.5,11.2");
            _resetModeBtn.Width = 24;
            _resetModeBtn.Height = 24;
            _resetModeBtn.ToolTip = Strings.Get("ResetModeTooltip");
            _resetModeBtn.Click += delegate { ResetSelectedMode(); };

            // Classic curved U-turn Undo arrow for Undo Reset
            _undoResetModeBtn = CreateVectorHeaderButton("M6,3.5 L2.8,6.7 L6,9.9 M3.2,6.7 L9.8,6.7 A3.3,3.3 0 0 1 9.8,13.3 L6.5,13.3");
            _undoResetModeBtn.Width = 24;
            _undoResetModeBtn.Height = 24;
            _undoResetModeBtn.Margin = new Thickness(3, 0, 0, 0);
            _undoResetModeBtn.ToolTip = Strings.Get("UndoResetModeTooltip");
            _undoResetModeBtn.Click += delegate { UndoResetSelectedMode(); };

            modeActionBtns.Children.Add(_resetModeBtn);
            modeActionBtns.Children.Add(_undoResetModeBtn);
            Grid.SetColumn(modeActionBtns, 1);
            modesHeader.Children.Add(modeActionBtns);

            modesStack.Children.Add(modesHeader);

            _presetRowsPanel = new StackPanel();
            modesStack.Children.Add(_presetRowsPanel);

            _presetStripContainer.Child = modesStack;
            cardStack.Children.Add(_presetStripContainer);
            UpdateUndoButtonState();

            // Toast Bar rendered as a non-layout-shifting floating pill overlay inside card (never resizes window!)
            _toastBar = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(242, _pal.HeaderBg.R, _pal.HeaderBg.G, _pal.HeaderBg.B)),
                BorderBrush = new SolidColorBrush(_pal.Accent),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(12, 6, 12, 6),
                Margin = new Thickness(0, 0, 0, 8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _toastText = new TextBlock
            {
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            _toastBar.Child = _toastText;

            _filterMenuOverlay = new Border
            {
                CornerRadius = new CornerRadius(winMode ? 6 : 9),
                Background = new SolidColorBrush(_pal.WindowBg),
                BorderBrush = new SolidColorBrush(_pal.ControlBorder),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                MinWidth = 178,
                Margin = new Thickness(6),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 3,
                    Opacity = 0.45
                }
            };
            _filterMenuOverlay.Resources = Resources;

            if (_filterPopup != null)
            {
                _filterPopup.IsOpen = false;
            }
            _filterPopup = new Popup
            {
                AllowsTransparency = true,
                StaysOpen = false,
                Focusable = false,
                PlacementTarget = _filterBtn,
                Placement = PlacementMode.Custom,
                Child = _filterMenuOverlay,
                CustomPopupPlacementCallback = delegate(Size popupSize, Size targetSize, Point offset)
                {
                    double x = targetSize.Width - popupSize.Width + 6;
                    double y = targetSize.Height - 2;
                    return new CustomPopupPlacement[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Horizontal) };
                }
            };
            _filterPopup.Closed += delegate { _filterPopupClosedUtc = DateTime.UtcNow; };

            Grid cardContentHost = new Grid();
            cardContentHost.Children.Add(cardStack);
            cardContentHost.Children.Add(_toastBar);
            cardContentHost.Children.Add(_filterPopup);

            _cardBorder.Child = cardContentHost;
            Grid animatedHost = new Grid();
            animatedHost.Children.Add(shadowPlate);
            animatedHost.Children.Add(_cardBorder);
            rootGrid.Children.Add(animatedHost);
            Content = rootGrid;
        }

        private Button CreateVectorHeaderButton(string pathData)
        {
            Path icon = new Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = new SolidColorBrush(_pal.TextMuted),
                StrokeThickness = 1.45,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 11.5,
                Height = 11.5,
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

        private Grid CreateBrightnessSliderHeader(out TextBlock leftLabel, out TextBlock rightValue, Action onDoubleClick)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };

            Canvas sunCanvas = new Canvas
            {
                Width = 18,
                Height = 16,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            // Parla true eclipse-sun crescent + moon disc + 5 rays
            _brightnessSunCore = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 7.8,4.6 A 3.4,3.4 0 1 0 7.8,11.4 A 4.6,4.6 0 0 1 7.8,4.6 Z"),
                StrokeThickness = 0.6
            };
            sunCanvas.Children.Add(_brightnessSunCore);

            _brightnessEclipseDisc = new System.Windows.Shapes.Ellipse
            {
                Width = 8.2,
                Height = 8.2,
                StrokeThickness = 1.2
            };
            Canvas.SetLeft(_brightnessEclipseDisc, 8.6);
            Canvas.SetTop(_brightnessEclipseDisc, 3.9);
            sunCanvas.Children.Add(_brightnessEclipseDisc);

            _brightnessSunRays = new System.Windows.Shapes.Line[5];
            double[] rayAngles = new double[] { -90.0, -135.0, 180.0, 135.0, 90.0 };
            for (int i = 0; i < 5; i++)
            {
                double rad = rayAngles[i] * Math.PI / 180.0;
                double cos = Math.Cos(rad);
                double sin = Math.Sin(rad);
                System.Windows.Shapes.Line ray = new System.Windows.Shapes.Line
                {
                    X1 = 7.2 + cos * 4.5,
                    Y1 = 8.0 + sin * 4.5,
                    X2 = 7.2 + cos * 6.7,
                    Y2 = 8.0 + sin * 6.7,
                    StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                _brightnessSunRays[i] = ray;
                sunCanvas.Children.Add(ray);
            }
            leftRow.Children.Add(sunCanvas);

            leftLabel = new TextBlock
            {
                Foreground = new SolidColorBrush(_pal.TextPrimary),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            leftRow.Children.Add(leftLabel);
            Grid.SetColumn(leftRow, 0);
            g.Children.Add(leftRow);

            // Tarus monospace numeric readout
            rightValue = new TextBlock
            {
                Foreground = new SolidColorBrush(_pal.TextSecondary),
                FontFamily = TarusPalette.MonoFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(rightValue, 1);
            g.Children.Add(rightValue);

            if (onDoubleClick != null)
            {
                g.Background = Brushes.Transparent;
                g.Cursor = Cursors.Hand;
                g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    if (e.ClickCount == 2) onDoubleClick();
                };
            }

            return g;
        }

        private Grid CreateSliderHeader(out TextBlock leftLabel, out TextBlock rightValue, Action onDoubleClick)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            leftLabel = new TextBlock
            {
                Foreground = new SolidColorBrush(_pal.TextPrimary),
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(leftLabel, 0);
            g.Children.Add(leftLabel);

            // Tarus monospace numeric readout
            rightValue = new TextBlock
            {
                Foreground = new SolidColorBrush(_pal.TextSecondary),
                FontFamily = TarusPalette.MonoFont,
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(rightValue, 1);
            g.Children.Add(rightValue);

            if (onDoubleClick != null)
            {
                g.Background = Brushes.Transparent;
                g.Cursor = Cursors.Hand;
                g.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
                {
                    if (e.ClickCount == 2) onDoubleClick();
                };
            }
            return g;
        }

        public void OpenSettingsWindow()
        {
            if (_settingsWindow != null)
            {
                if (_settingsWindow.WindowState == WindowState.Minimized)
                {
                    _settingsWindow.WindowState = WindowState.Normal;
                }
                _settingsWindow.Activate();
                return;
            }

            _settingsWindow = new SettingsWindow(
                _displayManager,
                _settings,
                OnSettingsApplied,
                OnPresetAppliedFromSettings,
                delegate { RefreshDisplaysAndReapply(true); },
                SelectAllDisplaysGroup,
                OnHotkeyRecordingStateChanged);

            _settingsWindow.Closed += delegate
            {
                _settingsWindow = null;
                RegisterAppHotkeys();
            };
            if (_settings.AutoHideFlyout && IsVisible)
            {
                Hide();
            }
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        private void SelectAllDisplaysGroup()
        {
            foreach (DisplayOptionItem opt in _displayOptions)
            {
                if (opt != null && opt.IsAllDisplays)
                {
                    SelectDisplayOption(opt);
                    ShowAndActivateFlyout(false);
                    break;
                }
            }
        }

        private void OnSettingsApplied(AppSettings updated, bool refreshDisplays)
        {
            bool visualChanged =
                !string.Equals(_settings.ThemeMode, updated.ThemeMode, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(_settings.AccentColorHex, updated.AccentColorHex, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(_settings.Language, updated.Language, StringComparison.OrdinalIgnoreCase) ||
                Math.Abs(_settings.FlyoutOpacity - updated.FlyoutOpacity) > 0.001 ||
                _settings.ShowModeBadge != updated.ShowModeBadge ||
                !string.Equals(_settings.FlyoutStyle, updated.FlyoutStyle, StringComparison.OrdinalIgnoreCase);

            _settings = updated;
            Strings.Current = _settings.Language == "en" ? AppLanguage.English : AppLanguage.Turkish;
            _displayManager.UpdateSettings(_settings);
            _automationEngine.UpdateSettings(_settings);

            if (_trayIcon != null) _trayIcon.Visible = _settings.ShowTrayIcon;

            if (visualChanged)
            {
                RebuildUiWithTheme();
                if (refreshDisplays)
                {
                    RefreshDisplays(false);
                }
                else
                {
                    SyncDisplayOptionsFromSnapshot(_displayManager.GetDisplaysSnapshot());
                    SyncSlidersFromSelection();
                }
            }
            else
            {
                RebuildPresetChips();
                RebuildInputChips();
                if (IsWindowsFlyout) RebuildWinDisplayRows();
                if (refreshDisplays)
                {
                    RefreshDisplays(false);
                }
            }

            RegisterAppHotkeys();
        }

        private void OnPresetAppliedFromSettings(PresetItem preset)
        {
            if (preset == null) return;
            _displayManager.ApplyPreset(preset, GetCurrentlySelectedDevice());
            SyncSlidersFromSelection();
            ShowToast(Strings.Format("StatusPresetApplied", preset.Name));
        }

        private PresetItem GetActivePreset()
        {
            if (_settings == null || _settings.Presets == null || string.IsNullOrEmpty(_settings.ActivePresetId))
                return null;
            foreach (PresetItem p in _settings.Presets)
            {
                if (string.Equals(p.Id, _settings.ActivePresetId, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        private void UpdateUndoButtonState()
        {
            if (_undoResetModeBtn == null) return;
            _undoResetModeBtn.IsEnabled = _hasUndoReset;
            _undoResetModeBtn.Opacity = _hasUndoReset ? 1.0 : 0.35;
        }

        private void ResetSelectedMode()
        {
            PresetItem active = GetActivePreset();
            if (active == null)
            {
                ResetSelectedLevels();
                return;
            }

            // Capture snapshot so Undo Reset can restore exact pre-reset levels
            _undoPresetId = active.Id;
            _undoBrightness = active.Brightness;
            _undoContrast = active.Contrast;
            _undoTemperature = active.Temperature;
            _undoApplyBrightness = active.ApplyBrightness;
            _undoApplyContrast = active.ApplyContrast;
            _undoApplyTemperature = active.ApplyTemperature;
            _hasUndoReset = true;
            UpdateUndoButtonState();

            active.ResetToDefaults();
            _displayManager.ApplyPreset(active, GetCurrentlySelectedDevice());
            SyncSlidersFromSelection();
            ScheduleSettingsSave();
            ShowToast(Strings.Format("StatusModeReset", active.Name));
        }

        private void UndoResetSelectedMode()
        {
            if (!_hasUndoReset || string.IsNullOrEmpty(_undoPresetId)) return;

            PresetItem target = null;
            foreach (PresetItem p in _settings.Presets)
            {
                if (string.Equals(p.Id, _undoPresetId, StringComparison.OrdinalIgnoreCase))
                {
                    target = p;
                    break;
                }
            }

            _hasUndoReset = false;
            UpdateUndoButtonState();
            if (target == null) return;

            target.Brightness = _undoBrightness;
            target.Contrast = _undoContrast;
            target.Temperature = _undoTemperature;
            target.ApplyBrightness = _undoApplyBrightness;
            target.ApplyContrast = _undoApplyContrast;
            target.ApplyTemperature = _undoApplyTemperature;

            _settings.ActivePresetId = target.Id;
            _displayManager.ApplyPreset(target, GetCurrentlySelectedDevice());
            SyncSlidersFromSelection();
            RebuildPresetChips();
            ScheduleSettingsSave();
            ShowToast(Strings.Format("StatusModeUndo", target.Name));
        }

        private void RebuildPresetChips()
        {
            if (_presetRowsPanel == null || _presetStripContainer == null) return;
            _presetRowsPanel.Children.Clear();

            if (!_settings.ShowPresetsInMainWindow || _settings.Presets == null || _settings.Presets.Count == 0)
            {
                _presetStripContainer.Visibility = Visibility.Collapsed;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
                return;
            }
            _presetStripContainer.Visibility = Visibility.Visible;

            // If active preset was deleted, fall back to "Özel" or first remaining preset (or clear)
            if (GetActivePreset() == null)
            {
                _settings.ActivePresetId = "";
                foreach (PresetItem p in _settings.Presets)
                {
                    if (string.Equals(p.BuiltInKey, "custom", StringComparison.OrdinalIgnoreCase))
                    {
                        _settings.ActivePresetId = p.Id;
                        break;
                    }
                }
                if (string.IsNullOrEmpty(_settings.ActivePresetId) && _settings.Presets.Count > 0)
                {
                    _settings.ActivePresetId = _settings.Presets[0].Id;
                }
            }

            // Chunk presets into full-width flush-aligned rows of up to 4 buttons (exact left-to-right alignment!)
            const int maxPerRow = 4;
            int total = _settings.Presets.Count;
            for (int rowStart = 0; rowStart < total; rowStart += maxPerRow)
            {
                int count = Math.Min(maxPerRow, total - rowStart);
                Grid rowGrid = new Grid
                {
                    Margin = new Thickness(0, rowStart == 0 ? 0 : 6, 0, 0)
                };

                for (int i = 0; i < count; i++)
                {
                    PresetItem captured = _settings.Presets[rowStart + i];
                    if (i > 0)
                    {
                        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                    }

                    // Proportional star weight based on label length so all 4 labels fit cleanly & span 100% flush right
                    int weight = Math.Max(6, (captured.Name ?? "").Length + 4);
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(weight, GridUnitType.Star) });

                    bool isSelected = string.Equals(_settings.ActivePresetId, captured.Id, StringComparison.OrdinalIgnoreCase);

                    Button chip = new Button
                    {
                        Content = captured.Name,
                        Style = (Style)Resources["PillChoiceButton"],
                        Height = 27,
                        Padding = new Thickness(4, 0, 4, 0),
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    if (isSelected)
                    {
                        chip.Background = new SolidColorBrush(_pal.Accent);
                        chip.Foreground = Brushes.White;
                        chip.FontWeight = FontWeights.Medium;
                    }
                    chip.Click += delegate
                    {
                        _settings.ActivePresetId = captured.Id;
                        _displayManager.ApplyPreset(captured, GetCurrentlySelectedDevice());
                        SyncSlidersFromSelection();
                        RebuildPresetChips();
                        ScheduleSettingsSave();
                        ShowToast(Strings.Format("StatusPresetApplied", captured.Name));
                    };

                    Grid.SetColumn(chip, i * 2);
                    rowGrid.Children.Add(chip);
                }

                _presetRowsPanel.Children.Add(rowGrid);
            }

            _presetStripContainer.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
        }

        private void ApplyLocalizedText()
        {
            _titleText.Text = IsWindowsFlyout ? Strings.Get("WinFlyoutTitle") : Strings.Get("AppTitle");
            if (_refreshBtn != null) _refreshBtn.ToolTip = Strings.Get("RefreshTooltip");
            if (_minimizeBtn != null) _minimizeBtn.ToolTip = Strings.Get("MinimizeTooltip");
            if (_winLinkBtn != null) _winLinkBtn.ToolTip = Strings.Get("WinLinkTooltip");

            _brightnessLabel.Text = Strings.Get("Brightness");
            _contrastLabel.Text = Strings.Get("Contrast");
            _tempLabel.Text = Strings.Get("Temperature");
            if (_inputSectionLabel != null) _inputSectionLabel.Text = Strings.Get("InputSourceLabel");
            if (_modesLabel != null) _modesLabel.Text = Strings.Get("ModesLabel");
            if (_resetModeBtn != null) _resetModeBtn.ToolTip = Strings.Get("ResetModeTooltip");
            if (_undoResetModeBtn != null) _undoResetModeBtn.ToolTip = Strings.Get("UndoResetModeTooltip");
            if (_settingsBtn != null) _settingsBtn.ToolTip = Strings.Get("Settings");
            if (_filterBtn != null) _filterBtn.ToolTip = Strings.Get("FilterTooltip");
            ApplyFlyoutSectionVisibility();

            UpdateSliderValueTexts();
            UpdateModeBadge();
            if (_displayOptions.Count > 0) RebuildDisplayTiles();

            if (_trayOpenItem != null) _trayOpenItem.Text = Strings.Get("TrayOpen");
            if (_traySettingsItem != null) _traySettingsItem.Text = Strings.Get("TraySettings");
            if (_trayRefreshItem != null) _trayRefreshItem.Text = Strings.Get("TrayRefresh");
            if (_trayWindowsDisplayItem != null) _trayWindowsDisplayItem.Text = Strings.Get("TrayWindowsDisplay");
            if (_trayResetItem != null) _trayResetItem.Text = Strings.Get("TrayReset");
            if (_trayExitItem != null) _trayExitItem.Text = Strings.Get("TrayExit");
        }

        private DisplayDevice GetCurrentlySelectedDevice()
        {
            return _selectedDisplayOption != null ? _selectedDisplayOption.Device : null;
        }

        // --- Display Management ---
        private string ComputeTopologySignature(List<DisplayDevice> devices)
        {
            if (devices == null || devices.Count == 0) return "";
            List<string> parts = new List<string>();
            foreach (DisplayDevice d in devices)
            {
                if (d != null && d.IsEnabled)
                {
                    parts.Add((d.DeviceName ?? "") + ":" + d.ControlMode);
                }
            }
            parts.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join("|", parts.ToArray());
        }

        private void RefreshDisplaysAndReapply(bool showToast)
        {
            string prevSig = _lastTopologySignature;
            RefreshDisplays(false);
            string newSig = ComputeTopologySignature(_displayManager != null ? _displayManager.GetEnabledDisplaysSnapshot() : null);
            _lastTopologySignature = newSig;
            // Only force-reapply saved levels when monitor topology actually changed (connect/disconnect/wake),
            // not on transient WM_DISPLAYCHANGE events from video playback or toast notifications.
            if (!string.Equals(prevSig, newSig, StringComparison.Ordinal))
            {
                _displayManager.ReapplySavedLevels(true);
            }
            SyncSlidersFromSelection();
        }

        private void RefreshDisplays(bool showToast)
        {
            List<DisplayDevice> devices = _displayManager.RefreshDisplays();
            _lastTopologySignature = ComputeTopologySignature(devices);
            SyncDisplayOptionsFromSnapshot(devices);
            if (showToast) ShowToast(Strings.Get("StatusUpdated"));
        }

        private void SyncDisplayOptionsFromSnapshot(List<DisplayDevice> devices)
        {
            List<DisplayDevice> enabled = new List<DisplayDevice>();
            if (devices != null)
            {
                foreach (DisplayDevice d in devices)
                {
                    if (d.IsEnabled) enabled.Add(d);
                }
            }

            _isUpdatingUi = true;
            try
            {
                string preferredDevice = _settings.LastSelectedDevice;
                if (_selectedDisplayOption != null)
                {
                    preferredDevice = _selectedDisplayOption.IsAllDisplays
                        ? "__ALL__"
                        : (_selectedDisplayOption.Device != null ? _selectedDisplayOption.Device.DeviceName : preferredDevice);
                }

                _displayOptions.Clear();

                if (enabled.Count == 0)
                {
                    DisplayOptionItem noneItem = new DisplayOptionItem { IsAllDisplays = false, Device = null };
                    _displayOptions.Add(noneItem);
                    _selectedDisplayOption = noneItem;
                    SetSlidersEnabled(false);
                    RebuildDisplayTiles();
                    return;
                }

                SetSlidersEnabled(true);

                int targetIndex = 0;
                for (int i = 0; i < enabled.Count; i++)
                {
                    _displayOptions.Add(new DisplayOptionItem
                    {
                        IsAllDisplays = false,
                        Device = enabled[i],
                        TotalCount = enabled.Count
                    });

                    if (!string.IsNullOrEmpty(preferredDevice) &&
                        string.Equals(enabled[i].DeviceName, preferredDevice, StringComparison.OrdinalIgnoreCase))
                    {
                        targetIndex = i;
                    }
                    else if (string.IsNullOrEmpty(preferredDevice) && !enabled[i].IsInternal)
                    {
                        targetIndex = i;
                    }
                }

                // Include the "Tümü" (All displays) box tile only when multiple displays are enabled
                if (enabled.Count > 1)
                {
                    DisplayOptionItem allItem = new DisplayOptionItem
                    {
                        IsAllDisplays = true,
                        Device = null,
                        TotalCount = enabled.Count
                    };
                    _displayOptions.Add(allItem);
                    if (preferredDevice == "__ALL__") targetIndex = _displayOptions.Count - 1;
                }

                _selectedDisplayOption = _displayOptions[targetIndex];
                RebuildDisplayTiles();
            }
            finally
            {
                _isUpdatingUi = false;
            }

            SyncSlidersFromSelection();
        }

        private void RebuildDisplayTiles()
        {
            if (IsWindowsFlyout)
            {
                RebuildWinDisplayRows();
                return;
            }
            if (_displayTilesPanel == null) return;
            _displayTilesPanel.Children.Clear();

            const int cols = 2;
            int total = _displayOptions.Count;
            for (int rowStart = 0; rowStart < total; rowStart += cols)
            {
                int count = Math.Min(cols, total - rowStart);
                Grid rowGrid = new Grid
                {
                    Margin = new Thickness(0, rowStart == 0 ? 0 : 6, 0, 0)
                };

                for (int i = 0; i < count; i++)
                {
                    if (i > 0) rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                    DisplayOptionItem opt = _displayOptions[rowStart + i];
                    bool isSelected = ReferenceEquals(opt, _selectedDisplayOption);
                    UIElement tile = CreateDisplayTile(opt, isSelected);
                    Grid.SetColumn(tile, i * 2);
                    rowGrid.Children.Add(tile);
                }

                _displayTilesPanel.Children.Add(rowGrid);
            }

            RebuildInputChips();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
        }

        private void UpdateWinLinkButtonState()
        {
            if (_winLinkBtn == null) return;
            int enabledCount = 0;
            foreach (DisplayOptionItem opt in _displayOptions)
            {
                if (!opt.IsAllDisplays && opt.Device != null) enabledCount++;
            }
            bool canLink = enabledCount > 1;
            _winLinkBtn.IsEnabled = canLink;
            _winLinkBtn.Opacity = canLink ? 1.0 : 0.35;

            bool active = canLink && _winLinkedAll;
            System.Windows.Shapes.Path icon = _winLinkBtn.Content as System.Windows.Shapes.Path;
            if (icon != null)
            {
                icon.Stroke = new SolidColorBrush(active ? _pal.Accent : _pal.TextMuted);
            }
            _winLinkBtn.Background = active
                ? new SolidColorBrush(Color.FromArgb(35, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B))
                : Brushes.Transparent;
        }

        private void RebuildWinDisplayRows()
        {
            if (_winDisplayRowsPanel == null) return;
            _winDisplayRowsPanel.Children.Clear();
            _winDisplayRows.Clear();

            List<DisplayDevice> devices = new List<DisplayDevice>();
            foreach (DisplayOptionItem opt in _displayOptions)
            {
                if (!opt.IsAllDisplays && opt.Device != null)
                {
                    devices.Add(opt.Device);
                }
            }

            UpdateWinLinkButtonState();

            if (devices.Count == 0)
            {
                _winDisplayRowsPanel.Children.Add(new TextBlock
                {
                    Text = Strings.Get("NoDisplays"),
                    Foreground = new SolidColorBrush(_pal.TextMuted),
                    FontSize = 12.5,
                    Margin = new Thickness(0, 4, 0, 8)
                });
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
                return;
            }

            for (int i = 0; i < devices.Count; i++)
            {
                DisplayDevice dev = devices[i];
                bool isLast = (i == devices.Count - 1);
                bool isSelected = _selectedDisplayOption != null && ReferenceEquals(_selectedDisplayOption.Device, dev);

                StackPanel rowPanel = new StackPanel
                {
                    Margin = new Thickness(0, 0, 0, isLast ? 8 : 14)
                };

                // Top sub-row: monitor icon + monitor name
                StackPanel headerRow = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 0, 0, 5),
                    Cursor = Cursors.Hand,
                    Background = Brushes.Transparent
                };

                System.Windows.Shapes.Path monIcon = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M2,3 L14,3 L14,11 L2,11 Z M6,11 L6,13.5 M10,11 L10,13.5 M4.5,13.5 L11.5,13.5"),
                    Stroke = new SolidColorBrush(isSelected && devices.Count > 1 && !_winLinkedAll ? _pal.Accent : _pal.TextPrimary),
                    StrokeThickness = 1.35,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    StrokeLineJoin = PenLineJoin.Round,
                    Width = 15,
                    Height = 15,
                    Stretch = Stretch.Uniform,
                    VerticalAlignment = VerticalAlignment.Center
                };

                string displayName = !string.IsNullOrEmpty(dev.CustomName)
                    ? dev.CustomName
                    : (!string.IsNullOrEmpty(dev.FriendlyName)
                        ? dev.FriendlyName
                        : string.Format("{0} {1}", Strings.Get("DisplayPrefix"), dev.DisplayNumber));

                TextBlock nameText = new TextBlock
                {
                    Text = displayName,
                    Foreground = new SolidColorBrush(_pal.TextPrimary),
                    FontSize = 13,
                    FontWeight = isSelected && devices.Count > 1 && !_winLinkedAll ? FontWeights.SemiBold : FontWeights.Normal,
                    Margin = new Thickness(9, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };

                headerRow.Children.Add(monIcon);
                headerRow.Children.Add(nameText);
                DisplayDevice capturedDev = dev;
                headerRow.MouseLeftButtonUp += delegate
                {
                    foreach (DisplayOptionItem opt in _displayOptions)
                    {
                        if (!opt.IsAllDisplays && ReferenceEquals(opt.Device, capturedDev))
                        {
                            SelectDisplayOption(opt);
                            break;
                        }
                    }
                };
                rowPanel.Children.Add(headerRow);

                // Bottom sub-row: thin slider track with pill thumb + large value number on the right
                Grid sliderRow = new Grid();
                sliderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                sliderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                Slider slider = new Slider
                {
                    Style = (Style)Resources["WinSliderStyle"],
                    Minimum = 0,
                    Maximum = 100,
                    Value = dev.Brightness,
                    SmallChange = 1,
                    LargeChange = 10,
                    VerticalAlignment = VerticalAlignment.Center
                };
                AttachSliderMouseHelpers(slider, 5, 50);

                TextBlock valText = new TextBlock
                {
                    Text = dev.Brightness.ToString(),
                    Foreground = new SolidColorBrush(_pal.TextWhite),
                    FontSize = 21,
                    FontWeight = FontWeights.Normal,
                    MinWidth = 38,
                    TextAlignment = TextAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12, 0, 0, 0)
                };

                slider.ValueChanged += delegate(object sender, RoutedPropertyChangedEventArgs<double> e)
                {
                    if (_isUpdatingUi) return;
                    int newVal = (int)Math.Round(e.NewValue);
                    valText.Text = newVal.ToString();
                    OnWinDisplaySliderChanged(capturedDev, newVal);
                };

                Grid.SetColumn(slider, 0);
                Grid.SetColumn(valText, 1);
                sliderRow.Children.Add(slider);
                sliderRow.Children.Add(valText);
                rowPanel.Children.Add(sliderRow);

                if (dev.SupportsInputSwitching && _settings != null && _settings.ShowInputsInMainWindow)
                {
                    WrapPanel winInputs = CreateInputChipsWrap(dev, true);
                    if (winInputs != null)
                    {
                        winInputs.Margin = new Thickness(0, 5, 0, 0);
                        rowPanel.Children.Add(winInputs);
                    }
                }

                _winDisplayRows.Add(new WinDisplayRow
                {
                    Device = dev,
                    Slider = slider,
                    ValueText = valText,
                    NameText = nameText
                });
                _winDisplayRowsPanel.Children.Add(rowPanel);
            }

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
        }

        private void OnWinDisplaySliderChanged(DisplayDevice sourceDevice, int newVal)
        {
            if (sourceDevice == null) return;

            if (_winLinkedAll && _winDisplayRows.Count > 1)
            {
                int delta = newVal - sourceDevice.Brightness;
                _displayManager.SetBrightness(sourceDevice, newVal);
                _isUpdatingUi = true;
                try
                {
                    foreach (WinDisplayRow row in _winDisplayRows)
                    {
                        if (row.Device != null && !ReferenceEquals(row.Device, sourceDevice))
                        {
                            int target = _settings.KeepBrightnessDifferencesInGroup
                                ? Math.Max(0, Math.Min(100, row.Device.Brightness + delta))
                                : newVal;
                            _displayManager.SetBrightness(row.Device, target);
                            row.Slider.Value = target;
                            row.ValueText.Text = target.ToString();
                        }
                    }
                    if (_brightnessSlider != null) _brightnessSlider.Value = newVal;
                }
                finally
                {
                    _isUpdatingUi = false;
                }
            }
            else
            {
                _displayManager.SetBrightness(sourceDevice, newVal);
                if (_selectedDisplayOption != null && ReferenceEquals(_selectedDisplayOption.Device, sourceDevice) && _brightnessSlider != null)
                {
                    _isUpdatingUi = true;
                    try { _brightnessSlider.Value = newVal; }
                    finally { _isUpdatingUi = false; }
                }
            }

            UpdateDynamicBrightnessIcons(newVal);
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Brightness = newVal;
                activeMode.ApplyBrightness = true;
            }
            ScheduleSettingsSave();
        }

        private Border CreateDisplayTile(DisplayOptionItem opt, bool isSelected)
        {
            string title;
            string subtitle;
            string iconPath;

            if (opt.IsAllDisplays)
            {
                title = Strings.Get("BadgeAll");
                subtitle = Strings.Format("DisplayCountShort", opt.TotalCount);
                iconPath = "M8,2 L14.5,5.5 L8,9 L1.5,5.5 Z M1.5,8.5 L8,12 L14.5,8.5";
            }
            else if (opt.Device != null)
            {
                if (!string.IsNullOrEmpty(opt.Device.CustomName))
                {
                    title = opt.Device.CustomName;
                    subtitle = opt.Device.GetModeBadge();
                }
                else
                {
                    title = string.Format("{0} {1}", Strings.Get("DisplayPrefix"), opt.Device.DisplayNumber);
                    string model = string.IsNullOrEmpty(opt.Device.FriendlyName)
                        ? (opt.Device.IsInternal ? Strings.Get("InternalDisplay") : Strings.Get("ExternalDisplay"))
                        : opt.Device.FriendlyName;
                    subtitle = model;
                }
                iconPath = "M2,3 L14,3 L14,11 L2,11 Z M6,11 L6,13.5 M10,11 L10,13.5 M4.5,13.5 L11.5,13.5";
            }
            else
            {
                title = Strings.Get("NoDisplays");
                subtitle = "";
                iconPath = "M2,3 L14,3 L14,11 L2,11 Z M6,11 L6,13.5 M10,11 L10,13.5 M4.5,13.5 L11.5,13.5";
            }

            Border tile = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = isSelected
                    ? new SolidColorBrush(Color.FromArgb(32, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B))
                    : new SolidColorBrush(_pal.CardBg),
                BorderBrush = isSelected
                    ? new SolidColorBrush(_pal.Accent)
                    : new SolidColorBrush(_pal.CardBorder),
                BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                Padding = new Thickness(9, 7, 9, 7),
                Cursor = Cursors.Hand
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(iconPath),
                Stroke = new SolidColorBrush(isSelected ? _pal.Accent : _pal.TextMuted),
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(icon, 0);
            g.Children.Add(icon);

            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textCol.Children.Add(new TextBlock
            {
                Text = title,
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontSize = 12,
                FontWeight = isSelected ? FontWeights.SemiBold : FontWeights.Medium,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (!string.IsNullOrEmpty(subtitle))
            {
                textCol.Children.Add(new TextBlock
                {
                    Text = subtitle,
                    Foreground = new SolidColorBrush(_pal.TextMuted),
                    FontSize = 10.5,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 1, 0, 0)
                });
            }
            Grid.SetColumn(textCol, 1);
            g.Children.Add(textCol);

            tile.Child = g;

            tile.MouseEnter += delegate
            {
                if (!ReferenceEquals(opt, _selectedDisplayOption))
                {
                    tile.Background = new SolidColorBrush(_pal.NavHoverBg);
                    tile.BorderBrush = new SolidColorBrush(_pal.ControlBorder);
                }
            };
            tile.MouseLeave += delegate
            {
                if (!ReferenceEquals(opt, _selectedDisplayOption))
                {
                    tile.Background = new SolidColorBrush(_pal.CardBg);
                    tile.BorderBrush = new SolidColorBrush(_pal.CardBorder);
                }
            };
            tile.MouseLeftButtonUp += delegate
            {
                SelectDisplayOption(opt);
            };

            return tile;
        }

        private void SelectDisplayOption(DisplayOptionItem opt)
        {
            if (opt == null) return;
            _selectedDisplayOption = opt;
            _settings.LastSelectedDevice = opt.IsAllDisplays ? "__ALL__" : (opt.Device != null ? opt.Device.DeviceName : "");
            RebuildDisplayTiles();
            RebuildInputChips();
            ScheduleSettingsSave();
            SyncSlidersFromSelection();
        }

        private WrapPanel CreateInputChipsWrap(DisplayDevice dev, bool compact)
        {
            if (dev == null || !dev.SupportsInputSwitching) return null;
            List<uint> codes = _displayManager.GetAvailableInputCodes(dev);
            if (codes.Count == 0) return null;

            WrapPanel wrap = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (uint code in codes)
            {
                uint capturedCode = code;
                DisplayDevice capturedDev = dev;
                bool isCurrent = dev.CurrentInputCode == capturedCode;
                string label = _displayManager.GetInputDisplayName(dev, capturedCode);

                Border chip = new Border
                {
                    CornerRadius = new CornerRadius(IsWindowsFlyout ? 4 : 7),
                    Padding = compact ? new Thickness(7, 2, 7, 2) : new Thickness(9, 4, 9, 4),
                    Margin = new Thickness(0, 0, 5, 4),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                    Background = isCurrent
                        ? new SolidColorBrush(_pal.Accent)
                        : new SolidColorBrush(_pal.ControlBg),
                    BorderBrush = isCurrent
                        ? new SolidColorBrush(_pal.Accent)
                        : new SolidColorBrush(_pal.ControlBorder)
                };
                TextBlock tb = new TextBlock
                {
                    Text = label,
                    Foreground = new SolidColorBrush(isCurrent ? Colors.White : _pal.TextPrimary),
                    FontSize = compact ? 10.5 : 11,
                    FontWeight = isCurrent ? FontWeights.SemiBold : FontWeights.Normal
                };
                chip.Child = tb;
                chip.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SwitchMonitorInput(capturedDev, capturedCode, false);
                };
                wrap.Children.Add(chip);
            }
            return wrap;
        }

        private void RebuildInputChips()
        {
            if (_inputSection == null || _inputChipsPanel == null) return;
            _inputChipsPanel.Children.Clear();

            if (IsWindowsFlyout || _settings == null || !_settings.ShowInputsInMainWindow)
            {
                _inputSection.Visibility = Visibility.Collapsed;
                return;
            }

            List<DisplayDevice> inputDevs = new List<DisplayDevice>();
            if (_selectedDisplayOption != null && !_selectedDisplayOption.IsAllDisplays && _selectedDisplayOption.Device != null)
            {
                if (_selectedDisplayOption.Device.SupportsInputSwitching)
                {
                    inputDevs.Add(_selectedDisplayOption.Device);
                }
            }
            else
            {
                foreach (DisplayDevice d in _displayManager.GetDisplaysSnapshot())
                {
                    if (d.IsEnabled && d.SupportsInputSwitching) inputDevs.Add(d);
                }
            }

            if (inputDevs.Count == 0)
            {
                _inputSection.Visibility = Visibility.Collapsed;
                return;
            }

            for (int i = 0; i < inputDevs.Count; i++)
            {
                DisplayDevice dev = inputDevs[i];
                if (inputDevs.Count > 1)
                {
                    _inputChipsPanel.Children.Add(new TextBlock
                    {
                        Text = dev.GetDisplayLabel(),
                        Foreground = new SolidColorBrush(_pal.TextMuted),
                        FontSize = 10.5,
                        Margin = new Thickness(0, i == 0 ? 0 : 4, 0, 3)
                    });
                }
                WrapPanel wrap = CreateInputChipsWrap(dev, false);
                if (wrap != null) _inputChipsPanel.Children.Add(wrap);
            }

            _inputSection.Visibility = Visibility.Visible;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
        }

        private void SwitchMonitorInput(DisplayDevice dev, uint inputCode, bool fromHotkey)
        {
            if (dev == null) return;
            _displayManager.SetInputSource(dev, inputCode);
            RebuildInputChips();
            if (IsWindowsFlyout) RebuildWinDisplayRows();
            ScheduleSettingsSave();

            string inputName = _displayManager.GetInputDisplayName(dev, inputCode);
            string devLabel = !string.IsNullOrEmpty(dev.CustomName) ? dev.CustomName : (!string.IsNullOrEmpty(dev.FriendlyName) ? dev.FriendlyName : dev.GetDisplayLabel());
            if (!fromHotkey)
            {
                ShowToast(string.Format("{0} · {1}", inputName, devLabel));
            }
            else if (!IsVisible && _settings != null && _settings.BrieflyShowOnLevelChange)
            {
                ShowOsdPopup(OsdMetricKind.Input, Strings.Get("InputChangedOsd"), "", inputName, devLabel, 1.0);
            }
        }

        private void SetSlidersEnabled(bool enabled)
        {
            _brightnessSlider.IsEnabled = enabled;
            _contrastSlider.IsEnabled = enabled;
            _tempSlider.IsEnabled = enabled;
            if (_resetModeBtn != null) _resetModeBtn.IsEnabled = enabled;
            foreach (WinDisplayRow row in _winDisplayRows)
            {
                if (row.Slider != null) row.Slider.IsEnabled = enabled;
            }
        }

        private void SyncSlidersFromSelection()
        {
            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel == null) return;

            _isUpdatingUi = true;
            try
            {
                if (sel.IsAllDisplays)
                {
                    List<DisplayDevice> list = _displayManager.GetEnabledDisplaysSnapshot();
                    if (list.Count > 0)
                    {
                        int sumB = 0, sumC = 0, sumT = 0;
                        foreach (DisplayDevice d in list)
                        {
                            sumB += d.Brightness;
                            sumC += d.Contrast;
                            sumT += d.Temperature;
                        }
                        int avgB = (int)Math.Round((double)sumB / list.Count);
                        _lastGroupBrightness = avgB;
                        _brightnessSlider.Value = avgB;
                        _contrastSlider.Value = Math.Round((double)sumC / list.Count);
                        _tempSlider.Value = Math.Round((double)sumT / list.Count / 100.0) * 100.0;
                    }
                }
                else if (sel.Device != null)
                {
                    _brightnessSlider.Value = sel.Device.Brightness;
                    _contrastSlider.Value = sel.Device.Contrast;
                    _tempSlider.Value = sel.Device.Temperature;
                }

                foreach (WinDisplayRow row in _winDisplayRows)
                {
                    if (row.Device != null)
                    {
                        row.Slider.Value = row.Device.Brightness;
                        row.ValueText.Text = row.Device.Brightness.ToString();
                    }
                }
            }
            finally
            {
                _isUpdatingUi = false;
            }

            UpdateSliderValueTexts();
            UpdateModeBadge();
        }

        private void UpdateSliderValueTexts()
        {
            if (_brightnessValueText == null) return;
            int bright = (int)Math.Round(_brightnessSlider.Value);
            _brightnessValueText.Text = string.Format("{0}%", bright);
            _contrastValueText.Text = Strings.FormatContrast((int)Math.Round(_contrastSlider.Value));
            _tempValueText.Text = Strings.FormatKelvin((int)Math.Round(_tempSlider.Value));
            UpdateDynamicBrightnessIcons(bright);
        }

        private void UpdateDynamicBrightnessIcons(int brightPercent)
        {
            int rays = IconFactory.GetBrightnessRayCount(brightPercent);

            if (_brightnessSunCore != null && _brightnessEclipseDisc != null && _brightnessSunRays != null && _pal != null)
            {
                Color activeColor = rays == 0 ? _pal.TextMuted : _pal.Accent;
                Color dimColor = _pal.TextMuted;
                _brightnessSunCore.Stroke = new SolidColorBrush(activeColor);
                _brightnessSunCore.Fill = rays == 0
                    ? Brushes.Transparent
                    : new SolidColorBrush(activeColor);
                _brightnessEclipseDisc.Stroke = new SolidColorBrush(activeColor);
                _brightnessEclipseDisc.Fill = rays == 0
                    ? Brushes.Transparent
                    : new SolidColorBrush(activeColor);

                for (int i = 0; i < _brightnessSunRays.Length; i++)
                {
                    if (_brightnessSunRays[i] == null) continue;
                    bool on = i < rays;
                    _brightnessSunRays[i].Stroke = new SolidColorBrush(on ? activeColor : dimColor);
                    _brightnessSunRays[i].Opacity = on ? 1.0 : 0.16;
                }
            }

            if (_trayIcon != null)
            {
                bool light = IconFactory.IsLightTaskbar();
                if (rays != _lastTrayRays || light != _lastTrayLight)
                {
                    _lastTrayRays = rays;
                    _lastTrayLight = light;
                    _trayIcon.Icon = IconFactory.GetCachedBrightnessTrayIcon(brightPercent);
                }
            }
        }

        public void RefreshExternalChangesNow()
        {
            if (_displayManager == null) return;
            _displayManager.SyncExternalBrightnessChanges();
            if (Mouse.LeftButton != MouseButtonState.Pressed)
            {
                SyncSlidersFromSelection();
            }
        }

        private void OnLiveSyncTick(object sender, EventArgs e)
        {
            if (_displayManager == null) return;
            _syncTickCounter++;
            if (!IsVisible && (_syncTickCounter % 4) != 0) return;

            if ((_syncTickCounter % 12) == 0)
            {
                _displayManager.EnsureVisualAdjustmentsIntact();
            }
            bool changed = _displayManager.SyncExternalBrightnessChanges();
            if (changed)
            {
                if (IsVisible && Mouse.LeftButton != MouseButtonState.Pressed)
                {
                    SyncSlidersFromSelection();
                }
                else
                {
                    int pct = GetCurrentTrayBrightnessPercent();
                    UpdateDynamicBrightnessIcons(pct);
                }
            }
            else if (IsVisible && IconFactory.IsLightTaskbar() != _lastTrayLight)
            {
                UpdateDynamicBrightnessIcons(GetCurrentTrayBrightnessPercent());
            }
        }

        private int GetCurrentTrayBrightnessPercent()
        {
            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel != null)
            {
                if (sel.IsAllDisplays)
                {
                    List<DisplayDevice> enabled = _displayManager.GetEnabledDisplaysSnapshot();
                    if (enabled.Count > 0)
                    {
                        int sum = 0;
                        foreach (DisplayDevice d in enabled) sum += d.Brightness;
                        return (int)Math.Round((double)sum / enabled.Count);
                    }
                }
                else if (sel.Device != null)
                {
                    return sel.Device.Brightness;
                }
            }
            return _brightnessSlider != null ? (int)Math.Round(_brightnessSlider.Value) : 80;
        }

        private void UpdateModeBadge()
        {
            if (_modeBadgeText == null) return;
            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel == null || !_settings.ShowModeBadge)
            {
                _modeBadgeBorder.Visibility = Visibility.Collapsed;
                return;
            }

            _modeBadgeBorder.Visibility = Visibility.Visible;
            if (sel.IsAllDisplays)
            {
                _modeBadgeText.Text = Strings.Get("BadgeAll");
                _modeBadgeBorder.ToolTip = Strings.Get("AllDisplays");
                _modeBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B));
                _modeBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(90, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B));
                _modeBadgeText.Foreground = new SolidColorBrush(_pal.LinkBlue);
            }
            else if (sel.Device != null)
            {
                _modeBadgeText.Text = sel.Device.GetModeBadge();
                _modeBadgeBorder.ToolTip = sel.Device.GetModeDescription();
                if (sel.Device.ControlMode == DisplayControlMode.Software)
                {
                    _modeBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, 217, 133, 59));
                    _modeBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(95, 217, 133, 59));
                    _modeBadgeText.Foreground = new SolidColorBrush(Color.FromRgb(217, 133, 59));
                }
                else
                {
                    _modeBadgeBorder.Background = new SolidColorBrush(Color.FromArgb(40, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B));
                    _modeBadgeBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(90, _pal.Accent.R, _pal.Accent.G, _pal.Accent.B));
                    _modeBadgeText.Foreground = new SolidColorBrush(_pal.LinkBlue);
                }
            }
        }

        // --- Slider Handlers ---
        private void OnBrightnessSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingUi) return;
            int val = (int)Math.Round(e.NewValue);
            UpdateSliderValueTexts();

            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel == null) return;

            if (sel.IsAllDisplays)
            {
                int delta = val - _lastGroupBrightness;
                _lastGroupBrightness = val;
                foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
                {
                    int target = _settings.KeepBrightnessDifferencesInGroup
                        ? Math.Max(0, Math.Min(100, d.Brightness + delta))
                        : val;
                    _displayManager.SetBrightness(d, target);
                }
            }
            else if (sel.Device != null)
            {
                _displayManager.SetBrightness(sel.Device, val);
            }
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Brightness = val;
                activeMode.ApplyBrightness = true;
            }
            ScheduleSettingsSave();
        }

        private void OnContrastSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingUi) return;
            int val = (int)Math.Round(e.NewValue);
            UpdateSliderValueTexts();

            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel == null) return;

            if (sel.IsAllDisplays)
            {
                foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
                    _displayManager.SetContrast(d, val);
            }
            else if (sel.Device != null)
            {
                _displayManager.SetContrast(sel.Device, val);
            }
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Contrast = val;
                activeMode.ApplyContrast = true;
            }
            ScheduleSettingsSave();
        }

        private void OnTempSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_isUpdatingUi) return;
            int kelvin = (int)Math.Round(e.NewValue / 100.0) * 100;
            if (Math.Abs(kelvin - 6500) <= 100) kelvin = 6500;

            _tempValueText.Text = Strings.FormatKelvin(kelvin);

            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel == null) return;

            if (sel.IsAllDisplays)
            {
                foreach (DisplayDevice d in _displayManager.GetEnabledDisplaysSnapshot())
                    _displayManager.SetTemperature(d, kelvin);
            }
            else if (sel.Device != null)
            {
                _displayManager.SetTemperature(sel.Device, kelvin);
            }
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Temperature = kelvin;
                activeMode.ApplyTemperature = true;
            }
            ScheduleSettingsSave();
        }

        private static void AdjustSliderByWheel(Slider slider, double delta)
        {
            slider.Value = Math.Max(slider.Minimum, Math.Min(slider.Maximum, slider.Value + delta));
        }

        private static void AttachSliderMouseHelpers(Slider slider, double wheelStep, double doubleClickResetValue)
        {
            slider.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                AdjustSliderByWheel(slider, e.Delta > 0 ? wheelStep : -wheelStep);
                e.Handled = true;
            };
            slider.PreviewMouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2)
                {
                    slider.Value = doubleClickResetValue;
                    e.Handled = true;
                }
            };
        }

        private void ScheduleSettingsSave()
        {
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void ResetSelectedLevels()
        {
            DisplayOptionItem sel = _selectedDisplayOption;
            if (sel == null) return;

            if (sel.IsAllDisplays) _displayManager.ResetAllDisplays();
            else if (sel.Device != null) _displayManager.ResetDisplay(sel.Device);

            SyncSlidersFromSelection();
            ScheduleSettingsSave();
            ShowToast(Strings.Get("StatusReset"));
        }

        private void ExecuteHotkeyAction(HotkeyBinding hk)
        {
            if (hk == null) return;

            if (hk.Action == "CycleModes")
            {
                if (_settings != null && _settings.Presets != null && _settings.Presets.Count > 0)
                {
                    int curIdx = -1;
                    for (int i = 0; i < _settings.Presets.Count; i++)
                    {
                        if (string.Equals(_settings.Presets[i].Id, _settings.ActivePresetId, StringComparison.OrdinalIgnoreCase))
                        {
                            curIdx = i;
                            break;
                        }
                    }
                    int nextIdx = (curIdx + 1) % _settings.Presets.Count;
                    PresetItem nextMode = _settings.Presets[nextIdx];
                    _settings.ActivePresetId = nextMode.Id;
                    _displayManager.ApplyPreset(nextMode, GetCurrentlySelectedDevice());
                    SyncSlidersFromSelection();
                    RebuildPresetChips();
                    ScheduleSettingsSave();

                    if (!IsVisible && _settings.BrieflyShowOnLevelChange)
                    {
                        List<DisplayDevice> modeTargets = _displayManager.ResolveTargets(nextMode.TargetDisplay, GetCurrentlySelectedDevice());
                        string targetLabel = ResolveTargetDisplayLabel(nextMode.TargetDisplay, modeTargets);
                        string detail = Strings.FormatKelvin(nextMode.Temperature) + (string.IsNullOrEmpty(targetLabel) ? "" : (" · " + targetLabel));
                        ShowOsdPopup(OsdMetricKind.Mode, nextMode.Name, "", nextMode.Brightness + "%", detail, nextMode.Brightness / 100.0);
                    }
                }
                return;
            }

            if (hk.Action == "SwitchDisplay")
            {
                List<DisplayOptionItem> singles = new List<DisplayOptionItem>();
                foreach (DisplayOptionItem opt in _displayOptions)
                {
                    if (!opt.IsAllDisplays && opt.Device != null) singles.Add(opt);
                }
                if (singles.Count > 0)
                {
                    int curIdx = -1;
                    for (int i = 0; i < singles.Count; i++)
                    {
                        if (_selectedDisplayOption != null && ReferenceEquals(singles[i].Device, _selectedDisplayOption.Device))
                        {
                            curIdx = i;
                            break;
                        }
                    }
                    DisplayOptionItem nextOpt = singles[(curIdx + 1) % singles.Count];
                    SelectDisplayOption(nextOpt);
                    if (!IsVisible && _settings != null && _settings.BrieflyShowOnLevelChange && nextOpt.Device != null)
                    {
                        string devName = !string.IsNullOrEmpty(nextOpt.Device.CustomName) ? nextOpt.Device.CustomName : nextOpt.Device.GetDisplayLabel();
                        ShowOsdPopup(OsdMetricKind.Input, Strings.Get("DisplaySelectedOsd"), "", nextOpt.Device.Brightness + "%", devName, nextOpt.Device.Brightness / 100.0);
                    }
                }
                return;
            }

            if (hk.Action == "CycleInput" || hk.Action == "SetInput" || hk.Action == "PreviousInput")
            {
                List<DisplayDevice> inputTargets = _displayManager.ResolveTargets(hk.TargetDisplay, GetCurrentlySelectedDevice());
                DisplayDevice switchedDev = null;
                uint switchedCode = 0;
                foreach (DisplayDevice d in inputTargets)
                {
                    if (!d.SupportsInputSwitching) continue;
                    if (hk.Action == "CycleInput")
                    {
                        switchedCode = _displayManager.CycleInputSource(d, 1);
                    }
                    else if (hk.Action == "PreviousInput")
                    {
                        switchedCode = _displayManager.SwitchToPreviousInput(d);
                    }
                    else
                    {
                        uint req = hk.InputCode != 0 ? hk.InputCode : 0x11;
                        _displayManager.SetInputSource(d, req);
                        switchedCode = req;
                    }
                    if (switchedDev == null) switchedDev = d;
                }
                if (switchedDev != null && switchedCode != 0)
                {
                    RebuildInputChips();
                    if (IsWindowsFlyout) RebuildWinDisplayRows();
                    ScheduleSettingsSave();
                    if (!IsVisible && _settings != null && _settings.BrieflyShowOnLevelChange)
                    {
                        string inName = _displayManager.GetInputDisplayName(switchedDev, switchedCode);
                        string devName = !string.IsNullOrEmpty(switchedDev.CustomName) ? switchedDev.CustomName : (!string.IsNullOrEmpty(switchedDev.FriendlyName) ? switchedDev.FriendlyName : switchedDev.GetDisplayLabel());
                        ShowOsdPopup(OsdMetricKind.Input, Strings.Get("InputChangedOsd"), "", inName, devName, 1.0);
                    }
                }
                return;
            }

            List<DisplayDevice> targets = _displayManager.ResolveTargets(hk.TargetDisplay, GetCurrentlySelectedDevice());
            int step = Math.Max(1, hk.Step);
            int targetPercent = Math.Max(0, Math.Min(100, hk.Step));

            foreach (DisplayDevice d in targets)
            {
                switch (hk.Action)
                {
                    case "BrightnessUp": _displayManager.SetBrightness(d, d.Brightness + step); break;
                    case "BrightnessDown": _displayManager.SetBrightness(d, d.Brightness - step); break;
                    case "SetBrightnessPercent": _displayManager.SetBrightness(d, targetPercent); break;
                    case "ContrastUp": _displayManager.SetContrast(d, d.Contrast + step); break;
                    case "ContrastDown": _displayManager.SetContrast(d, d.Contrast - step); break;
                    case "TempWarmer": _displayManager.SetTemperature(d, d.Temperature - (step * 40)); break;
                    case "TempCooler": _displayManager.SetTemperature(d, d.Temperature + (step * 40)); break;
                    case "ResetLevels": _displayManager.ResetDisplay(d); break;
                }
            }

            SyncSlidersFromSelection();
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Brightness = (int)Math.Round(_brightnessSlider.Value);
                activeMode.Contrast = (int)Math.Round(_contrastSlider.Value);
                activeMode.Temperature = (int)Math.Round(_tempSlider.Value);
                activeMode.ApplyBrightness = true;
                activeMode.ApplyContrast = true;
                activeMode.ApplyTemperature = true;
            }
            ScheduleSettingsSave();
            ShowShortcutOsdForAction(hk.Action, hk.TargetDisplay, targets);
        }

        private void OnLevelsChangedExternally()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                SyncSlidersFromSelection();
                if (!IsVisible && _settings.BrieflyShowOnLevelChange)
                {
                    int b = (int)Math.Round(_brightnessSlider.Value);
                    ShowOsdPopup(
                        OsdMetricKind.Brightness,
                        Strings.Get("Brightness"),
                        ResolveTargetDisplayLabel(_selectedDisplayOption != null && _selectedDisplayOption.IsAllDisplays ? "__ALL__" : "__SELECTED__", null),
                        string.Format("{0}%", b),
                        b / 100.0);
                }
            }));
        }

        private string ResolveTargetDisplayLabel(string targetDisplay, List<DisplayDevice> targets)
        {
            if (targets != null && targets.Count == 1)
            {
                return targets[0].GetDisplayLabel();
            }
            if (targetDisplay == "__ALL__" || (targets != null && targets.Count > 1))
            {
                return Strings.Get("BadgeAll");
            }
            DisplayDevice cur = GetCurrentlySelectedDevice();
            if (cur != null) return cur.GetDisplayLabel();
            return Strings.Get("BadgeAll");
        }

        private void ShowShortcutOsdForAction(string action, string targetDisplay, List<DisplayDevice> targets)
        {
            if (!_settings.BrieflyShowOnLevelChange || IsVisible) return;
            if (targets == null || targets.Count == 0) return;

            int sumB = 0, sumC = 0, sumT = 0;
            foreach (DisplayDevice d in targets)
            {
                sumB += d.Brightness;
                sumC += d.Contrast;
                sumT += d.Temperature;
            }
            int avgB = (int)Math.Round((double)sumB / targets.Count);
            int avgC = (int)Math.Round((double)sumC / targets.Count);
            int avgT = (int)Math.Round((double)sumT / targets.Count / 100.0) * 100;
            string targetLabel = ResolveTargetDisplayLabel(targetDisplay, targets);

            switch (action)
            {
                case "BrightnessUp":
                case "BrightnessDown":
                case "SetBrightnessPercent":
                    ShowOsdPopup(OsdMetricKind.Brightness, Strings.Get("Brightness"), targetLabel, string.Format("{0}%", avgB), avgB / 100.0);
                    break;
                case "ContrastUp":
                case "ContrastDown":
                    ShowOsdPopup(OsdMetricKind.Contrast, Strings.Get("Contrast"), targetLabel, Strings.FormatContrast(avgC), avgC / 100.0);
                    break;
                case "TempWarmer":
                case "TempCooler":
                    ShowOsdPopup(OsdMetricKind.Temperature, Strings.Get("Temperature"), targetLabel, Strings.FormatKelvin(avgT), (avgT - 2700.0) / 7600.0);
                    break;
                case "ResetLevels":
                    ShowOsdPopup(
                        OsdMetricKind.Reset,
                        Strings.Get("ResetLevels"),
                        "",
                        string.Format("{0}%", avgB),
                        Strings.FormatKelvin(avgT) + (string.IsNullOrEmpty(targetLabel) ? "" : (" · " + targetLabel)),
                        avgB / 100.0);
                    break;
            }
        }

        private void ShowOsdPopup(OsdMetricKind kind, string label, string targetLabel, string valueText, double fraction)
        {
            ShowOsdPopup(kind, label, targetLabel, valueText, null, fraction);
        }

        private void ShowOsdPopup(OsdMetricKind kind, string label, string targetLabel, string valueText, string detailText, double fraction)
        {
            if (!_settings.BrieflyShowOnLevelChange || IsVisible) return;
            if (_osdPopup == null)
            {
                _osdPopup = new OsdPopupWindow(_pal, _settings.FlyoutOpacity);
            }
            else
            {
                _osdPopup.UpdateTheme(_pal, _settings.FlyoutOpacity);
            }
            _osdPopup.ShowMetric(kind, label, targetLabel, valueText, detailText, fraction);
        }

        private void ShowToast(string message)
        {
            _toastText.Text = message;
            _toastBar.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // --- System Tray ---
        private void InitializeTrayIcon()
        {
            _trayIcon = new Forms.NotifyIcon();
            _lastTrayLight = IconFactory.IsLightTaskbar();
            _lastTrayRays = 5;
            _trayIcon.Icon = IconFactory.GetCachedBrightnessTrayIcon(100);
            _trayIcon.Text = "Parla · Tarus";
            _trayIcon.Visible = _settings.ShowTrayIcon;

            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.Font = new System.Drawing.Font("Segoe UI", 9.5f);
            menu.Padding = new Forms.Padding(4, 6, 4, 6);
            menu.MinimumSize = new System.Drawing.Size(210, 0);
            _trayOpenItem = new Forms.ToolStripMenuItem();
            _trayOpenItem.Padding = new Forms.Padding(8, 5, 12, 5);
            _trayOpenItem.Click += delegate { ToggleFlyoutVisibility(true); };

            _traySettingsItem = new Forms.ToolStripMenuItem();
            _traySettingsItem.Padding = new Forms.Padding(8, 5, 12, 5);
            _traySettingsItem.Click += delegate { OpenSettingsWindow(); };

            _trayRefreshItem = new Forms.ToolStripMenuItem();
            _trayRefreshItem.Padding = new Forms.Padding(8, 5, 12, 5);
            _trayRefreshItem.Click += delegate { RefreshDisplaysAndReapply(true); };

            _trayWindowsDisplayItem = new Forms.ToolStripMenuItem();
            _trayWindowsDisplayItem.Padding = new Forms.Padding(8, 5, 12, 5);
            _trayWindowsDisplayItem.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:display") { UseShellExecute = true }); } catch { }
            };

            _trayResetItem = new Forms.ToolStripMenuItem();
            _trayResetItem.Padding = new Forms.Padding(8, 5, 12, 5);
            _trayResetItem.Click += delegate
            {
                _displayManager.ResetAllDisplays();
                SyncSlidersFromSelection();
                ShowToast(Strings.Get("StatusReset"));
            };

            _trayExitItem = new Forms.ToolStripMenuItem();
            _trayExitItem.Padding = new Forms.Padding(8, 5, 12, 5);
            _trayExitItem.Click += delegate { ExitApplication(); };

            menu.Items.Add(_trayOpenItem);
            menu.Items.Add(_traySettingsItem);
            menu.Items.Add(_trayExitItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_trayWindowsDisplayItem);
            menu.Items.Add(_trayRefreshItem);
            menu.Items.Add(_trayResetItem);

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left)
                {
                    // Prevent re-opening if clicking the tray icon just dismissed the flyout via Deactivated
                    if ((DateTime.UtcNow - _lastDeactivatedUtc).TotalMilliseconds < 280)
                    {
                        return;
                    }
                    ToggleFlyoutVisibility(true);
                }
            };
        }

        public void ShowAndActivateFlyout(bool fromTray)
        {
            _briefShowTimer.Stop();
            if (_osdPopup != null && _osdPopup.IsVisible)
            {
                _osdPopup.Hide();
            }
            if (_displayManager != null)
            {
                _displayManager.SyncExternalBrightnessChanges();
            }
            SyncSlidersFromSelection();

            Opacity = 0;
            Show();
            WindowState = WindowState.Normal;
            UpdateLayout();
            PositionNearTray();
            Opacity = 1;
            Activate();
            Focus();
        }

        private void ToggleFlyoutVisibility(bool fromTray)
        {
            if (IsVisible) Hide();
            else ShowAndActivateFlyout(fromTray);
        }

        private void PositionNearTray()
        {
            UpdateLayout();
            // Position cleanly above the taskbar on the monitor containing the cursor (or primary monitor)
            try
            {
                Forms.Screen scr = Forms.Screen.FromPoint(Forms.Cursor.Position);
                PresentationSource source = PresentationSource.FromVisual(this);
                double dpiX = (source != null && source.CompositionTarget != null) ? source.CompositionTarget.TransformToDevice.M11 : 1.0;
                double dpiY = (source != null && source.CompositionTarget != null) ? source.CompositionTarget.TransformToDevice.M22 : 1.0;

                double workRight = scr.WorkingArea.Right / dpiX;
                double workBottom = scr.WorkingArea.Bottom / dpiY;
                double workTop = scr.WorkingArea.Top / dpiY;

                _anchorRight = workRight - 4;
                _anchorWorkBottom = workBottom - 4;
                _anchorWorkTop = workTop + 6;
                _hasBeenPositioned = true;
                AnchorToBottomRight();
                return;
            }
            catch { }

            Rect workArea = SystemParameters.WorkArea;
            _anchorRight = workArea.Right - 4;
            _anchorWorkBottom = workArea.Bottom - 4;
            _anchorWorkTop = workArea.Top + 6;
            _hasBeenPositioned = true;
            AnchorToBottomRight();
        }

        private void AnchorToBottomRight()
        {
            if (!_hasBeenPositioned) return;
            double w = ActualWidth > 0 ? ActualWidth : Width;
            double h = ActualHeight > 0 ? ActualHeight : 360;
            Left = _anchorRight - w;
            Top = Math.Max(_anchorWorkTop, _anchorWorkBottom - h);
        }

        private void EnsureInsideWorkArea()
        {
            if (!IsVisible) return;
            UpdateLayout();
            if (!_hasBeenPositioned)
            {
                PositionNearTray();
                return;
            }
            AnchorToBottomRight();
        }

        // --- Lifecycle, Hotkeys & Native Messages ---
        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            // Mark flyout as WS_EX_TOOLWINDOW so it NEVER appears in Alt+Tab like a regular app window
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TOOLWINDOW;
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);

            _hwndSource = HwndSource.FromHwnd(hwnd);
            if (_hwndSource != null) _hwndSource.AddHook(WndProc);
            RegisterAppHotkeys();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            RefreshDisplays(false);
            _displayManager.ReapplySavedLevels();
            SyncSlidersFromSelection();
            UpdateLayout();
            if (!_hasBeenPositioned) PositionNearTray();
        }

        private void OnDeactivated(object sender, EventArgs e)
        {
            CloseFilterMenu();
            if (_settings.AutoHideFlyout && IsVisible)
            {
                // Ignore transient focus steals caused by bottom-right Windows/WhatsApp toast notifications
                // when the user did not click outside.
                try
                {
                    if (Forms.Control.MouseButtons == Forms.MouseButtons.None)
                    {
                        IntPtr fg = NativeMethods.GetForegroundWindow();
                        if (fg != IntPtr.Zero)
                        {
                            uint fgPid;
                            NativeMethods.GetWindowThreadProcessId(fg, out fgPid);
                            if (fgPid != 0)
                            {
                                using (System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById((int)fgPid))
                                {
                                    string pn = (p.ProcessName ?? "").ToLowerInvariant();
                                    if (pn == "shellexperiencehost" || pn == "startmenuexperiencehost")
                                    {
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
                _lastDeactivatedUtc = DateTime.UtcNow;
                Hide();
            }
        }

        private void CloseFilterMenu()
        {
            if (_filterPopup != null && _filterPopup.IsOpen) _filterPopup.IsOpen = false;
        }

        private void ToggleFilterMenu()
        {
            if (_filterPopup == null || _filterMenuOverlay == null) return;
            if (_filterPopup.IsOpen)
            {
                _filterPopup.IsOpen = false;
                return;
            }
            if ((DateTime.UtcNow - _filterPopupClosedUtc).TotalMilliseconds < 220) return;
            RebuildFilterMenuContent();
            _filterMenuOverlay.Resources = Resources;
            _filterPopup.PlacementTarget = _filterBtn;
            _filterPopup.IsOpen = true;
        }

        private void RebuildFilterMenuContent()
        {
            if (_filterMenuOverlay == null) return;
            StackPanel stack = new StackPanel();
            stack.Children.Add(new TextBlock
            {
                Text = Strings.Get("FilterHeader"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            stack.Children.Add(CreateFilterToggleRow(
                Strings.Get("NavDisplays"),
                _settings.ShowDisplaysInMainWindow,
                delegate(bool v) { _settings.ShowDisplaysInMainWindow = v; ApplyFlyoutSectionVisibility(); ScheduleSettingsSave(); }));
            stack.Children.Add(CreateFilterToggleRow(
                Strings.Get("Brightness"),
                _settings.ShowBrightnessInMainWindow,
                delegate(bool v) { _settings.ShowBrightnessInMainWindow = v; ApplyFlyoutSectionVisibility(); ScheduleSettingsSave(); }));
            stack.Children.Add(CreateFilterToggleRow(
                Strings.Get("Contrast"),
                _settings.ShowContrastInMainWindow,
                delegate(bool v) { _settings.ShowContrastInMainWindow = v; ApplyFlyoutSectionVisibility(); ScheduleSettingsSave(); }));
            stack.Children.Add(CreateFilterToggleRow(
                Strings.Get("Temperature"),
                _settings.ShowTemperatureInMainWindow,
                delegate(bool v) { _settings.ShowTemperatureInMainWindow = v; ApplyFlyoutSectionVisibility(); ScheduleSettingsSave(); }));
            stack.Children.Add(CreateFilterToggleRow(
                Strings.Get("InputSourceLabel"),
                _settings.ShowInputsInMainWindow,
                delegate(bool v) { _settings.ShowInputsInMainWindow = v; RebuildInputChips(); if (IsWindowsFlyout) RebuildWinDisplayRows(); ApplyFlyoutSectionVisibility(); ScheduleSettingsSave(); }));
            stack.Children.Add(CreateFilterToggleRow(
                Strings.Get("ModesLabel"),
                _settings.ShowPresetsInMainWindow,
                delegate(bool v) { _settings.ShowPresetsInMainWindow = v; RebuildPresetChips(); ApplyFlyoutSectionVisibility(); ScheduleSettingsSave(); }));

            _filterMenuOverlay.Child = stack;
        }

        private UIElement CreateFilterToggleRow(string label, bool isChecked, Action<bool> onChanged)
        {
            CheckBox cb = new CheckBox
            {
                Style = (Style)Resources["ModernCheckBox"],
                IsChecked = isChecked,
                Content = label,
                Foreground = new SolidColorBrush(_pal.TextPrimary),
                FontSize = 12,
                Margin = new Thickness(0, 3, 0, 3),
                Cursor = Cursors.Hand
            };
            cb.Click += delegate
            {
                if (onChanged != null) onChanged(cb.IsChecked == true);
            };
            return cb;
        }

        private void ApplyFlyoutSectionVisibility()
        {
            bool winMode = IsWindowsFlyout;
            if (_winDisplayRowsPanel != null)
                _winDisplayRowsPanel.Visibility = (winMode && (_settings.ShowDisplaysInMainWindow || _settings.ShowBrightnessInMainWindow))
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            if (_displayTilesPanel != null)
                _displayTilesPanel.Visibility = (!winMode && _settings.ShowDisplaysInMainWindow) ? Visibility.Visible : Visibility.Collapsed;
            if (_brightnessSection != null)
                _brightnessSection.Visibility = (!winMode && _settings.ShowBrightnessInMainWindow) ? Visibility.Visible : Visibility.Collapsed;
            if (_contrastSection != null)
                _contrastSection.Visibility = _settings.ShowContrastInMainWindow ? Visibility.Visible : Visibility.Collapsed;
            if (_tempSection != null)
                _tempSection.Visibility = _settings.ShowTemperatureInMainWindow ? Visibility.Visible : Visibility.Collapsed;
            if (_inputSection != null)
                _inputSection.Visibility = (!winMode && _settings.ShowInputsInMainWindow && _inputChipsPanel != null && _inputChipsPanel.Children.Count > 0)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            if (_presetStripContainer != null)
                _presetStripContainer.Visibility = (_settings.ShowPresetsInMainWindow && _settings.Presets != null && _settings.Presets.Count > 0)
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(EnsureInsideWorkArea));
        }

        private bool HasPendingExternalDdcProbe()
        {
            foreach (DisplayDevice d in _displayManager.GetDisplaysSnapshot())
            {
                if (!d.IsInternal && d.ControlMode == DisplayControlMode.Software)
                {
                    DisplayProfileConfig profile = _settings != null ? _settings.GetOrCreateDisplayProfile(d.DeviceName) : null;
                    if (profile == null || profile.UseHardwareDdcCi) return true;
                }
            }
            return false;
        }

        private void ScheduleDisplayTopologyRefresh()
        {
            Dispatcher.BeginInvoke(new Action(delegate
            {
                _displayRetryTimer.Stop();
                _displayChangeDebounce.Stop();
                _displayChangeDebounce.Start();
            }));
        }

        private void OnSystemDisplaySettingsChanged(object sender, EventArgs e)
        {
            ScheduleDisplayTopologyRefresh();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category == UserPreferenceCategory.General || e.Category == UserPreferenceCategory.Color)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    bool lightChanged = IconFactory.IsLightTaskbar() != _lastTrayLight;
                    if (_trayIcon != null && lightChanged)
                    {
                        // Never dispose shared Icon instances returned by IconFactory.GetCachedBrightnessTrayIcon
                        _lastTrayRays = -1;
                        int curBright = _brightnessSlider != null ? (int)Math.Round(_brightnessSlider.Value) : 80;
                        UpdateDynamicBrightnessIcons(curBright);
                    }
                    if (lightChanged && (TarusPalette.NormalizeThemeId(_settings.ThemeMode) == "system" || IsWindowsFlyout))
                    {
                        RebuildUiWithTheme();
                        if (_settingsWindow != null) _settingsWindow.RefreshThemeFromSystem();
                    }
                }));
            }
        }

        private void OnHotkeyRecordingStateChanged(bool isRecording)
        {
            if (isRecording)
            {
                UnregisterAppHotkeys();
            }
            else
            {
                RegisterAppHotkeys();
            }
        }

        private bool OnGlobalMouseInput(GlobalMouseEventArgs e)
        {
            if (e == null) return false;
            if (_settingsWindow != null && _settingsWindow.IsRecordingHotkey) return false;

            // 1) Mouse wheel over the Monitarus taskbar tray icon:
            //    Scroll = Brightness (+/-5%), Ctrl + Scroll = Color Temperature (+/-300 K)
            if (e.IsOverTrayIcon && (e.Kind == MouseInputKind.WheelUp || e.Kind == MouseInputKind.WheelDown))
            {
                bool up = (e.Kind == MouseInputKind.WheelUp);
                if (e.Ctrl)
                {
                    System.Threading.Interlocked.Add(ref _pendingTrayTempDelta, up ? 300 : -300);
                }
                else
                {
                    AppSettings s = _settings;
                    int step = (s != null && s.TrayScrollStep >= 1 && s.TrayScrollStep <= 25) ? s.TrayScrollStep : 5;
                    System.Threading.Interlocked.Add(ref _pendingTrayBrightDelta, up ? step : -step);
                }
                // Coalesce wheel ticks: DDC/CI is slow, so queue ONE drain instead of one UI job per notch.
                if (System.Threading.Interlocked.Exchange(ref _trayScrollDispatchPending, 1) == 0)
                {
                    Dispatcher.BeginInvoke(new Action(DrainTrayScroll));
                }
                return true;
            }

            // 2) Global mouse-based hotkeys (e.g., Ctrl + Scroll Up/Down, Mouse 4/5)
            if (_settings == null || !_settings.EnableHotkeys || _settings.Hotkeys == null)
                return false;

            string kindName = e.Kind.ToString();
            foreach (HotkeyBinding hk in _settings.Hotkeys)
            {
                if (!hk.Enabled || !hk.IsMouseBinding) continue;
                if (!string.Equals(hk.InputType, kindName, StringComparison.OrdinalIgnoreCase)) continue;
                if (hk.Ctrl != e.Ctrl || hk.Alt != e.Alt || hk.Shift != e.Shift) continue;

                HotkeyBinding matched = hk;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    ExecuteHotkeyAction(matched);
                }));
                return true;
            }
            return false;
        }

        private void DrainTrayScroll()
        {
            System.Threading.Interlocked.Exchange(ref _trayScrollDispatchPending, 0);
            int t = System.Threading.Interlocked.Exchange(ref _pendingTrayTempDelta, 0);
            int b = System.Threading.Interlocked.Exchange(ref _pendingTrayBrightDelta, 0);
            if (t != 0) AdjustAllTemperatureByDelta(t);
            if (b != 0) AdjustAllBrightnessByDelta(b);
        }

        private void AdjustAllBrightnessByDelta(int delta)
        {
            List<DisplayDevice> enabled = _displayManager.GetEnabledDisplaysSnapshot();
            int sumB = 0;
            foreach (DisplayDevice d in enabled)
            {
                _displayManager.SetBrightness(d, d.Brightness + delta);
                sumB += d.Brightness;
            }
            SyncSlidersFromSelection();
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Brightness = (int)Math.Round(_brightnessSlider.Value);
                activeMode.ApplyBrightness = true;
            }
            ScheduleSettingsSave();
            if (!IsVisible && enabled.Count > 0)
            {
                int avgB = (int)Math.Round((double)sumB / enabled.Count);
                ShowOsdPopup(OsdMetricKind.Brightness, Strings.Get("Brightness"), ResolveTargetDisplayLabel("__ALL__", enabled), string.Format("{0}%", avgB), avgB / 100.0);
            }
        }

        // --- Local pipe (tMasa); called from pipe threads ---
        public string AnswerLocalRequest(byte[] raw)
        {
            return LocalCommands.Answer(
                raw,
                _displayManager.GetEnabledDisplaysSnapshot,
                delegate(string id, int percent)
                {
                    DispatcherOperation op = Dispatcher.BeginInvoke(new Action(delegate { SetBrightnessFromLocalRequest(id, percent); }));
                    if (op.Wait(TimeSpan.FromSeconds(2)) == DispatcherOperationStatus.Completed) return true;
                    op.Abort(); // window busy: do not apply it later, after the caller was told it failed
                    return false;
                },
                delegate { Dispatcher.BeginInvoke(new Action(delegate { ShowAndActivateFlyout(false); })); });
        }

        private void SetBrightnessFromLocalRequest(string id, int percent)
        {
            foreach (DisplayDevice d in _displayManager.ResolveTargets(id, null))
            {
                _displayManager.SetBrightness(d, percent);
            }
            SyncSlidersFromSelection();
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Brightness = (int)Math.Round(_brightnessSlider.Value);
                activeMode.ApplyBrightness = true;
            }
            ScheduleSettingsSave();
        }

        private void AdjustAllTemperatureByDelta(int deltaKelvin)
        {
            List<DisplayDevice> enabled = _displayManager.GetEnabledDisplaysSnapshot();
            int sumT = 0;
            foreach (DisplayDevice d in enabled)
            {
                int next = d.Temperature + deltaKelvin;
                if (Math.Abs(next - 6500) <= 100) next = 6500;
                _displayManager.SetTemperature(d, next);
                sumT += d.Temperature;
            }
            SyncSlidersFromSelection();
            PresetItem activeMode = GetActivePreset();
            if (activeMode != null)
            {
                activeMode.Temperature = (int)Math.Round(_tempSlider.Value);
                activeMode.ApplyTemperature = true;
            }
            ScheduleSettingsSave();
            if (!IsVisible && enabled.Count > 0)
            {
                int avgT = (int)Math.Round((double)sumT / enabled.Count / 100.0) * 100;
                ShowOsdPopup(OsdMetricKind.Temperature, Strings.Get("Temperature"), ResolveTargetDisplayLabel("__ALL__", enabled), Strings.FormatKelvin(avgT), (avgT - 2700.0) / 7600.0);
            }
        }

        private void RegisterAppHotkeys()
        {
            if (_hwndSource == null) return;
            IntPtr hwnd = _hwndSource.Handle;
            UnregisterAppHotkeys();

            if (!_settings.EnableHotkeys || _settings.Hotkeys == null) return;
            if (_settingsWindow != null && _settingsWindow.IsRecordingHotkey) return;

            bool allOk = true;
            int id = HOTKEY_BASE_ID;
            foreach (HotkeyBinding hk in _settings.Hotkeys)
            {
                if (!hk.Enabled || hk.IsMouseBinding || hk.VirtualKey == 0) continue;
                uint mods = 0;
                if (hk.Ctrl) mods |= NativeMethods.MOD_CONTROL;
                if (hk.Alt) mods |= NativeMethods.MOD_ALT;
                if (hk.Shift) mods |= NativeMethods.MOD_SHIFT;
                if (hk.Action == "ResetLevels") mods |= NativeMethods.MOD_NOREPEAT;

                if (NativeMethods.RegisterHotKey(hwnd, id, mods, hk.VirtualKey)) _registeredHotkeys[id] = hk;
                else allOk = false;
                id++;
            }

            if (!allOk && IsVisible) ShowToast(Strings.Get("StatusHotkeyError"));
        }

        private void UnregisterAppHotkeys()
        {
            if (_hwndSource == null) return;
            IntPtr hwnd = _hwndSource.Handle;
            foreach (int id in _registeredHotkeys.Keys) NativeMethods.UnregisterHotKey(hwnd, id);
            _registeredHotkeys.Clear();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                HotkeyBinding hk;
                if (_registeredHotkeys.TryGetValue(id, out hk))
                {
                    ExecuteHotkeyAction(hk);
                    handled = true;
                }
            }
            else if (msg == NativeMethods.WM_DISPLAYCHANGE ||
                     (msg == NativeMethods.WM_POWERBROADCAST && wParam.ToInt32() == NativeMethods.PBT_APMRESUMESUSPEND))
            {
                ScheduleDisplayTopologyRefresh();
            }
            else if (_showInstanceMessage != 0 && (uint)msg == _showInstanceMessage)
            {
                ShowAndActivateFlyout(false);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosingForExit && _settings.MinimizeToTrayOnClose && _settings.ShowTrayIcon)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            CleanupResources();
        }

        private void ExitApplication()
        {
            _isClosingForExit = true;
            if (_settingsWindow != null)
            {
                try { _settingsWindow.Close(); } catch { }
            }
            CleanupResources();
            Application.Current.Shutdown();
        }

        public void ForceShutdownCleanup()
        {
            _isClosingForExit = true;
            CleanupResources();
            try { Close(); } catch { }
        }

        private void OnSystemPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_mouseHook != null) _mouseHook.RestartHook();
                    RefreshDisplaysAndReapply(false);
                }));
            }
        }

        private void OnSystemSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (_mouseHook != null) _mouseHook.RestartHook();
                    _displayManager.ReapplySavedLevels(true);
                }));
            }
        }

        private void CleanupResources()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            SystemEvents.PowerModeChanged -= OnSystemPowerModeChanged;
            SystemEvents.SessionSwitch -= OnSystemSessionSwitch;
            UnregisterAppHotkeys();
            if (_mouseHook != null) _mouseHook.Dispose();
            SettingsManager.Save(_settings);
            if (_automationEngine != null) _automationEngine.Dispose();
            if (_osdPopup != null)
            {
                try { _osdPopup.Close(); } catch { }
                _osdPopup = null;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            _displayManager.Dispose();
        }
    }
}
