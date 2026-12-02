using System;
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
            System.Drawing.Color glyphColor = IsLightTaskbar()
                ? System.Drawing.Color.FromArgb(255, 24, 24, 24)
                : System.Drawing.Color.FromArgb(255, 245, 245, 245);

            // Provide crisp native sizes with zero outer padding so NotifyIcon renders full-size on every DPI
            int[] sizes = new int[] { 16, 20, 24, 32, 40, 48, 64 };
            using (MemoryStream icoStream = BuildMultiSizeIconStream(sizes, delegate(int s)
            {
                return RenderGlyphBitmap(s, glyphColor, 0.0f);
            }))
            {
                icoStream.Position = 0;
                using (Icon temp = new Icon(icoStream))
                {
                    return (Icon)temp.Clone();
                }
            }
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
