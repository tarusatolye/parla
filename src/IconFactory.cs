using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DisplayDimmer
{
    internal static class IconFactory
    {
        private const string LogoResourceName = "Parla.logo.png";

        private static Bitmap LoadSourceLogo()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(LogoResourceName))
            {
                if (stream != null)
                {
                    using (Image img = Image.FromStream(stream))
                    {
                        return new Bitmap(img);
                    }
                }
            }

            // Fallback to adjacent assets\logo.png if running outside embedded build
            string baseDir = Path.GetDirectoryName(asm.Location);
            string[] candidates = new string[]
            {
                Path.Combine(baseDir, "logo.png"),
                Path.Combine(baseDir, "..", "assets", "logo.png")
            };
            foreach (string path in candidates)
            {
                if (File.Exists(path))
                {
                    using (Image img = Image.FromFile(path))
                    {
                        return new Bitmap(img);
                    }
                }
            }

            // Last-resort empty bitmap
            return new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }

        public static bool IsLightTaskbar()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SystemUsesLightTheme");
                        if (val != null)
                        {
                            return Convert.ToInt32(val) == 1;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static Rectangle GetTrimmedContentBounds(Bitmap src)
        {
            int minX = src.Width;
            int minY = src.Height;
            int maxX = -1;
            int maxY = -1;

            for (int y = 0; y < src.Height; y++)
            {
                for (int x = 0; x < src.Width; x++)
                {
                    if (src.GetPixel(x, y).A > 12)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                return new Rectangle(0, 0, src.Width, src.Height);
            }
            return new Rectangle(minX, minY, (maxX - minX) + 1, (maxY - minY) + 1);
        }

        private static Rectangle FitAspectCentered(Rectangle area, int srcW, int srcH)
        {
            if (srcW <= 0 || srcH <= 0) return area;
            double scale = Math.Min((double)area.Width / srcW, (double)area.Height / srcH);
            int w = Math.Max(1, (int)Math.Round(srcW * scale));
            int h = Math.Max(1, (int)Math.Round(srcH * scale));
            int x = area.X + (area.Width - w) / 2;
            int y = area.Y + (area.Height - h) / 2;
            return new Rectangle(x, y, w, h);
        }

        /// <summary>
        /// Renders the transparent silhouette logo tinted to the specified color (e.g. white on dark UI, black on light taskbar).
        /// </summary>
        public static Bitmap RenderGlyphBitmap(int size, System.Drawing.Color tintColor, float paddingRatio)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Bitmap src = LoadSourceLogo())
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(System.Drawing.Color.Transparent);

                Rectangle srcBounds = GetTrimmedContentBounds(src);
                int pad = (int)Math.Round(size * paddingRatio);
                Rectangle avail = new Rectangle(pad, pad, Math.Max(1, size - pad * 2), Math.Max(1, size - pad * 2));
                Rectangle destRect = FitAspectCentered(avail, srcBounds.Width, srcBounds.Height);

                DrawTintedImage(g, src, srcBounds, destRect, tintColor);
            }
            return bmp;
        }

        /// <summary>
        /// Renders the app icon (.ico) with a sleek minimalist dark squircle backdrop and bold edge-filling white logo inside
        /// so it appears large and sharp on Windows Taskbar, Desktop, and Explorer.
        /// </summary>
        public static Bitmap RenderAppBadgeBitmap(int size)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Bitmap src = LoadSourceLogo())
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(System.Drawing.Color.Transparent);

                float s = size;
                float pad = s <= 24 ? 0f : 0.5f;
                float radius = s * 0.22f;
                RectangleF bgRect = new RectangleF(pad, pad, s - pad * 2f, s - pad * 2f);

                using (GraphicsPath bgPath = CreateRoundedRect(bgRect, radius))
                {
                    using (System.Drawing.Drawing2D.LinearGradientBrush bgBrush = new System.Drawing.Drawing2D.LinearGradientBrush(
                        new PointF(0, 0),
                        new PointF(s, s),
                        System.Drawing.Color.FromArgb(255, 33, 36, 41),
                        System.Drawing.Color.FromArgb(255, 21, 23, 27)))
                    {
                        g.FillPath(bgBrush, bgPath);
                    }

                    using (System.Drawing.Pen borderPen = new System.Drawing.Pen(
                        System.Drawing.Color.FromArgb(255, 59, 66, 78), Math.Max(1.0f, s * 0.025f)))
                    {
                        g.DrawPath(borderPen, bgPath);
                    }
                }

                Rectangle srcBounds = GetTrimmedContentBounds(src);
                int innerPad = (int)Math.Round(s * 0.08f);
                Rectangle avail = new Rectangle(innerPad, innerPad, Math.Max(1, size - innerPad * 2), Math.Max(1, size - innerPad * 2));
                Rectangle logoRect = FitAspectCentered(avail, srcBounds.Width, srcBounds.Height);

                DrawTintedImage(g, src, srcBounds, logoRect, System.Drawing.Color.FromArgb(255, 248, 248, 250));
            }
            return bmp;
        }

        private static void DrawTintedImage(Graphics g, Bitmap src, Rectangle srcRect, Rectangle destRect, System.Drawing.Color tint)
        {
            // Map all RGB pixels to tint color while preserving original alpha channel exactly
            float r = tint.R / 255f;
            float gr = tint.G / 255f;
            float b = tint.B / 255f;

            ColorMatrix cm = new ColorMatrix(new float[][]
            {
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { r, gr, b, 0, 1 }
            });

            using (ImageAttributes attrs = new ImageAttributes())
            {
                attrs.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                attrs.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(src, destRect, srcRect.X, srcRect.Y, srcRect.Width, srcRect.Height, GraphicsUnit.Pixel, attrs);
            }
        }

        public static Icon CreateTrayIcon(int size)
        {
            return (Icon)GetCachedBrightnessTrayIcon(100).Clone();
        }

        private static readonly object _trayCacheLock = new object();
        private static readonly Dictionary<string, Icon> _trayIconCache = new Dictionary<string, Icon>();

        public static int GetBrightnessRayCount(int percent)
        {
            int p = Math.Max(0, Math.Min(100, percent));
            if (p <= 5) return 0;
            if (p <= 25) return 1;
            if (p <= 45) return 2;
            if (p <= 65) return 3;
            if (p <= 85) return 4;
            return 5;
        }

        public static Icon GetCachedBrightnessTrayIcon(int brightnessPercent)
        {
            int rays = GetBrightnessRayCount(brightnessPercent);
            bool lightTaskbar = IsLightTaskbar();
            string key = rays + "_" + (lightTaskbar ? "L" : "D");

            lock (_trayCacheLock)
            {
                Icon cached;
                if (_trayIconCache.TryGetValue(key, out cached) && cached != null)
                {
                    return cached;
                }

                System.Drawing.Color glyphColor = lightTaskbar
                    ? System.Drawing.Color.FromArgb(255, 24, 24, 24)
                    : System.Drawing.Color.FromArgb(255, 245, 245, 245);

                // Multi-size native tray icon filling nearly full frame so it matches Windows system tray icon scale
                int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64 };
                using (MemoryStream icoStream = BuildMultiSizeIconStream(sizes, delegate(int s)
                {
                    return RenderDynamicSunBitmap(s, glyphColor, rays);
                }))
                {
                    icoStream.Position = 0;
                    using (Icon temp = new Icon(icoStream))
                    {
                        cached = (Icon)temp.Clone();
                    }
                }
                _trayIconCache[key] = cached;
                return cached;
            }
        }

        public static Bitmap RenderDynamicSunBitmap(int size, System.Drawing.Color color, int rayCount)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingQuality = CompositingQuality.HighQuality;
                g.Clear(System.Drawing.Color.Transparent);

                float s = size;
                // Parla signature eclipse + 5-ray sun geometry (matches logo.png)
                float sx = s * 0.415f;
                float sy = s * 0.50f;
                float rs = s * 0.21f;

                float ex = s * 0.695f;
                float ey = s * 0.50f;
                float re = s * 0.255f;
                float rg = s * 0.308f;

                if (rayCount <= 0)
                {
                    // Dark / 0 rays: eclipsed hollow outline only
                    using (System.Drawing.Pen ringPen = new System.Drawing.Pen(
                        System.Drawing.Color.FromArgb(195, color.R, color.G, color.B), Math.Max(1.4f, s * 0.085f)))
                    {
                        g.DrawEllipse(ringPen, ex - re * 0.92f, ey - re * 0.92f, re * 1.84f, re * 1.84f);
                        g.DrawArc(ringPen, sx - rs, sy - rs, rs * 2f, rs * 2f, 95f, 170f);
                    }
                    return bmp;
                }

                // 1. Draw solid sun core on left
                using (System.Drawing.Brush sunBrush = new SolidBrush(color))
                {
                    g.FillEllipse(sunBrush, sx - rs, sy - rs, rs * 2f, rs * 2f);
                }

                // 2. Carve crisp eclipse gap between sun and shadow circle
                g.CompositingMode = CompositingMode.SourceCopy;
                using (System.Drawing.Brush clearBrush = new SolidBrush(System.Drawing.Color.Transparent))
                {
                    g.FillEllipse(clearBrush, ex - rg, ey - rg, rg * 2f, rg * 2f);
                }
                g.CompositingMode = CompositingMode.SourceOver;

                // 3. Draw solid eclipse circle on right
                using (System.Drawing.Brush eclipseBrush = new SolidBrush(color))
                {
                    g.FillEllipse(eclipseBrush, ex - re, ey - re, re * 2f, re * 2f);
                }

                // 4. Draw active Parla sun rays (0..5 rays on left side: top to bottom)
                float strokeW = Math.Max(1.5f, s * 0.09f);
                using (System.Drawing.Pen rayPen = new System.Drawing.Pen(color, strokeW))
                {
                    rayPen.StartCap = LineCap.Round;
                    rayPen.EndCap = LineCap.Round;

                    double[] anglesDeg = new double[] { -90.0, -135.0, 180.0, 135.0, 90.0 };
                    float rInner = s * 0.285f;
                    float rOuter = s * 0.395f;
                    int active = Math.Min(5, rayCount);
                    for (int i = 0; i < active; i++)
                    {
                        double rad = anglesDeg[i] * Math.PI / 180.0;
                        float cos = (float)Math.Cos(rad);
                        float sin = (float)Math.Sin(rad);
                        g.DrawLine(rayPen, sx + cos * rInner, sy + sin * rInner, sx + cos * rOuter, sy + sin * rOuter);
                    }
                }
            }
            return bmp;
        }

        public static ImageSource CreateWpfAppIcon(int size)
        {
            using (Bitmap bmp = RenderAppBadgeBitmap(size))
            {
                return BitmapToFrozenImageSource(bmp);
            }
        }

        private static ImageSource BitmapToFrozenImageSource(Bitmap bmp)
        {
            IntPtr hBitmap = bmp.GetHbitmap();
            try
            {
                BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap(
                    hBitmap,
                    IntPtr.Zero,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally
            {
                DeleteObject(hBitmap);
            }
        }

        public static ImageSource CreateWpfIcon(int size)
        {
            return CreateWpfIcon(size, false);
        }

        public static ImageSource CreateWpfIcon(int size, bool darkGlyph)
        {
            System.Drawing.Color tint = darkGlyph
                ? System.Drawing.Color.FromArgb(255, 15, 23, 42)
                : System.Drawing.Color.FromArgb(255, 245, 247, 250);

            using (Bitmap bmp = RenderGlyphBitmap(size, tint, 0.01f))
            {
                return BitmapToFrozenImageSource(bmp);
            }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private delegate Bitmap IconBitmapRenderer(int size);

        private static MemoryStream BuildMultiSizeIconStream(int[] sizes, IconBitmapRenderer renderer)
        {
            byte[][] pngs = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap bmp = renderer(sizes[i]))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngs[i] = ms.ToArray();
                }
            }

            MemoryStream icoStream = new MemoryStream();
            using (BinaryWriter bw = new BinaryWriter(icoStream, System.Text.Encoding.UTF8, true))
            {
                bw.Write((ushort)0);
                bw.Write((ushort)1);
                bw.Write((ushort)sizes.Length);

                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
                    bw.Write(dim);
                    bw.Write(dim);
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);
                    bw.Write((ushort)32);
                    bw.Write((uint)pngs[i].Length);
                    bw.Write((uint)offset);
                    offset += pngs[i].Length;
                }

                for (int i = 0; i < sizes.Length; i++)
                {
                    bw.Write(pngs[i]);
                }
                bw.Flush();
            }
            return icoStream;
        }

        public static void SaveMultiSizeIco(string outputPath)
        {
            int[] sizes = new int[] { 16, 24, 32, 48, 64, 128, 256 };
            string dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (MemoryStream ms = BuildMultiSizeIconStream(sizes, RenderAppBadgeBitmap))
            {
                File.WriteAllBytes(outputPath, ms.ToArray());
            }
        }
    }
}
