using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CatCursor
{
    internal static class MotionNative
    {
        [StructLayout(LayoutKind.Sequential)] internal struct POINT { public int X; public int Y; }
        [StructLayout(LayoutKind.Sequential)] internal struct SIZE { public int CX; public int CY; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] internal struct BLENDFUNCTION { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)] internal struct BITMAPINFOHEADER { public uint biSize; public int biWidth; public int biHeight; public ushort biPlanes; public ushort biBitCount; public uint biCompression; public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter; public uint biClrUsed; public uint biClrImportant; }
        [StructLayout(LayoutKind.Sequential)] internal struct ICONINFO { [MarshalAs(UnmanagedType.Bool)] public bool fIcon; public int xHotspot; public int yHotspot; public IntPtr hbmMask; public IntPtr hbmColor; }

        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("user32.dll", SetLastError = true)] internal static extern IntPtr CreateIconIndirect(ref ICONINFO ii);
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool SetSystemCursor(IntPtr hcur, uint id);
        [DllImport("user32.dll", SetLastError = true)] internal static extern IntPtr CopyIcon(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] internal static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
        [DllImport("user32.dll")] internal static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint flags);
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFOHEADER pbmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] internal static extern IntPtr CreateBitmap(int w, int h, uint planes, uint bpp, [In] byte[] bits);
        [DllImport("winmm.dll")] internal static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] internal static extern uint timeEndPeriod(uint ms);
    }

    internal static class CursorHider
    {
        static IntPtr blank;
        static readonly uint[] Ids = { 32512, 32513, 32514, 32515, 32516, 32648, 32649, 32650, 32651 };
        public static bool Hide()
        {
            try
            {
                if (blank == IntPtr.Zero)
                {
                    IntPtr screen = MotionNative.GetDC(IntPtr.Zero);
                    MotionNative.BITMAPINFOHEADER bi = new MotionNative.BITMAPINFOHEADER();
                    bi.biSize = 40; bi.biWidth = 32; bi.biHeight = -32; bi.biPlanes = 1; bi.biBitCount = 32; bi.biSizeImage = 4096;
                    IntPtr bits;
                    IntPtr color = MotionNative.CreateDIBSection(screen, ref bi, 0, out bits, IntPtr.Zero, 0);
                    if (bits != IntPtr.Zero) Marshal.Copy(new byte[4096], 0, bits, 4096);
                    IntPtr mask = MotionNative.CreateBitmap(32, 32, 1, 1, new byte[128]);
                    MotionNative.ICONINFO ii = new MotionNative.ICONINFO();
                    ii.fIcon = false; ii.xHotspot = 16; ii.yHotspot = 16; ii.hbmMask = mask; ii.hbmColor = color;
                    blank = MotionNative.CreateIconIndirect(ref ii);
                    MotionNative.DeleteObject(mask); MotionNative.DeleteObject(color);
                    MotionNative.ReleaseDC(IntPtr.Zero, screen);
                }
                if (blank == IntPtr.Zero) return false;
                for (int i = 0; i < Ids.Length; i++)
                {
                    IntPtr copy = MotionNative.CopyIcon(blank);
                    if (copy == IntPtr.Zero || !MotionNative.SetSystemCursor(copy, Ids[i])) { if (copy != IntPtr.Zero) MotionNative.DestroyIcon(copy); return false; }
                }
                return true;
            }
            catch { return false; }
        }
        public static void Restore()
        {
            IntPtr main = Native.FindWindow("CatCursorMsgWnd", null);
            Trace("RESTORE main=" + main.ToString("X"));
            if (main != IntPtr.Zero) { bool ok = Native.PostMessage(main, 0x111, (IntPtr)1009, IntPtr.Zero); Trace("RESTORE posted=" + ok); }
            else { bool ok = MotionNative.SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0); Trace("RESTORE spi=" + ok); }
        }
        internal static void Trace(string s)
        {
            try { string dp = Environment.GetEnvironmentVariable("CATCURSOR_MOTION_DIAG"); if (dp != null) File.AppendAllText(dp, "\n" + s + "\n"); } catch { }
        }
    }

    internal sealed class MotionWindow : Form
    {
        DotAnimator animator;
        public MotionWindow()
        {
            Text = "CatCursorMotion";
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ClientSize = new Size(DotAnimator.Canvas, DotAnimator.Canvas);
            Location = new Point(-32000, -32000);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020 | 0x00000008 | 0x00080000;
                return cp;
            }
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { object hide = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", "HideFromCapture", 0); if (hide is int && ((int)hide) != 0) MotionNative.SetWindowDisplayAffinity(Handle, 0x11); } catch { }
            animator = new DotAnimator(this);
            animator.Start();
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (animator != null) animator.Stop();
            base.OnFormClosed(e);
        }
    }

    internal sealed class DotRenderer : IDisposable
    {
        public const int Size = DotAnimator.Canvas;
        const int CenterUnits = 560;
        readonly byte[] pixels = new byte[Size * Size * 4];
        IntPtr memDc, dib, oldObj, bits;
        int lastInner = -2, lastOuter = -2, lastFill = -1, lastBorder = -1;
        public DotRenderer()
        {
            IntPtr screen = MotionNative.GetDC(IntPtr.Zero);
            memDc = MotionNative.CreateCompatibleDC(screen);
            MotionNative.BITMAPINFOHEADER bi = new MotionNative.BITMAPINFOHEADER();
            bi.biSize = 40; bi.biWidth = Size; bi.biHeight = -Size; bi.biPlanes = 1; bi.biBitCount = 32; bi.biSizeImage = (uint)(Size * Size * 4);
            dib = MotionNative.CreateDIBSection(screen, ref bi, 0, out bits, IntPtr.Zero, 0);
            MotionNative.ReleaseDC(IntPtr.Zero, screen);
            if (memDc == IntPtr.Zero || dib == IntPtr.Zero || bits == IntPtr.Zero) throw new InvalidOperationException("DIB creation failed");
            oldObj = MotionNative.SelectObject(memDc, dib);
        }
        public bool Render(int fillRgb, int borderRgb, int fillD, int borderW, double scale)
        {
            int inner = (int)Math.Round(16.0 * fillD * scale);
            int outer = (int)Math.Round((16.0 * fillD + 32.0 * borderW) * scale);
            if (inner == lastInner && outer == lastOuter && fillRgb == lastFill && borderRgb == lastBorder) return false;
            lastInner = inner; lastOuter = outer; lastFill = fillRgb; lastBorder = borderRgb;
            int innerSq = inner * inner, outerSq = outer * outer;
            int fr = (fillRgb >> 16) & 255, fg = (fillRgb >> 8) & 255, fb = fillRgb & 255;
            int br = (borderRgb >> 16) & 255, bg = (borderRgb >> 8) & 255, bb = borderRgb & 255;
            byte[] p = pixels;
            for (int y = 0; y < Size; y++)
            {
                int yBase = (y << 5) - CenterUnits;
                for (int x = 0; x < Size; x++)
                {
                    int xBase = (x << 5) - CenterUnits;
                    int o = 0, inn = 0;
                    for (int sy = -15; sy <= 15; sy += 2)
                    {
                        int dy = yBase + sy; int dy2 = dy * dy;
                        for (int sx = -15; sx <= 15; sx += 2)
                        {
                            int dx = xBase + sx;
                            int d2 = dx * dx + dy2;
                            if (d2 < outerSq) { o++; if (d2 < innerSq) inn++; }
                        }
                    }
                    int idx = (y * Size + x) << 2;
                    if (o == 0) { p[idx] = 0; p[idx + 1] = 0; p[idx + 2] = 0; p[idx + 3] = 0; continue; }
                    int bw = o - inn;
                    p[idx] = (byte)((fb * inn + bb * bw + 128) >> 8);
                    p[idx + 1] = (byte)((fg * inn + bg * bw + 128) >> 8);
                    p[idx + 2] = (byte)((fr * inn + br * bw + 128) >> 8);
                    p[idx + 3] = (byte)((o * 255 + 128) >> 8);
                }
            }
            return true;
        }
        public bool Present(IntPtr hwnd, int left, int top, bool pixelsChanged)
        {
            if (pixelsChanged) Marshal.Copy(pixels, 0, bits, pixels.Length);
            MotionNative.POINT dst; dst.X = left; dst.Y = top;
            MotionNative.SIZE size; size.CX = Size; size.CY = Size;
            MotionNative.POINT src; src.X = 0; src.Y = 0;
            MotionNative.BLENDFUNCTION blend; blend.BlendOp = 0; blend.BlendFlags = 0; blend.SourceConstantAlpha = 255; blend.AlphaFormat = 1;
            return MotionNative.UpdateLayeredWindow(hwnd, IntPtr.Zero, ref dst, ref size, memDc, ref src, 0, ref blend, 2);
        }
        public void Dispose()
        {
            if (memDc != IntPtr.Zero) { if (oldObj != IntPtr.Zero) MotionNative.SelectObject(memDc, oldObj); MotionNative.DeleteDC(memDc); }
            if (dib != IntPtr.Zero) MotionNative.DeleteObject(dib);
        }
    }

    internal sealed class DotAnimator
    {
        public const int Canvas = 36;
        const double Fps = 165.0;
        const double Attack = 0.030;
        const double Rebound = 0.105;
        const double MinScale = 0.78;
        readonly MotionWindow form;
        readonly ManualResetEvent stopEvent = new ManualResetEvent(false);
        Thread thread;
        volatile bool stopping;
        public DotAnimator(MotionWindow form) { this.form = form; }
        public void Start() { thread = new Thread(Loop); thread.IsBackground = true; thread.Priority = ThreadPriority.Highest; thread.Start(); }
        public void Stop()
        {
            stopping = true; stopEvent.Set();
            if (thread != null) thread.Join(800);
        }
        static double ScaleAt(double t)
        {
            if (t < 0 || t >= Attack + Rebound) return 1.0;
            if (t < Attack) { double p = t / Attack; double q = 1.0 - p; return 1.0 - (1.0 - MinScale) * (1.0 - q * q * q); }
            double u = (t - Attack) / Rebound; double m = u - 1.0;
            double f = 1.0 + 2.70158 * m * m * m + 1.70158 * m * m;
            return MinScale + (1.0 - MinScale) * f;
        }
        void Loop()
        {
            DotRenderer renderer = null;
            bool period = false;
            string diag = Environment.GetEnvironmentVariable("CATCURSOR_MOTION_DIAG");
            try
            {
                renderer = new DotRenderer();
                period = MotionNative.timeBeginPeriod(1) == 0;
                IntPtr hwnd = IntPtr.Zero;
                while (hwnd == IntPtr.Zero && !stopping) { try { hwnd = (IntPtr)form.Invoke((Func<IntPtr>)delegate { return form.Handle; }); } catch { hwnd = IntPtr.Zero; } if (hwnd == IntPtr.Zero) Thread.Sleep(10); }
                if (hwnd == IntPtr.Zero) return;
                int fillRgb = 0, borderRgb = 0xFFFFFF, fillD = 14, borderW = 2;
                double now = 0, animStart = -1.0, next = 0, nextReg = 0, nextMain = 0, nextHide = 0, nextDiag = 0, nextRepaint = 0;
                bool prevDown = false;
                int lastLeft = int.MinValue, lastTop = int.MinValue;
                int lastStyle = -1;
                bool overlayShown = true;
                Stopwatch watch = Stopwatch.StartNew();
                var runText = new StringBuilder();
                string lastSamples = "";
                long lastFrameTicks = 0; long totalFrames = 0; double maxGap = 0, animMaxGap = 0; long animFrames = 0; long animSerial = 0; int frameNo = 0;
                while (!stopping && !stopEvent.WaitOne(0))
                {
                    now = watch.Elapsed.TotalSeconds;
                    if (now >= nextReg)
                    {
                        int f, b; Program.ReadShape(out f, out b); fillD = f; borderW = b; fillRgb = Program.ReadColor("DotFill", 0); borderRgb = Program.ReadColor("DotBorder", 0xFFFFFF); nextReg = now + 0.05;
                        int style = 4;
                        try { object sv = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", "CursorStyle", 4); if (sv is int) style = (int)sv; } catch { style = lastStyle < 0 ? 4 : lastStyle; }
                        if (style != lastStyle)
                        {
                            if (style == 4)
                            {
                                if (!overlayShown)
                                {
                                    overlayShown = true; animStart = -1.0; lastLeft = int.MinValue; lastTop = int.MinValue;
                                    try { form.BeginInvoke(new MethodInvoker(delegate { if (!form.IsDisposed) form.Show(); })); } catch { }
                                    CursorHider.Hide(); nextHide = now + 0.05;
                                }
                            }
                            else if (overlayShown)
                            {
                                overlayShown = false; animStart = -1.0;
                                try { form.BeginInvoke(new MethodInvoker(delegate { if (!form.IsDisposed) form.Hide(); })); } catch { }
                                MotionNative.SystemParametersInfo(0x0057, 0, IntPtr.Zero, 0);
                            }
                            lastStyle = style;
                        }
                    }
                    if (now >= nextMain)
                    {
                        if (Native.FindWindow("CatCursorMsgWnd", null) == IntPtr.Zero) { try { form.BeginInvoke(new MethodInvoker(form.Close)); } catch { } break; }
                        nextMain = now + 0.25;
                    }
                    bool down = (MotionNative.GetAsyncKeyState(1) & 0x8000) != 0 || (MotionNative.GetAsyncKeyState(2) & 0x8000) != 0 || (MotionNative.GetAsyncKeyState(4) & 0x8000) != 0 || (MotionNative.GetAsyncKeyState(5) & 0x8000) != 0 || (MotionNative.GetAsyncKeyState(6) & 0x8000) != 0;
                    if (overlayShown && down && !prevDown) { animStart = now; animSerial++; if (diag != null) runText.Length = 0; CursorHider.Hide(); nextHide = now + 0.05; }
                    prevDown = down;
                    double scale = 1.0;
                    if (animStart >= 0)
                    {
                        double t = now - animStart;
                        if (t >= Attack + Rebound) { animStart = -1.0; if (diag != null) lastSamples = runText.ToString(); }
                        else { scale = ScaleAt(t); animFrames++; if (diag != null) runText.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:F5},{1:F6},{2:F4}\n", t, scale, watch.Elapsed.TotalMilliseconds); }
                    }
                    MotionNative.POINT cur;
                    if (overlayShown && MotionNative.GetCursorPos(out cur))
                    {
                        bool pixelsChanged = renderer.Render(fillRgb, borderRgb, fillD, borderW, scale);
                        int left = cur.X - Canvas / 2, top = cur.Y - Canvas / 2;
                        if (pixelsChanged || left != lastLeft || top != lastTop || now >= nextRepaint)
                        {
                            renderer.Present(hwnd, left, top, pixelsChanged);
                            lastLeft = left; lastTop = top; nextRepaint = now + 0.5;
                        }
                        if (now >= nextHide) { CursorHider.Hide(); nextHide = now + 0.05; }
                        long tick = Stopwatch.GetTimestamp(); if (lastFrameTicks != 0) { double gap = (tick - lastFrameTicks) * 1000.0 / Stopwatch.Frequency; if (gap > maxGap) maxGap = gap; if (animStart >= 0 && gap > animMaxGap) animMaxGap = gap; } lastFrameTicks = tick; totalFrames++; frameNo++;
                        if (diag != null && now >= nextDiag)
                        {
                            try { File.WriteAllText(diag, string.Format(System.Globalization.CultureInfo.InvariantCulture, "elapsed={0:F3}\nframes={1}\nfps={2:F2}\nmax_gap_ms={3:F3}\nanim_max_gap_ms={4:F3}\nanim_frames={5}\nanim_triggers={6}\nshape={7}/{8} colors={9:X6}/{10:X6}\n", now, totalFrames, totalFrames / now, maxGap, animMaxGap, animFrames, animSerial, fillD, borderW, fillRgb, borderRgb) + "---samples---\n" + (animStart >= 0 ? runText.ToString() : lastSamples) + "\n"); } catch { } nextDiag = now + 0.5; maxGap = 0; animMaxGap = 0;
                        }
                    }
                    if (animStart >= 0)
                    {
                        next += 1.0 / Fps;
                        double after = watch.Elapsed.TotalSeconds;
                        if (next < after) next = after + 1.0 / Fps;
                        while (!stopping)
                        {
                            double rem = next - watch.Elapsed.TotalSeconds;
                            if (rem <= 0) break;
                            if (rem > 0.0017) Thread.Sleep(1); else Thread.SpinWait(120);
                        }
                    }
                    else Thread.Sleep(1);
                }
            }
            catch (Exception ex) { if (Environment.GetEnvironmentVariable("CATCURSOR_MOTION_DIAG") != null) { try { File.AppendAllText(Environment.GetEnvironmentVariable("CATCURSOR_MOTION_DIAG"), "\nERROR " + ex.ToString()); } catch { } } }
            finally
            {
                CursorHider.Trace("FINALLY enter");
                try { if (form.IsHandleCreated && !form.IsDisposed) form.BeginInvoke(new MethodInvoker(form.Close)); } catch { }
                if (period) MotionNative.timeEndPeriod(1);
                if (renderer != null) renderer.Dispose();
                CursorHider.Trace("FINALLY before restore");
                CursorHider.Restore();
                CursorHider.Trace("FINALLY exit");
            }
        }
    }

    internal static class DotMotion
    {
        public static int Run()
        {
            try { MotionNative.SetProcessDPIAware(); } catch { }
            bool created;
            using (Mutex single = new Mutex(true, @"Local\CatCursorDotMotion", out created))
            {
                if (!created) return 0;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MotionWindow());
            }
            return 0;
        }
    }
}
