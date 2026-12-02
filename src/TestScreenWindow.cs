using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DisplayDimmer
{
    internal class TestScreenWindow : Window
    {
        private readonly DisplayManager _displayManager;
        private readonly AppSettings _settings;
        private readonly DisplayDevice _targetDevice;
        private readonly TarusPalette _pal;
        private readonly Action _onLevelsChanged;

        private string _patternMode = "all"; // all, dark, read, scenes
        private Panel _patternHost;
        private WrapPanel _presetsWrap;
        private Slider _brightSlider;
        private Slider _contrastSlider;
        private Slider _tempSlider;
        private TextBlock _brightVal;
        private TextBlock _contrastVal;
        private TextBlock _tempVal;
        private Border _lightboxOverlay;
        private Image _lightboxImage;
        private TextBlock _lightboxCaption;
        private string _customBottomImagePath = "";
        private bool _updating;

        private readonly Dictionary<string, Button> _patternBtns = new Dictionary<string, Button>();
        private readonly Dictionary<string, Button> _presetBtns = new Dictionary<string, Button>();

        public TestScreenWindow(DisplayManager displayManager, AppSettings settings, DisplayDevice targetDevice, TarusPalette pal, Action onLevelsChanged)
        {
            _displayManager = displayManager;
            _settings = settings;
            _targetDevice = targetDevice;
            _pal = pal ?? TarusPalette.Create("dark", "#2F6FEB");
            _onLevelsChanged = onLevelsChanged;

            Title = Strings.Get("TestScreenHeader");
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = new SolidColorBrush(Color.FromRgb(12, 13, 16));
            FontFamily = new FontFamily("Segoe UI Variable, Segoe UI");
            Resources = ThemeResources.CreateResourceDictionary(_pal);

            PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape)
                {
                    if (_lightboxOverlay != null && _lightboxOverlay.Visibility == Visibility.Visible)
                    {
                        _lightboxOverlay.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        Close();
                    }
                    e.Handled = true;
                }
            };

            BuildUi();
            SyncSlidersFromDisplay();
        }

        private void BuildUi()
        {
            Grid shell = new Grid();
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top floating control bar
            Border topBar = new Border
            {
                Background = new SolidColorBrush(_pal.HeaderBg),
                BorderBrush = new SolidColorBrush(_pal.CardBorder),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(20, 12, 20, 12)
            };

            Grid topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel();
            left.Children.Add(new TextBlock
            {
                Text = Strings.Get("TestScreenHeader"),
                Foreground = new SolidColorBrush(_pal.TextWhite),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold
            });
            left.Children.Add(new TextBlock
            {
                Text = Strings.Get("TestScreenSub"),
                Foreground = new SolidColorBrush(_pal.TextMuted),
                FontSize = 11.5,
                Margin = new Thickness(0, 2, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            Grid.SetColumn(left, 0);
            topGrid.Children.Add(left);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(CreateModePill("all", Strings.Get("TestScreenPatternAll")));
            right.Children.Add(CreateModePill("scenes", Strings.Get("TestScreenPatternScenes")));
            right.Children.Add(CreateModePill("dark", Strings.Get("TestScreenPatternDark")));
            right.Children.Add(CreateModePill("read", Strings.Get("TestScreenPatternRead")));

            Button closeBtn = new Button
            {
                Style = (Style)Resources["SecondaryActionButton"],
                Content = Strings.Get("Close"),
                Height = 32,
                Padding = new Thickness(16, 0, 16, 0),
                Margin = new Thickness(12, 0, 0, 0)
            };
            closeBtn.Click += delegate { Close(); };
            right.Children.Add(closeBtn);
            Grid.SetColumn(right, 1);
            topGrid.Children.Add(right);

            StackPanel headerStack = new StackPanel();
            headerStack.Children.Add(topGrid);

            // Preset Modes row (shows user's saved presets from Ön Ayarlar for 1-click testing!)
            if (_settings != null && _settings.Presets != null && _settings.Presets.Count > 0)
            {
                StackPanel presetStrip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                presetStrip.Children.Add(new TextBlock
                {
                    Text = Strings.Get("TestScreenPresetsLabel"),
                    Foreground = new SolidColorBrush(_pal.TextMuted),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 10, 0)
                });
                _presetsWrap = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
                foreach (PresetItem preset in _settings.Presets)
                {
                    PresetItem cp = preset;
                    string chipText = cp.Name;
                    if (cp.ApplyBrightness) chipText += " · " + cp.Brightness + "%";
                    if (cp.ApplyTemperature) chipText += " · " + cp.Temperature + "K";

                    Button pb = new Button
                    {
                        Style = (Style)Resources["PillChoiceButton"],
                        Content = chipText,
                        Height = 30,
                        Padding = new Thickness(12, 0, 12, 0),
                        Margin = new Thickness(0, 0, 6, 4)
                    };
                    pb.Click += delegate
                    {
                        _settings.ActivePresetId = cp.Id;
                        if (_displayManager != null)
                        {
                            _displayManager.ApplyPreset(cp, _targetDevice);
                        }
                        UpdatePresetChipHighlight();
                        SyncSlidersFromDisplay();
                        if (_onLevelsChanged != null) _onLevelsChanged();
                    };
                    _presetBtns[cp.Id] = pb;
                    _presetsWrap.Children.Add(pb);
                }
                presetStrip.Children.Add(_presetsWrap);
                headerStack.Children.Add(presetStrip);
                UpdatePresetChipHighlight();
            }

            // Live calibration sliders strip
            Grid sliderStrip = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            sliderStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sliderStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            sliderStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sliderStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            sliderStrip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            sliderStrip.Children.Add(CreateSliderBlock(Strings.Get("Brightness"), 0, 100, out _brightSlider, out _brightVal, 0, OnBrightChanged));
            sliderStrip.Children.Add(CreateSliderBlock(Strings.Get("Contrast"), 0, 100, out _contrastSlider, out _contrastVal, 2, OnContrastChanged));
            sliderStrip.Children.Add(CreateSliderBlock(Strings.Get("Temperature"), 2700, 10300, out _tempSlider, out _tempVal, 4, OnTempChanged));

            headerStack.Children.Add(sliderStrip);
            topBar.Child = headerStack;
            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            _patternHost = new StackPanel { Margin = new Thickness(28, 22, 28, 32) };
            sv.Content = _patternHost;
            Grid.SetRow(sv, 1);
            root.Children.Add(sv);
            shell.Children.Add(root);

            // Fullscreen Lightbox overlay when user clicks any scene photo
            _lightboxOverlay = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = new SolidColorBrush(Color.FromArgb(240, 8, 9, 12)),
                Padding = new Thickness(24),
                Cursor = Cursors.Hand
            };
            Grid lbGrid = new Grid();
            lbGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            lbGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _lightboxImage = new Image { Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(_lightboxImage, BitmapScalingMode.HighQuality);
            Grid.SetRow(_lightboxImage, 0);
            lbGrid.Children.Add(_lightboxImage);

            _lightboxCaption = new TextBlock
            {
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 12, 0, 0)
            };
            Grid.SetRow(_lightboxCaption, 1);
            lbGrid.Children.Add(_lightboxCaption);
            _lightboxOverlay.Child = lbGrid;
            _lightboxOverlay.MouseLeftButtonUp += delegate { _lightboxOverlay.Visibility = Visibility.Collapsed; };
            shell.Children.Add(_lightboxOverlay);

            Content = shell;
            UpdateModePills();
            RebuildPatterns();
        }

        private void UpdatePresetChipHighlight()
        {
            string activeId = _settings != null ? (_settings.ActivePresetId ?? "") : "";
            foreach (KeyValuePair<string, Button> kv in _presetBtns)
            {
                bool active = string.Equals(kv.Key, activeId, StringComparison.OrdinalIgnoreCase);
                kv.Value.Background = new SolidColorBrush(active ? _pal.Accent : _pal.ControlBg);
                kv.Value.BorderBrush = new SolidColorBrush(active ? _pal.AccentBorder : _pal.ControlBorder);
                kv.Value.Foreground = new SolidColorBrush(active ? Colors.White : _pal.TextPrimary);
            }
        }

        private UIElement CreateModePill(string mode, string label)
        {
            Button btn = new Button
            {
                Style = (Style)Resources["PillChoiceButton"],
                Content = label,
                Height = 32,
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(14, 0, 14, 0)
            };
            btn.Click += delegate
            {
                _patternMode = mode;
                UpdateModePills();
                RebuildPatterns();
            };
            _patternBtns[mode] = btn;
            return btn;
        }

        private void UpdateModePills()
        {
            foreach (KeyValuePair<string, Button> kv in _patternBtns)
            {
                bool active = string.Equals(kv.Key, _patternMode, StringComparison.OrdinalIgnoreCase);
                kv.Value.Tag = active ? "Selected" : null;
                kv.Value.Background = new SolidColorBrush(active ? _pal.Accent : _pal.ControlBg);
                kv.Value.BorderBrush = new SolidColorBrush(active ? _pal.AccentBorder : _pal.ControlBorder);
                kv.Value.Foreground = new SolidColorBrush(active ? Colors.White : _pal.TextPrimary);
            }
        }

        private UIElement CreateSliderBlock(string label, double min, double max, out Slider slider, out TextBlock valText, int col, RoutedPropertyChangedEventHandler<double> handler)
        {
            Border card = new Border
            {
                Background = new SolidColorBrush(_pal.CardBg),
                BorderBrush = new SolidColorBrush(_pal.CardBorder),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8)
            };
            Grid.SetColumn(card, col);

            StackPanel sp = new StackPanel();
            Grid hdr = new Grid();
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lbl = new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(_pal.TextPrimary),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetColumn(lbl, 0);
            hdr.Children.Add(lbl);

            valText = new TextBlock
            {
                Foreground = new SolidColorBrush(_pal.LinkBlue),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetColumn(valText, 1);
            hdr.Children.Add(valText);

            slider = new Slider
            {
                Style = (Style)Resources["BlueSliderStyle"],
                Minimum = min,
                Maximum = max,
                SmallChange = max > 500 ? 100 : 1,
                LargeChange = max > 500 ? 500 : 5,
                Margin = new Thickness(0, 4, 0, 0)
            };
            slider.ValueChanged += handler;

            sp.Children.Add(hdr);
            sp.Children.Add(slider);
            card.Child = sp;
            return card;
        }

        private List<DisplayDevice> GetTargetDisplays()
        {
            if (_targetDevice != null)
            {
                return new List<DisplayDevice> { _targetDevice };
            }
            return _displayManager != null ? _displayManager.GetEnabledDisplaysSnapshot() : new List<DisplayDevice>();
        }

        private void SyncSlidersFromDisplay()
        {
            List<DisplayDevice> list = GetTargetDisplays();
            if (list.Count == 0) return;

            int sumB = 0, sumC = 0, sumT = 0;
            foreach (DisplayDevice d in list)
            {
                sumB += d.Brightness;
                sumC += d.Contrast;
                sumT += d.Temperature;
            }
            int b = (int)Math.Round((double)sumB / list.Count);
            int c = (int)Math.Round((double)sumC / list.Count);
            int t = (int)Math.Round((double)sumT / list.Count);

            _updating = true;
            try
            {
                _brightSlider.Value = b;
                _contrastSlider.Value = c;
                _tempSlider.Value = Math.Max(2700, Math.Min(10300, t));
                UpdateValueTexts();
            }
            finally { _updating = false; }
        }

        private void UpdateValueTexts()
        {
            _brightVal.Text = ((int)Math.Round(_brightSlider.Value)) + "%";
            _contrastVal.Text = ((int)Math.Round(_contrastSlider.Value)) + "%";
            _tempVal.Text = Strings.FormatKelvin((int)Math.Round(_tempSlider.Value / 100.0) * 100);
        }

        private void OnBrightChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updating || _displayManager == null) return;
            UpdateValueTexts();
            int val = (int)Math.Round(e.NewValue);
            foreach (DisplayDevice d in GetTargetDisplays()) _displayManager.SetBrightness(d, val);
            if (_onLevelsChanged != null) _onLevelsChanged();
        }

        private void OnContrastChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updating || _displayManager == null) return;
            UpdateValueTexts();
            int val = (int)Math.Round(e.NewValue);
            foreach (DisplayDevice d in GetTargetDisplays()) _displayManager.SetContrast(d, val);
            if (_onLevelsChanged != null) _onLevelsChanged();
        }

        private void OnTempChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updating || _displayManager == null) return;
            UpdateValueTexts();
            int val = (int)Math.Round(e.NewValue / 100.0) * 100;
            foreach (DisplayDevice d in GetTargetDisplays()) _displayManager.SetTemperature(d, val);
            if (_onLevelsChanged != null) _onLevelsChanged();
        }

        private void RebuildPatterns()
        {
            _patternHost.Children.Clear();

            if (_patternMode == "all" || _patternMode == "dark")
            {
                _patternHost.Children.Add(BuildSectionLabel(Strings.Get("TestScreenGrayScale")));
                _patternHost.Children.Add(BuildGrayscaleSteps());
            }

            if (_patternMode == "all")
            {
                _patternHost.Children.Add(BuildSectionLabel(Strings.Get("TestScreenColors")));
                _patternHost.Children.Add(BuildColorGradients());
            }

            if (_patternMode == "all" || _patternMode == "read")
            {
                _patternHost.Children.Add(BuildSectionLabel(Strings.Get("TestScreenReading")));
                _patternHost.Children.Add(BuildReadabilitySamples());
            }

            if (_patternMode == "all" || _patternMode == "scenes")
            {
                _patternHost.Children.Add(BuildSectionLabel(Strings.Get("TestScreenScenesTitle")));
                _patternHost.Children.Add(BuildSceneGallery());
            }

            if (_patternMode == "all" || _patternMode == "scenes")
            {
                _patternHost.Children.Add(BuildBottomReferenceSection());
            }
        }

        private TextBlock BuildSectionLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 10, 0, 8)
            };
        }

        private static ImageSource LoadSceneImage(string fileName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string resName = "Parla.scenes." + fileName;
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s != null)
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.StreamSource = s;
                        bi.EndInit();
                        bi.Freeze();
                        return bi;
                    }
                }
                string baseDir = Path.GetDirectoryName(asm.Location);
                string fallback = Path.Combine(baseDir, "..", "assets", "scenes", fileName);
                if (File.Exists(fallback))
                {
                    BitmapImage bi = new BitmapImage(new Uri(fallback));
                    bi.Freeze();
                    return bi;
                }
            }
            catch { }
            return null;
        }

        private UIElement BuildSceneGallery()
        {
            string[,] scenes = new string[,]
            {
                { "night.jpg", Strings.Get("SceneNight") },
                { "daylight.jpg", Strings.Get("SceneDaylight") },
                { "desert.jpg", Strings.Get("SceneDesert") },
                { "forest.jpg", Strings.Get("SceneForest") },
                { "cinema.jpg", Strings.Get("SceneCinema") },
                { "gaming.jpg", Strings.Get("SceneGaming") }
            };

            Grid grid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 3; r++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                if (r < 2) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(16) });
            }

            for (int i = 0; i < 6; i++)
            {
                string fileName = scenes[i, 0];
                string caption = scenes[i, 1];
                ImageSource src = LoadSceneImage(fileName);

                Border card = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(18, 20, 25)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(54, 60, 74)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    ClipToBounds = true,
                    Cursor = Cursors.Hand
                };
                StackPanel cardStack = new StackPanel();
                if (src != null)
                {
                    Image img = new Image
                    {
                        Source = src,
                        Stretch = Stretch.UniformToFill,
                        Height = 250
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    cardStack.Children.Add(img);
                }
                Border footer = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(220, 16, 18, 23)),
                    Padding = new Thickness(12, 8, 12, 8)
                };
                footer.Child = new TextBlock
                {
                    Text = caption,
                    Foreground = new SolidColorBrush(Color.FromRgb(235, 240, 248)),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold
                };
                cardStack.Children.Add(footer);
                card.Child = cardStack;

                card.MouseLeftButtonUp += delegate
                {
                    if (src != null)
                    {
                        _lightboxImage.Source = src;
                        _lightboxCaption.Text = caption;
                        _lightboxOverlay.Visibility = Visibility.Visible;
                    }
                };

                int rowIdx = (i / 2) * 2;
                int colIdx = (i % 2) * 2;
                Grid.SetRow(card, rowIdx);
                Grid.SetColumn(card, colIdx);
                grid.Children.Add(card);
            }
            return grid;
        }

        private UIElement BuildBottomReferenceSection()
        {
            StackPanel sp = new StackPanel { Margin = new Thickness(0, 6, 0, 12) };

            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock title = new TextBlock
            {
                Text = Strings.Get("TestScreenRefChartTitle"),
                Foreground = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(title, 0);
            hdr.Children.Add(title);

            StackPanel pickRow = new StackPanel { Orientation = Orientation.Horizontal };
            Button pickBtn = new Button
            {
                Style = (Style)Resources["SecondaryActionButton"],
                Content = Strings.Get("TestScreenPickCustomImage"),
                Height = 30,
                Padding = new Thickness(12, 0, 12, 0)
            };
            pickBtn.Click += delegate
            {
                Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "Image Files|*.png;*.jpg;*.jpeg;*.bmp;*.webp|All Files|*.*"
                };
                if (dlg.ShowDialog() == true)
                {
                    _customBottomImagePath = dlg.FileName;
                    RebuildPatterns();
                }
            };
            pickRow.Children.Add(pickBtn);

            if (!string.IsNullOrEmpty(_customBottomImagePath))
            {
                Button clearBtn = new Button
                {
                    Style = (Style)Resources["SecondaryActionButton"],
                    Content = Strings.Get("TestScreenClearCustomImage"),
                    Height = 30,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(6, 0, 0, 0)
                };
                clearBtn.Click += delegate { _customBottomImagePath = ""; RebuildPatterns(); };
                pickRow.Children.Add(clearBtn);
            }
            Grid.SetColumn(pickRow, 1);
            hdr.Children.Add(pickRow);
            sp.Children.Add(hdr);

            if (!string.IsNullOrEmpty(_customBottomImagePath) && File.Exists(_customBottomImagePath))
            {
                try
                {
                    BitmapImage bi = new BitmapImage(new Uri(_customBottomImagePath));
                    bi.Freeze();
                    Image customImg = new Image
                    {
                        Source = bi,
                        Stretch = Stretch.Uniform,
                        MaxHeight = 520,
                        Margin = new Thickness(0, 0, 0, 12),
                        Cursor = Cursors.Hand
                    };
                    RenderOptions.SetBitmapScalingMode(customImg, BitmapScalingMode.HighQuality);
                    customImg.MouseLeftButtonUp += delegate
                    {
                        _lightboxImage.Source = bi;
                        _lightboxCaption.Text = Path.GetFileName(_customBottomImagePath);
                        _lightboxOverlay.Visibility = Visibility.Visible;
                    };
                    sp.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(10),
                        ClipToBounds = true,
                        BorderBrush = new SolidColorBrush(Color.FromRgb(65, 72, 86)),
                        BorderThickness = new Thickness(1),
                        Background = Brushes.Black,
                        Child = customImg,
                        Margin = new Thickness(0, 0, 0, 14)
                    });
                }
                catch { }
            }

            // Built-in ColorChecker 24-Patch + Reference Calibration Grid at bottom
            Color[] patches = new Color[]
            {
                Color.FromRgb(115, 82, 68), Color.FromRgb(194, 150, 130), Color.FromRgb(98, 122, 157), Color.FromRgb(87, 108, 67),
                Color.FromRgb(133, 128, 177), Color.FromRgb(103, 189, 170), Color.FromRgb(214, 126, 44), Color.FromRgb(80, 91, 166),
                Color.FromRgb(193, 90, 99), Color.FromRgb(94, 60, 108), Color.FromRgb(157, 188, 64), Color.FromRgb(224, 163, 46),
                Color.FromRgb(56, 61, 150), Color.FromRgb(70, 148, 73), Color.FromRgb(175, 54, 60), Color.FromRgb(231, 199, 31),
                Color.FromRgb(187, 86, 149), Color.FromRgb(8, 133, 161), Color.FromRgb(243, 243, 242), Color.FromRgb(200, 200, 200),
                Color.FromRgb(160, 160, 160), Color.FromRgb(122, 122, 121), Color.FromRgb(85, 85, 85), Color.FromRgb(52, 52, 52)
            };

            Grid patchGrid = new Grid { Height = 160 };
            for (int c = 0; c < 6; c++) patchGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 4; r++) patchGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            for (int i = 0; i < patches.Length; i++)
            {
                Border pCell = new Border
                {
                    Background = new SolidColorBrush(patches[i]),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(20, 22, 26)),
                    BorderThickness = new Thickness(3)
                };
                Grid.SetRow(pCell, i / 6);
                Grid.SetColumn(pCell, i % 6);
                patchGrid.Children.Add(pCell);
            }

            sp.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                BorderBrush = new SolidColorBrush(Color.FromRgb(65, 72, 86)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(20, 22, 26)),
                Child = patchGrid
            });

            return sp;
        }

        private UIElement BuildGrayscaleSteps()
        {
            int[] steps = new int[] { 0, 3, 6, 10, 15, 22, 30, 40, 50, 60, 70, 80, 90, 95, 100 };
            Grid grid = new Grid { Margin = new Thickness(0, 0, 0, 20), Height = 96 };
            for (int i = 0; i < steps.Length; i++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                byte v = (byte)Math.Round(steps[i] * 2.55);
                Border cell = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(v, v, v)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(48, 52, 60)),
                    BorderThickness = new Thickness(0.5)
                };
                TextBlock lbl = new TextBlock
                {
                    Text = steps[i] + "%",
                    Foreground = new SolidColorBrush(steps[i] >= 55 ? Color.FromRgb(18, 18, 22) : Color.FromRgb(230, 232, 238)),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                cell.Child = lbl;
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
            return new Border
            {
                CornerRadius = new CornerRadius(10),
                ClipToBounds = true,
                BorderBrush = new SolidColorBrush(Color.FromRgb(65, 72, 86)),
                BorderThickness = new Thickness(1),
                Child = grid,
                Margin = new Thickness(0, 0, 0, 18)
            };
        }

        private UIElement BuildColorGradients()
        {
            Color[] colors = new Color[]
            {
                Color.FromRgb(239, 68, 68),
                Color.FromRgb(34, 197, 94),
                Color.FromRgb(59, 130, 246),
                Color.FromRgb(234, 179, 8)
            };
            StackPanel stack = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
            foreach (Color c in colors)
            {
                Border bar = new Border
                {
                    Height = 28,
                    CornerRadius = new CornerRadius(6),
                    Margin = new Thickness(0, 0, 0, 6),
                    Background = new LinearGradientBrush(Color.FromRgb(0, 0, 0), c, 0)
                };
                stack.Children.Add(bar);
            }
            return stack;
        }

        private UIElement BuildReadabilitySamples()
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 14) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border darkCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(16, 18, 22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 58, 70)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18)
            };
            StackPanel ds = new StackPanel();
            ds.Children.Add(new TextBlock
            {
                Text = "Karanlık Ortam / Gece Okuma Testi",
                Foreground = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });
            ds.Children.Add(new TextBlock
            {
                Text = "Koyu arka plan üzerinde düşük parlaklık ve sıcak renk sıcaklığı göz yorgunluğunu azaltırken gölgelerdeki detayları korur. Gri tonlu alt satırlar rahatça seçilebilmelidir.",
                Foreground = new SolidColorBrush(Color.FromRgb(176, 184, 198)),
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19
            });
            ds.Children.Add(new TextBlock
            {
                Text = "İnce detay satırı (#64748B) — Parla Kalibrasyon Kontrolü",
                Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139)),
                FontSize = 11.5,
                Margin = new Thickness(0, 8, 0, 0)
            });
            darkCard.Child = ds;
            Grid.SetColumn(darkCard, 0);
            g.Children.Add(darkCard);

            Border lightCard = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 252)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(210, 214, 224)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(18)
            };
            StackPanel ls = new StackPanel();
            ls.Children.Add(new TextBlock
            {
                Text = "Aydınlık Ortam / Beyaz Dengesi Testi",
                Foreground = new SolidColorBrush(Color.FromRgb(17, 24, 39)),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });
            ls.Children.Add(new TextBlock
            {
                Text = "Açık arka planda beyazların gözünüzü kamaştırmadığı ve metnin jilet gibi net göründüğü noktayı bulun. Çok yüksek kontrast ince çizgileri patlatabilir.",
                Foreground = new SolidColorBrush(Color.FromRgb(55, 65, 81)),
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19
            });
            ls.Children.Add(new TextBlock
            {
                Text = "İnce detay satırı (#94A3B8) — Beyaz Kırpılma Kontrolü",
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                FontSize = 11.5,
                Margin = new Thickness(0, 8, 0, 0)
            });
            lightCard.Child = ls;
            Grid.SetColumn(lightCard, 2);
            g.Children.Add(lightCard);

            return g;
        }
    }
}
