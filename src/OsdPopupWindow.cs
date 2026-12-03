using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DisplayDimmer
{
    internal enum OsdMetricKind
    {
        Brightness,
        Contrast,
        Temperature,
        Reset,
        Mode,
        Input
    }

    /// <summary>
    /// Compact, click-through, non-activating bottom-right OSD popup displayed when brightness,
    /// contrast, or temperature changes via global hotkeys or tray wheel shortcuts while the main panel is hidden.
    /// </summary>
    internal class OsdPopupWindow : Window
    {
        private TarusPalette _pal;
        private double _opacityFactor;
        private readonly DispatcherTimer _hideTimer;

        private readonly Border _card;
        private readonly Grid _topRow;
        private readonly Path _iconPath;
        private readonly TextBlock _titleText;
        private readonly TextBlock _targetText;
        private readonly TextBlock _detailText;
        private readonly TextBlock _valueText;
        private readonly Border _trackBorder;
        private readonly Border _fillBorder;
        private readonly Grid _barGrid;

        public OsdPopupWindow(TarusPalette pal, double opacityFactor)
        {
            _pal = pal ?? TarusPalette.Create("dark", "");
            _opacityFactor = Math.Max(0.45, Math.Min(1.0, opacityFactor));

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = false;
            Focusable = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 312;
            Height = 84;
            SizeToContent = SizeToContent.Manual;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = TarusPalette.UiFont;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
            _hideTimer.Tick += delegate
            {
                _hideTimer.Stop();
                Hide();
            };

            _card = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(6),
                Padding = new Thickness(13, 10, 13, 10),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 14,
                    ShadowDepth = 2,
                    Opacity = 0.36
                }
            };

            StackPanel stack = new StackPanel();

            _topRow = new Grid { Height = 19, Margin = new Thickness(0, 0, 0, 2) };
            _topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _iconPath = new Path
            {
                Width = 15,
                Height = 15,
                Stretch = Stretch.Uniform,
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            Grid.SetColumn(_iconPath, 0);
            _topRow.Children.Add(_iconPath);

            _titleText = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _targetText = new TextBlock { Visibility = Visibility.Collapsed };
            Grid.SetColumn(_titleText, 1);
            _topRow.Children.Add(_titleText);

            _valueText = new TextBlock
            {
                FontFamily = TarusPalette.MonoFont,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            Grid.SetColumn(_valueText, 2);
            _topRow.Children.Add(_valueText);

            stack.Children.Add(_topRow);

            _detailText = new TextBlock
            {
                Height = 15,
                FontSize = 11,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(23, 0, 0, 7)
            };
            stack.Children.Add(_detailText);

            _barGrid = new Grid { Height = 6 };
            _trackBorder = new Border
            {
                CornerRadius = new CornerRadius(3),
                Height = 6
            };
            _fillBorder = new Border
            {
                CornerRadius = new CornerRadius(3),
                Height = 6,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0
            };
            _barGrid.Children.Add(_trackBorder);
            _barGrid.Children.Add(_fillBorder);
            stack.Children.Add(_barGrid);

            _card.Child = stack;
            Content = _card;

            SourceInitialized += delegate
            {
                ApplyClickThroughStyle();
            };

            UpdateTheme(_pal, _opacityFactor);
        }

        public void UpdateTheme(TarusPalette pal, double opacityFactor)
        {
            _pal = pal ?? _pal;
            _opacityFactor = Math.Max(0.45, Math.Min(1.0, opacityFactor));

            Color bg = _pal.WindowBg;
            byte a = (byte)Math.Round(255.0 * Math.Max(0.72, Math.Min(0.98, _opacityFactor)));
            _card.Background = new SolidColorBrush(Color.FromArgb(a, bg.R, bg.G, bg.B));
            _card.BorderBrush = new SolidColorBrush(_pal.WindowBorder);

            _titleText.Foreground = new SolidColorBrush(_pal.TextWhite);
            _targetText.Foreground = new SolidColorBrush(_pal.TextMuted);
            _detailText.Foreground = new SolidColorBrush(_pal.TextMuted);
            _valueText.Foreground = new SolidColorBrush(_pal.TextWhite);
            _trackBorder.Background = new SolidColorBrush(_pal.CardBorder);
        }

        public void ShowMetric(OsdMetricKind kind, string label, string targetLabel, string valueText, double fraction)
        {
            ShowMetric(kind, label, targetLabel, valueText, null, fraction);
        }

        public void ShowMetric(OsdMetricKind kind, string label, string targetLabel, string valueText, string detailText, double fraction)
        {
            fraction = Math.Max(0.0, Math.Min(1.0, fraction));

            _titleText.Text = label ?? "";
            string sub = !string.IsNullOrEmpty(detailText) ? detailText : (targetLabel ?? "");
            _detailText.Text = sub;
            _detailText.Visibility = string.IsNullOrEmpty(sub) ? Visibility.Hidden : Visibility.Visible;
            _valueText.Text = valueText ?? "";

            string iconData;
            Brush fillBrush;
            Color iconColor = _pal.Accent;

            switch (kind)
            {
                case OsdMetricKind.Contrast:
                    iconData = "M8,2 A6,6 0 1,0 8,14 A6,6 0 1,0 8,2 Z M8,2 L8,14";
                    fillBrush = new SolidColorBrush(_pal.Accent);
                    break;
                case OsdMetricKind.Temperature:
                    iconData = "M8,2 A2,2 0 0,0 6,4 L6,9.2 A3.2,3.2 0 1,0 10,9.2 L10,4 A2,2 0 0,0 8,2 Z M8,7.5 L8,11";
                    LinearGradientBrush tempGrad = new LinearGradientBrush();
                    tempGrad.StartPoint = new Point(0, 0.5);
                    tempGrad.EndPoint = new Point(1, 0.5);
                    tempGrad.GradientStops.Add(new GradientStop(Color.FromRgb(251, 146, 60), 0.0));
                    tempGrad.GradientStops.Add(new GradientStop(Color.FromRgb(248, 250, 252), 0.5));
                    tempGrad.GradientStops.Add(new GradientStop(Color.FromRgb(96, 165, 250), 1.0));
                    fillBrush = tempGrad;
                    iconColor = fraction < 0.45
                        ? Color.FromRgb(251, 146, 60)
                        : (fraction > 0.55 ? Color.FromRgb(96, 165, 250) : _pal.TextWhite);
                    break;
                case OsdMetricKind.Reset:
                    iconData = "M3,8 A5,5 0 1,1 4.8,11.8 M3,4 L3,8 L7,8";
                    fillBrush = new SolidColorBrush(_pal.Accent);
                    break;
                case OsdMetricKind.Mode:
                    iconData = "M8,2 L14.5,5.5 L8,9 L1.5,5.5 Z M1.5,8.5 L8,12 L14.5,8.5";
                    fillBrush = new SolidColorBrush(_pal.Accent);
                    break;
                case OsdMetricKind.Input:
                    iconData = "M2,3 L14,3 L14,11 L2,11 Z M6,11 L6,13.5 M10,11 L10,13.5 M4.5,13.5 L11.5,13.5";
                    fillBrush = new SolidColorBrush(_pal.Accent);
                    break;
                default: // Brightness
                    iconData = "M8,5 A3,3 0 1,0 8,11 A3,3 0 1,0 8,5 Z M8,1.5 L8,3 M8,13 L8,14.5 M1.5,8 L3,8 M13,8 L14.5,8 M3.4,3.4 L4.5,4.5 M11.5,11.5 L12.6,12.6 M12.6,3.4 L11.5,4.5 M4.5,11.5 L3.4,12.6";
                    fillBrush = new SolidColorBrush(_pal.Accent);
                    break;
            }

            _iconPath.Data = Geometry.Parse(iconData);
            _iconPath.Stroke = new SolidColorBrush(iconColor);
            _fillBorder.Background = fillBrush;

            if (!IsVisible)
            {
                Show();
                ApplyClickThroughStyle();
            }
            PositionBottomRight();

            double trackWidth = _barGrid.ActualWidth > 0 ? _barGrid.ActualWidth : 272.0;
            _fillBorder.Width = Math.Max(4.0, trackWidth * fraction);

            _hideTimer.Stop();
            _hideTimer.Start();
        }

        private void ApplyClickThroughStyle()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TRANSPARENT
                     | NativeMethods.WS_EX_LAYERED
                     | NativeMethods.WS_EX_TOOLWINDOW
                     | NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
        }

        private void PositionBottomRight()
        {
            UpdateLayout();
            try
            {
                Forms.Screen scr = Forms.Screen.FromPoint(Forms.Cursor.Position);
                PresentationSource source = PresentationSource.FromVisual(this);
                double dpiX = (source != null && source.CompositionTarget != null) ? source.CompositionTarget.TransformToDevice.M11 : 1.0;
                double dpiY = (source != null && source.CompositionTarget != null) ? source.CompositionTarget.TransformToDevice.M22 : 1.0;

                double workRight = scr.WorkingArea.Right / dpiX;
                double workBottom = scr.WorkingArea.Bottom / dpiY;
                double w = ActualWidth > 0 ? ActualWidth : Width;
                double h = ActualHeight > 0 ? ActualHeight : 68;

                Left = workRight - w - 10;
                Top = workBottom - h - 10;
                return;
            }
            catch { }

            Rect wa = SystemParameters.WorkArea;
            double fw = ActualWidth > 0 ? ActualWidth : Width;
            double fh = ActualHeight > 0 ? ActualHeight : 68;
            Left = wa.Right - fw - 10;
            Top = wa.Bottom - fh - 10;
        }
    }
}
