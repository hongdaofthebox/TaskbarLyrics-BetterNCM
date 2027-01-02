using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace TaskbarLyricsColorOnly
{
    public static class Native
    {
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;
        public const uint SWP_HIDEWINDOW = 0x0080;
        public const uint SWP_NOOWNERZORDER = 0x0200;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int index, int value);
    }

    public sealed class LyricState
    {
        public string Primary = " ";
        public string Secondary = " ";
        public int ActiveOffset = -1;
        public int ActiveLength = 0;
        public int ActiveProgress = 0;
        public int Effect = 0;
        public long ColorPrimary = unchecked((long)0xFFFFFFFFu);
        public long ColorSecondary = unchecked((long)0xFFFFFFFFu);
        public string FontFamily = "yyb";
        public double SizePrimary = 18;
        public double SizeSecondary = 14;
        public int WeightPrimary = 500;
        public int WeightSecondary = 400;
        public int SlopePrimary = 0;
        public int SlopeSecondary = 0;
        public double LineSpacing = 0;

        public LyricState Clone()
        {
            return (LyricState)MemberwiseClone();
        }
    }

    public static class Shared
    {
        public static readonly object Gate = new object();
        private static LyricState state = new LyricState();
        private static long version = 1;
        private static int renderCount;

        public static void Update(Dictionary<string, object> d)
        {
            lock (Gate)
            {
                state.Primary = Str(d, "primary", state.Primary);
                state.Secondary = Str(d, "secondary", state.Secondary);
                state.ActiveOffset = Int(d, "activeOffset", state.ActiveOffset);
                state.ActiveLength = Int(d, "activeLength", state.ActiveLength);
                state.ActiveProgress = Int(d, "activeProgress", state.ActiveProgress);
                state.Effect = Int(d, "effect", state.Effect);
                state.ColorPrimary = Long(d, "colorPrimary", state.ColorPrimary);
                state.ColorSecondary = Long(d, "colorSecondary", state.ColorSecondary);
                state.FontFamily = Str(d, "fontFamily", state.FontFamily);
                state.SizePrimary = Double(d, "sizePrimary", state.SizePrimary);
                state.SizeSecondary = Double(d, "sizeSecondary", state.SizeSecondary);
                state.WeightPrimary = Int(d, "weightPrimary", state.WeightPrimary);
                state.WeightSecondary = Int(d, "weightSecondary", state.WeightSecondary);
                state.SlopePrimary = Int(d, "slopePrimary", state.SlopePrimary);
                state.SlopeSecondary = Int(d, "slopeSecondary", state.SlopeSecondary);
                state.LineSpacing = Double(d, "lineSpacing", state.LineSpacing);
                version++;
                Monitor.PulseAll(Gate);
            }
        }

        public static LyricState Snapshot(out long ver)
        {
            lock (Gate)
            {
                ver = version;
                return state.Clone();
            }
        }

        public static long Version
        {
            get { lock (Gate) { return version; } }
        }

        public static void NoteRender()
        {
            Interlocked.Increment(ref renderCount);
        }

        public static int RenderCount { get { return renderCount; } }

        private static string Str(Dictionary<string, object> d, string key, string fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null) return Convert.ToString(v, CultureInfo.InvariantCulture);
            return fallback;
        }

        private static int Int(Dictionary<string, object> d, string key, int fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        private static long Long(Dictionary<string, object> d, string key, long fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }

        private static double Double(Dictionary<string, object> d, string key, double fallback)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null)
            {
                try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { }
            }
            return fallback;
        }
    }

    public static class Log
    {
        private static readonly object Gate = new object();
        public static string Path = "";
        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    if (string.IsNullOrEmpty(Path)) return;
                    var info = new FileInfo(Path);
                    if (info.Exists && info.Length > 1024 * 1024)
                    {
                        string old = Path + ".old";
                        try { File.Delete(old); } catch { }
                        try { File.Move(Path, old); } catch { }
                    }
                    File.AppendAllText(Path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine, new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }

    public static class StateServer
    {
        private static HttpListener listener;
        private static JavaScriptSerializer serializer = new JavaScriptSerializer();

        public static void Start(int port)
        {
            listener = new HttpListener();
            listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
            listener.Start();
            var thread = new Thread(Loop);
            thread.IsBackground = true;
            thread.Start();
            Log.Write("State server listening on " + port);
        }

        private static void Loop()
        {
            while (listener.IsListening)
            {
                HttpListenerContext ctx;
                try { ctx = listener.GetContext(); }
                catch { break; }
                ThreadPool.QueueUserWorkItem(Handle, ctx);
            }
        }

        private static void Handle(object state)
        {
            HttpListenerContext ctx = (HttpListenerContext)state;
            try
            {
                var req = ctx.Request;
                var resp = ctx.Response;
                resp.Headers["Access-Control-Allow-Origin"] = "*";
                resp.Headers["Access-Control-Allow-Headers"] = "*";
                resp.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
                resp.Headers["Cache-Control"] = "no-store";
                if (req.HttpMethod == "OPTIONS")
                {
                    resp.StatusCode = 204;
                    resp.Close();
                    return;
                }
                string body;
                if (req.Url.AbsolutePath == "/state" && req.HttpMethod == "POST")
                {
                    using (var reader = new StreamReader(req.InputStream, Encoding.UTF8))
                        body = reader.ReadToEnd();
                    var dict = serializer.Deserialize<Dictionary<string, object>>(body);
                    if (dict == null) dict = new Dictionary<string, object>();
                    Shared.Update(dict);
                    body = "{\"ok\":true}";
                }
                else if (req.Url.AbsolutePath == "/health")
                {
                    body = "{\"ok\":true,\"service\":\"TaskbarLyricsColorOnly\",\"pid\":" + System.Diagnostics.Process.GetCurrentProcess().Id + ",\"renders\":" + Shared.RenderCount + "}";
                }
                else
                {
                    resp.StatusCode = 404;
                    body = "{\"error\":\"not found\"}";
                }
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                resp.ContentType = "application/json; charset=utf-8";
                resp.ContentLength64 = bytes.Length;
                resp.OutputStream.Write(bytes, 0, bytes.Length);
                resp.Close();
            }
            catch (Exception ex)
            {
                Log.Write("State server error: " + ex.Message);
                try { ctx.Response.Abort(); } catch { }
            }
        }
    }

    public sealed class OverlayElement : FrameworkElement
    {
        private string lastLoggedKey = "";
        private string lastLineKey = "";
        private double targetShift = 0;
        private double smoothedShift = 0;
        private DateTime lastRenderTime = DateTime.MinValue;
        private bool needsAnimation = false;

        public bool NeedsAnimation { get { return needsAnimation; } }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 2 || height <= 2) { needsAnimation = false; return; }
            long version;
            LyricState s = Shared.Snapshot(out version);
            Shared.NoteRender();
            string primary = s.Primary ?? "";
            if (primary.Length == 0) { needsAnimation = false; return; }
            // With the highlight disabled the native TaskbarLyrics window owns
            // both lines; drawing here too would double-render them.
            if (s.Effect <= 0) { needsAnimation = false; return; }

            FontFamily family;
            try { family = new FontFamily(s.FontFamily); }
            catch { family = new FontFamily("Microsoft YaHei UI"); }
            FontWeight weight = FontWeight.FromOpenTypeWeight(Math.Max(1, Math.Min(999, s.WeightPrimary)));
            FontStyle style = s.SlopePrimary == 2 ? FontStyles.Italic : s.SlopePrimary == 1 ? FontStyles.Oblique : FontStyles.Normal;
            Typeface face = new Typeface(family, style, weight, FontStretches.Normal);
            CultureInfo culture = CultureInfo.GetCultureInfo("zh-CN");
            double dpi = 1.0;
            try { dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip; } catch { }

            bool active = s.Effect > 0 && s.ActiveOffset >= 0 && s.ActiveLength > 0 &&
                s.ActiveOffset + s.ActiveLength <= primary.Length;

            Color baseColor = ToColor(s.ColorPrimary);
            Color secondaryColor = ToColor(s.ColorSecondary);
            byte baseAlpha = active ? (byte)Math.Min((int)baseColor.A, 128) : baseColor.A;
            Color dimColor = Color.FromArgb(baseAlpha, baseColor.R, baseColor.G, baseColor.B);

            FormattedText ft;
            try
            {
                ft = new FormattedText(primary, culture, FlowDirection.LeftToRight, face, s.SizePrimary, new SolidColorBrush(dimColor), dpi);
            }
            catch
            {
                face = new Typeface(new FontFamily("Microsoft YaHei UI"), style, weight, FontStretches.Normal);
                ft = new FormattedText(primary, culture, FlowDirection.LeftToRight, face, s.SizePrimary, new SolidColorBrush(dimColor), dpi);
            }

            string secondary = string.IsNullOrEmpty(s.Secondary) ? " " : s.Secondary;
            Typeface face2 = new Typeface(family, s.SlopeSecondary == 2 ? FontStyles.Italic : s.SlopeSecondary == 1 ? FontStyles.Oblique : FontStyles.Normal, FontWeight.FromOpenTypeWeight(Math.Max(1, Math.Min(999, s.WeightSecondary))), FontStretches.Normal);
            FormattedText ft2;
            try { ft2 = new FormattedText(secondary, culture, FlowDirection.LeftToRight, face2, s.SizeSecondary, new SolidColorBrush(secondaryColor), dpi); }
            catch { ft2 = new FormattedText(" ", culture, FlowDirection.LeftToRight, face2, s.SizeSecondary, Brushes.Transparent, dpi); }

            double margin = (height - ft.Height - ft2.Height - s.LineSpacing) / 2.0;
            if (margin < 0) margin = 0;
            Point origin = new Point((width - ft.Width) / 2.0, margin);

            // Visual (ink) bounds of the normal primary line.
            Rect fullInk = new Rect(origin.X, origin.Y, Math.Max(1, ft.Width), Math.Max(1, ft.Height));
            try
            {
                Geometry fullGeometry = ft.BuildHighlightGeometry(origin, 0, primary.Length);
                if (fullGeometry != null && !fullGeometry.IsEmpty()) fullInk = fullGeometry.Bounds;
            }
            catch { }

            // The translation is drawn by this overlay too. Compute where its
            // visible ink centre is relative to its own draw origin.
            double secondaryInkCenter = ft2.Width / 2.0;
            try
            {
                Geometry secondaryGeometry = ft2.BuildHighlightGeometry(new Point(0, 0), 0, secondary.Length);
                if (secondaryGeometry != null && !secondaryGeometry.IsEmpty())
                {
                    Rect sb = secondaryGeometry.Bounds;
                    secondaryInkCenter = sb.Left + sb.Width / 2.0;
                }
            }
            catch { }

            FormattedText activeText = null;
            FormattedText activeLargeText = null;
            Point activeOrigin = new Point();
            Point activeLargeOrigin = new Point();
            Rect activeBounds = Rect.Empty;
            Rect activeSoloInk = Rect.Empty;
            const double activeScale = 1.08;

            if (active)
            {
                try
                {
                    string activeString = primary.Substring(s.ActiveOffset, s.ActiveLength);
                    activeText = new FormattedText(activeString, culture, FlowDirection.LeftToRight, face, s.SizePrimary, new SolidColorBrush(baseColor), dpi);
                    Geometry rangeGeometry = ft.BuildHighlightGeometry(origin, s.ActiveOffset, s.ActiveLength);
                    Geometry soloGeometry = activeText.BuildHighlightGeometry(new Point(0, 0), 0, activeString.Length);
                    if (rangeGeometry != null && !rangeGeometry.IsEmpty() && soloGeometry != null && !soloGeometry.IsEmpty())
                    {
                        Rect rangeBounds = rangeGeometry.Bounds;
                        activeSoloInk = soloGeometry.Bounds;
                        activeOrigin = new Point(rangeBounds.Left - activeSoloInk.Left, rangeBounds.Top - activeSoloInk.Top);
                        activeBounds = new Rect(
                            activeOrigin.X + activeSoloInk.Left,
                            activeOrigin.Y + activeSoloInk.Top,
                            Math.Max(0.1, activeSoloInk.Width),
                            Math.Max(0.1, activeSoloInk.Height));
                        // Rasterise the enlarged word directly at its larger font
                        // size instead of scaling a pre-rasterised glyph. This
                        // keeps DirectWrite edges crisp and avoids a fuzzy halo.
                        activeLargeText = new FormattedText(activeString, culture, FlowDirection.LeftToRight, face, s.SizePrimary * activeScale, new SolidColorBrush(baseColor), dpi);
                        Geometry largeGeometry = activeLargeText.BuildHighlightGeometry(new Point(0, 0), 0, activeString.Length);
                        if (largeGeometry != null && !largeGeometry.IsEmpty())
                        {
                            Rect lb = largeGeometry.Bounds;
                            double acx = activeBounds.Left + activeBounds.Width / 2.0;
                            double baselineY = activeOrigin.Y + activeText.Baseline;
                            activeLargeOrigin = new Point(
                                acx - (lb.Left + lb.Width / 2.0),
                                baselineY - activeLargeText.Baseline);
                        }
                        else
                        {
                            activeLargeText = null;
                        }
                    }
                }
                catch { activeText = null; activeLargeText = null; activeBounds = Rect.Empty; }
            }

            // Draw the dim base primary line. When a word is enlarged, cut the
            // original unscaled copy out underneath it; otherwise the moved
            // glyphs of the enlarged word leave a visible double-image ghost.
            if (activeText != null && !activeBounds.IsEmpty)
            {
                Rect cutout = activeBounds;
                cutout.Inflate(0.8, 0.8);
                Geometry outsideActive = new CombinedGeometry(
                    GeometryCombineMode.Exclude,
                    new RectangleGeometry(new Rect(0, 0, width, height)),
                    new RectangleGeometry(cutout));
                dc.PushClip(outsideActive);
                dc.DrawText(ft, origin);
                dc.Pop();
            }
            else
            {
                dc.DrawText(ft, origin);
            }

            // Keep the translation optically centred on the unscaled primary
            // line. Enlarging one word must not make the translation slide.
            double visualCenter = fullInk.Left + fullInk.Width / 2.0;
            targetShift = visualCenter - width / 2.0;
            string lineKey = primary + "\u0001" + secondary;
            if (lineKey != lastLineKey)
            {
                lastLineKey = lineKey;
                smoothedShift = targetShift;
            }
            else
            {
                smoothedShift = targetShift;
            }
            needsAnimation = false;

            // Draw the translation at the smoothed visual centre of the primary.
            double secondaryX = width / 2.0 + smoothedShift - secondaryInkCenter;
            double secondaryY = margin + ft.Height + s.LineSpacing;
            dc.DrawText(ft2, new Point(secondaryX, secondaryY));

            // Restore the original enlarged + soft-shadow highlight on the active
            // range, but keep the normal colour-only dimming of everything else.
            if (activeLargeText != null && !activeBounds.IsEmpty)
            {
                // One faint lower shadow only; the old six-layer halo made the
                // glyph edges look dirty, especially on the light taskbar.
                activeLargeText.SetForegroundBrush(new SolidColorBrush(Color.FromArgb(20, 0, 0, 0)));
                dc.DrawText(activeLargeText, new Point(activeLargeOrigin.X, activeLargeOrigin.Y + 1.0));
                activeLargeText.SetForegroundBrush(new SolidColorBrush(Color.FromArgb(baseColor.A, baseColor.R, baseColor.G, baseColor.B)));
                dc.DrawText(activeLargeText, activeLargeOrigin);
            }

            string logKey = width + "x" + height + "|" + s.ActiveOffset + "|" + s.ActiveLength + "|" + s.Effect + "|" + primary;
            if (logKey != lastLoggedKey)
            {
                lastLoggedKey = logKey;
                Log.Write("render " + width + "x" + height + " margin=" + margin.ToString("0.00", CultureInfo.InvariantCulture) +
                    " pW=" + ft.Width.ToString("0.00", CultureInfo.InvariantCulture) + " pH=" + ft.Height.ToString("0.00", CultureInfo.InvariantCulture) +
                    " sH=" + ft2.Height.ToString("0.00", CultureInfo.InvariantCulture) + " origin=" + origin.X.ToString("0.00", CultureInfo.InvariantCulture) + "," + origin.Y.ToString("0.00", CultureInfo.InvariantCulture) +
                    " active=" + active + " offset=" + s.ActiveOffset + " len=" + s.ActiveLength +
                    " shift=" + smoothedShift.ToString("0.00", CultureInfo.InvariantCulture) +
                    " target=" + targetShift.ToString("0.00", CultureInfo.InvariantCulture) + " text=" + primary);
            }
        }

        private static Color ToColor(long argb)
        {
            uint v = unchecked((uint)argb);
            return Color.FromArgb((byte)((v >> 24) & 0xFF), (byte)((v >> 16) & 0xFF), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
        }
    }

    public sealed class OverlayWindow : Window
    {
        private OverlayElement element = new OverlayElement();
        private DispatcherTimer timer;
        private IntPtr hwnd;
        private int lastW = -1, lastH = -1;
        private bool overlayShown = false;

        public OverlayWindow()
        {
            Title = "TaskbarLyricsColorOverlay";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Focusable = false;
            IsHitTestVisible = false;
            ResizeMode = ResizeMode.NoResize;
            Width = 1;
            Height = 1;
            Left = -10000;
            Top = -10000;
            Content = element;
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            hwnd = new WindowInteropHelper(this).Handle;
            int ex = Native.GetWindowLong(hwnd, -20);
            ex |= 0x00000020 | 0x00000080 | 0x08000000;
            Native.SetWindowLong(hwnd, -20, ex);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            timer = new DispatcherTimer(DispatcherPriority.Render);
            timer.Interval = TimeSpan.FromMilliseconds(50);
            timer.Tick += Pulse;
            timer.Start();
            Log.Write("Overlay window loaded.");
        }

        private void Pulse(object sender, EventArgs e)
        {
            IntPtr target = Native.FindWindow("taskbar_lyrics", null);
            if (target == IntPtr.Zero || !Native.IsWindowVisible(target))
            {
                if (overlayShown)
                {
                    Native.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_HIDEWINDOW | Native.SWP_NOOWNERZORDER);
                    overlayShown = false;
                }
                return;
            }
            Native.RECT rect;
            if (!Native.GetWindowRect(target, out rect)) return;
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w <= 0 || h <= 0) return;
            Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, rect.Left, rect.Top, w, h, Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOOWNERZORDER);
            overlayShown = true;
            if (w != lastW || h != lastH)
            {
                lastW = w;
                lastH = h;
                element.InvalidateVisual();
            }
            // Invalidate at a modest rate while lyrics are changing; the state server bumps Version per update.
            if (Shared.Version != lastRenderedVersion)
            {
                lastRenderedVersion = Shared.Version;
                element.InvalidateVisual();
            }
            else if (element.NeedsAnimation)
            {
                // Keep rendering while the translation eases toward a newly
                // enlarged active word, even when no new lyric state arrived.
                element.InvalidateVisual();
            }
        }

        private long lastRenderedVersion = -1;
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "TaskbarLyricsColorOnlyOverlay_Mutex", out created))
            {
                if (!created) return;
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                Log.Path = System.IO.Path.Combine(baseDir, "overlay.log");
                try
                {
                    StateServer.Start(62335);
                    var app = new Application();
                    app.Run(new OverlayWindow());
                }
                catch (Exception ex)
                {
                    Log.Write("Fatal: " + ex.ToString());
                }
            }
        }
    }
}
