using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CatCursor
{
    internal static class Native
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        [DllImport("user32.dll")]
        internal static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    }

    internal static class Program
    {
        internal const string Title = "CatCursor 圆点光标配色";
        internal const int MinFillDiameter = 2;
        internal const int MaxTotalDiameter = 31;
        internal const int MaxBorderWidth = 12;
        internal const int DefaultFillDiameter = 14;
        internal const int DefaultBorderWidth = 2;
        internal const int DefaultDiameter = 18;
        internal static int ReadColor(string name, int fallback)
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", name, fallback);
            if (v is int) return ((int)v) & 0xFFFFFF;
            return fallback;
        }

        internal static Color OpaqueColor(int rgb)
        {
            return Color.FromArgb(255, (rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
        }

        internal static int ReadDiameter()
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", "DotDiameter", DefaultDiameter);
            if (v is int)
            {
                int d = (int)v;
                if (d >= 8 && d <= MaxTotalDiameter) return d;
            }
            return DefaultDiameter;
        }

        internal static bool IsValidShape(int fillDiameter, int borderWidth)
        {
            return fillDiameter >= MinFillDiameter && borderWidth >= 0 && borderWidth <= MaxBorderWidth && fillDiameter + 2 * borderWidth <= MaxTotalDiameter;
        }

        internal static int TotalDiameterOf(int fillDiameter, int borderWidth)
        {
            return fillDiameter + 2 * borderWidth;
        }

        // New v1.1.2 settings are canonical. A v1.1.1 profile that only has DotDiameter is converted by keeping the same outer size.
        internal static void ReadShape(out int fillDiameter, out int borderWidth)
        {
            object fv = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", "DotFillDiameter", null);
            object bv = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", "DotBorderWidth", null);
            if (fv is int && bv is int && IsValidShape((int)fv, (int)bv))
            {
                fillDiameter = (int)fv;
                borderWidth = (int)bv;
                return;
            }
            int oldTotal = ReadDiameter();
            int derivedBorder = (oldTotal * 3 + 12) / 25; // approx old 12% radius -> rounded whole-pixel ring thickness
            if (derivedBorder > MaxBorderWidth) derivedBorder = MaxBorderWidth;
            int derivedFill = oldTotal - 2 * derivedBorder;
            if (derivedFill < MinFillDiameter) derivedFill = MinFillDiameter;
            fillDiameter = derivedFill;
            borderWidth = derivedBorder;
        }

        internal static bool SaveSettings(int fill, int border, int fillDiameter, int borderWidth)
        {
            if (!IsValidShape(fillDiameter, borderWidth)) return false;
            int totalDiameter = TotalDiameterOf(fillDiameter, borderWidth);
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\CatCursor", true) ?? Registry.CurrentUser.CreateSubKey(@"Software\CatCursor"))
            {
                if (k == null) return false;
                k.SetValue("DotFill", fill & 0xFFFFFF, RegistryValueKind.DWord);
                k.SetValue("DotBorder", border & 0xFFFFFF, RegistryValueKind.DWord);
                k.SetValue("DotFillDiameter", fillDiameter, RegistryValueKind.DWord);
                k.SetValue("DotBorderWidth", borderWidth, RegistryValueKind.DWord);
                k.SetValue("DotDiameter", totalDiameter, RegistryValueKind.DWord);
            }
            IntPtr h = Native.FindWindow("CatCursorMsgWnd", null);
            if (h == IntPtr.Zero) return false;
            return Native.PostMessage(h, 0x111, (IntPtr)1009, IntPtr.Zero);
        }

        internal static bool TryParseHexColor
(string text, out int rgb)
        {
            rgb = 0;
            if (text == null) return false;
            string s = text.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return false;
            return int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb);
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length >= 1 && args[0] == "--animate") return DotMotion.Run();
            if (args.Length >= 2)
            {
                int fill, border, fillDiameter, borderWidth;
                ReadShape(out fillDiameter, out borderWidth);
                bool quiet = false;
                int requestedTotal = -1;
                if (!TryParseHexColor(args[0], out fill) || !TryParseHexColor(args[1], out border)) return 1;
                for (int i = 2; i < args.Length; i++)
                {
                    if (args[i] == "--quiet") { quiet = true; continue; }
                    string opt = args[i];
                    string val = null;
                    int eq = opt.IndexOf('=');
                    if (eq > 0) { val = opt.Substring(eq + 1); opt = opt.Substring(0, eq); }
                    if (opt != "--fill" && opt != "--border-width" && opt != "--border" && opt != "--size") return 1;
                    if (val == null)
                    {
                        if (i + 1 >= args.Length) return 1;
                        val = args[++i];
                    }
                    int n;
                    if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return 1;
                    if (opt == "--fill") fillDiameter = n;
                    else if (opt == "--border-width" || opt == "--border") borderWidth = n;
                    else requestedTotal = n;
                }
                if (requestedTotal >= 0)
                {
                    if (requestedTotal < MinFillDiameter || requestedTotal > MaxTotalDiameter) return 1;
                    fillDiameter = requestedTotal - 2 * borderWidth;
                }
                if (!IsValidShape(fillDiameter, borderWidth)) return 1;
                bool ok = SaveSettings(fill, border, fillDiameter, borderWidth);
                if (quiet) return 0;
                return ok ? 0 : 2;
            }
            bool created;
            using (Mutex mutex = new Mutex(true, @"Local\CatCursorDotSettings", out created))
            {
                if (!created)
                {
                    IntPtr old = Native.FindWindow(null, Title);
                    if (old != IntPtr.Zero) { Native.ShowWindow(old, 9); Native.SetForegroundWindow(old); }
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new DotSettingsForm());
            }
            return 0;
        }
    }

    internal sealed class DotPreview : Panel
    {
        public int FillRgb = 0;
        public int BorderRgb = 0xFFFFFF;
        public int FillDiameter = Program.DefaultFillDiameter;
        public int BorderWidth = Program.DefaultBorderWidth;
        public DotPreview()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(2, 2, Width - 5, Height - 5);
            using (GraphicsPath path = RoundedRect(r, 22))
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 241, 233)))
                g.FillPath(bg, path);

            float d = (FillDiameter + 2f * BorderWidth) * 4f;
            float cx = Width / 2f, cy = Height / 2f;
            float ring = BorderWidth * 4f;
            float shadowAlpha = 16f + d * 0.09f;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb((int)shadowAlpha, 20, 16, 8)))
                g.FillEllipse(shadow, cx - d / 2f + 2f + d * 0.018f, cy - d / 2f + 3f + d * 0.035f, d, d);
            using (SolidBrush b = new SolidBrush(Program.OpaqueColor(BorderRgb)))
                g.FillEllipse(b, cx - d / 2f, cy - d / 2f, d, d);
            if (ring > 0f)
            {
                using (SolidBrush f = new SolidBrush(Program.OpaqueColor(FillRgb)))
                    g.FillEllipse(f, cx - d / 2f + ring, cy - d / 2f + ring, d - 2f * ring, d - 2f * ring);
            }
            else
            {
                // Border width zero: a pure filled dot uses the fill colour all the way to the edge.
                using (SolidBrush f = new SolidBrush(Program.OpaqueColor(FillRgb)))
                    g.FillEllipse(f, cx - d / 2f, cy - d / 2f, d, d);
            }
        }
        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal sealed class DotSettingsForm : Form
    {
        private int fillRgb, borderRgb, fillDiameter, borderWidth;
        private bool syncing;
        private DotPreview preview;
        private Button btnFill, btnBorder, btnApply, btnClose;
        private TextBox txtFillHex, txtBorderHex;
        private TrackBar trkFill, trkBorder;
        private NumericUpDown numFill, numBorder;
        private Label lblStatus;

        public DotSettingsForm()
        {
            fillRgb = Program.ReadColor("DotFill", 0x000000);
            borderRgb = Program.ReadColor("DotBorder", 0xFFFFFF);
            Program.ReadShape(out fillDiameter, out borderWidth);
            Text = Program.Title;
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.FromArgb(250, 249, 246);
            ClientSize = new Size(500, 546);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            preview = new DotPreview();
            preview.SetBounds(175, 18, 150, 150);
            Controls.Add(preview);

            lblStatus = new Label();
            lblStatus.SetBounds(24, 172, 452, 26);
            lblStatus.TextAlign = ContentAlignment.MiddleCenter;
            lblStatus.ForeColor = Color.FromArgb(85, 85, 85);
            Controls.Add(lblStatus);

            Label lblFillDiameter = MakeLabel("填充直径", 48, 214, 82);
            Controls.Add(lblFillDiameter);
            trkFill = new TrackBar();
            trkFill.AutoSize = false;
            trkFill.SetBounds(132, 207, 236, 38);
            trkFill.Minimum = Program.MinFillDiameter;
            trkFill.Maximum = Program.MaxTotalDiameter - 2 * borderWidth;
            trkFill.SmallChange = 1;
            trkFill.LargeChange = 1;
            trkFill.TickStyle = TickStyle.None;
            trkFill.BackColor = Color.FromArgb(250, 249, 246);
            trkFill.Value = fillDiameter;
            trkFill.ValueChanged += delegate(object s, EventArgs e) { if (syncing) return; fillDiameter = trkFill.Value; OnShapeEdited(); };
            Controls.Add(trkFill);
            numFill = new NumericUpDown();
            numFill.SetBounds(378, 214, 68, 30);
            numFill.Minimum = Program.MinFillDiameter;
            numFill.Maximum = Program.MaxTotalDiameter - 2 * borderWidth;
            numFill.DecimalPlaces = 0;
            numFill.Font = new Font("Consolas", 12F, FontStyle.Bold);
            numFill.TextAlign = HorizontalAlignment.Center;
            numFill.Value = fillDiameter;
            numFill.ValueChanged += delegate(object s, EventArgs e) { if (syncing) return; fillDiameter = (int)numFill.Value; OnShapeEdited(); };
            Controls.Add(numFill);
            Label lblPxFill = MakeHint("px", 450, 217, 28);
            Controls.Add(lblPxFill);

            Label lblBorderWidth = MakeLabel("边框粗细", 48, 260, 82);
            Controls.Add(lblBorderWidth);
            trkBorder = new TrackBar();
            trkBorder.AutoSize = false;
            trkBorder.SetBounds(132, 253, 236, 38);
            trkBorder.Minimum = 0;
            trkBorder.Maximum = Math.Min(Program.MaxBorderWidth, (Program.MaxTotalDiameter - fillDiameter) / 2);
            trkBorder.SmallChange = 1;
            trkBorder.LargeChange = 1;
            trkBorder.TickStyle = TickStyle.None;
            trkBorder.BackColor = Color.FromArgb(250, 249, 246);
            trkBorder.Value = borderWidth;
            trkBorder.ValueChanged += delegate(object s, EventArgs e) { if (syncing) return; borderWidth = trkBorder.Value; OnShapeEdited(); };
            Controls.Add(trkBorder);
            numBorder = new NumericUpDown();
            numBorder.SetBounds(378, 260, 68, 30);
            numBorder.Minimum = 0;
            numBorder.Maximum = Math.Min(Program.MaxBorderWidth, (Program.MaxTotalDiameter - fillDiameter) / 2);
            numBorder.DecimalPlaces = 0;
            numBorder.Font = new Font("Consolas", 12F, FontStyle.Bold);
            numBorder.TextAlign = HorizontalAlignment.Center;
            numBorder.Value = borderWidth;
            numBorder.ValueChanged += delegate(object s, EventArgs e) { if (syncing) return; borderWidth = (int)numBorder.Value; OnShapeEdited(); };
            Controls.Add(numBorder);
            Label lblPxBorder = MakeHint("px", 450, 263, 28);
            Controls.Add(lblPxBorder);

            Label lblFill = MakeLabel("中心颜色", 48, 313, 82);
            Controls.Add(lblFill);
            btnFill = MakeColorButton(132, 308, 96);
            btnFill.Click += delegate(object s, EventArgs e) { PickFill(); };
            Controls.Add(btnFill);
            txtFillHex = MakeHexBox(244, 310);
            txtFillHex.TextChanged += delegate(object s, EventArgs e) { OnHexEdited(); };
            Controls.Add(txtFillHex);
            Label hint1 = MakeHint("6 位色号，如 F89029", 378, 316, 118);
            Controls.Add(hint1);

            Label lblBorder = MakeLabel("外圈边框", 48, 361, 82);
            Controls.Add(lblBorder);
            btnBorder = MakeColorButton(132, 356, 96);
            btnBorder.Click += delegate(object s, EventArgs e) { PickBorder(); };
            Controls.Add(btnBorder);
            txtBorderHex = MakeHexBox(244, 358);
            txtBorderHex.TextChanged += delegate(object s, EventArgs e) { OnHexEdited(); };
            Controls.Add(txtBorderHex);
            Label hint2 = MakeHint("6 位色号，如 FFFFFF", 378, 364, 118);
            Controls.Add(hint2);

            Label quick = new Label();
            quick.Text = "快速配色";
            quick.SetBounds(54, 417, 72, 24);
            quick.TextAlign = ContentAlignment.MiddleLeft;
            quick.ForeColor = Color.FromArgb(90, 90, 90);
            Controls.Add(quick);

            string[] names = { "经典黑点", "白点黑边", "红点白边", "蓝点白边" };
            int[] fills = { 0x000000, 0xFFFFFF, 0xE53935, 0x2563EB };
            int[] borders = { 0xFFFFFF, 0x000000, 0xFFFFFF, 0xFFFFFF };
            for (int i = 0; i < names.Length; i++)
            {
                Button b = new Button();
                b.Text = names[i];
                b.Font = new Font("Microsoft YaHei UI", 8.25F);
                b.SetBounds(132 + i * 80, 414, 76, 29);
                b.FlatStyle = FlatStyle.Flat;
                b.FlatAppearance.BorderColor = Color.FromArgb(205, 205, 205);
                b.UseVisualStyleBackColor = false;
                b.BackColor = Color.FromArgb(246, 244, 239);
                b.Cursor = Cursors.Hand;
                int fc = fills[i], bc = borders[i];
                b.Click += delegate(object s, EventArgs e)
                {
                    fillRgb = fc; borderRgb = bc;
                    UpdateUi(true);
                    lblStatus.Text = "已选择配色，点击“应用并预览”生效";
                    lblStatus.ForeColor = Color.FromArgb(85, 85, 85);
                };
                Controls.Add(b);
            }

            btnApply = new Button();
            btnApply.Text = "应用并预览";
            btnApply.SetBounds(144, 478, 140, 40);
            btnApply.FlatStyle = FlatStyle.Flat;
            btnApply.FlatAppearance.BorderColor = Color.FromArgb(38, 102, 214);
            btnApply.BackColor = Color.FromArgb(47, 111, 235);
            btnApply.ForeColor = Color.White;
            btnApply.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            btnApply.Cursor = Cursors.Hand;
            btnApply.Click += delegate(object s, EventArgs e) { Apply(); };
            Controls.Add(btnApply);

            btnClose = new Button();
            btnClose.Text = "关闭";
            btnClose.SetBounds(300, 478, 100, 40);
            btnClose.FlatStyle = FlatStyle.Flat;
            btnClose.FlatAppearance.BorderColor = Color.FromArgb(200, 200, 200);
            btnClose.BackColor = Color.FromArgb(246, 244, 239);
            btnClose.Cursor = Cursors.Hand;
            btnClose.Click += delegate(object s, EventArgs e) { Close(); };
            Controls.Add(btnClose);

            UpdateUi(true);
        }

        private static Label MakeLabel(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 26);
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.ForeColor = Color.FromArgb(70, 70, 70);
            return l;
        }

        private static Label MakeHint(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.SetBounds(x, y, w, 24);
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.Font = new Font("Microsoft YaHei UI", 7.5F);
            l.ForeColor = Color.FromArgb(140, 140, 140);
            return l;
        }

        private static Button MakeColorButton(int x, int y, int w)
        {
            Button b = new Button();
            b.SetBounds(x, y, w, 36);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = Color.FromArgb(180, 180, 180);
            b.UseVisualStyleBackColor = false;
            b.Cursor = Cursors.Hand;
            b.Font = new Font("Microsoft YaHei UI", 8.5F);
            return b;
        }

        private static TextBox MakeHexBox(int x, int y)
        {
            TextBox t = new TextBox();
            t.SetBounds(x, y, 120, 30);
            t.Font = new Font("Consolas", 12F);
            t.MaxLength = 7;
            t.CharacterCasing = CharacterCasing.Upper;
            t.TextAlign = HorizontalAlignment.Center;
            t.BorderStyle = BorderStyle.FixedSingle;
            return t;
        }

        private static Color ReadableText(int rgb)
        {
            int r = (rgb >> 16) & 0xFF, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF;
            return (r * 299 + g * 587 + b * 114) / 1000 > 150 ? Color.Black : Color.White;
        }

        private void UpdateUi(bool fillTextBoxes)
        {
            if (fillTextBoxes)
            {
                syncing = true;
                txtFillHex.Text = fillRgb.ToString("X6");
                txtBorderHex.Text = borderRgb.ToString("X6");
                syncing = false;
            }
            btnFill.Text = "点击选色";
            btnFill.BackColor = Program.OpaqueColor(fillRgb);
            btnFill.ForeColor = ReadableText(fillRgb);
            btnBorder.Text = "点击选色";
            btnBorder.BackColor = Program.OpaqueColor(borderRgb);
            btnBorder.ForeColor = ReadableText(borderRgb);
            preview.FillRgb = fillRgb;
            preview.BorderRgb = borderRgb;
            preview.FillDiameter = fillDiameter;
            preview.BorderWidth = borderWidth;
            preview.Invalidate();
            SyncShapeControls();
        }

        private void SyncShapeControls()
        {
            bool old = syncing;
            syncing = true;
            try
            {
                int maxFill = Program.MaxTotalDiameter - 2 * borderWidth;
                trkFill.Minimum = Program.MinFillDiameter; trkFill.Maximum = maxFill;
                numFill.Minimum = Program.MinFillDiameter; numFill.Maximum = maxFill;
                if (trkFill.Value != fillDiameter) trkFill.Value = fillDiameter;
                if (numFill.Value != fillDiameter) numFill.Value = fillDiameter;
                int maxBorder = Math.Min(Program.MaxBorderWidth, (Program.MaxTotalDiameter - fillDiameter) / 2);
                trkBorder.Minimum = 0; trkBorder.Maximum = maxBorder;
                numBorder.Minimum = 0; numBorder.Maximum = maxBorder;
                if (trkBorder.Value != borderWidth) trkBorder.Value = borderWidth;
                if (numBorder.Value != borderWidth) numBorder.Value = borderWidth;
            }
            finally { syncing = old; }
        }

        private void OnShapeEdited()
        {
            if (syncing) return;
            if (!Program.IsValidShape(fillDiameter, borderWidth)) return;
            UpdateUi(false);
            int total = Program.TotalDiameterOf(fillDiameter, borderWidth);
            lblStatus.Text = "填充 " + fillDiameter + " px，边框 " + borderWidth + " px，总直径 " + total + " px；点击“应用并预览”生效";
            lblStatus.ForeColor = Color.FromArgb(85, 85, 85);
        }

        private void OnHexEdited()
        {
            if (syncing) return;
            int vf = 0, vb = 0;
            bool okF = Program.TryParseHexColor(txtFillHex.Text, out vf);
            bool okB = Program.TryParseHexColor(txtBorderHex.Text, out vb);
            if (okF) fillRgb = vf;
            if (okB) borderRgb = vb;
            UpdateUi(false);
            if (okF && okB)
            {
                lblStatus.Text = "色号已识别，点击“应用并预览”生效";
                lblStatus.ForeColor = Color.FromArgb(28, 125, 75);
            }
            else
            {
                lblStatus.Text = "请输入 6 位十六进制色号，例如 F89029（# 可省略）";
                lblStatus.ForeColor = Color.FromArgb(190, 95, 20);
            }
        }

        private void PickFill()
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.AnyColor = true;
                cd.Color = Program.OpaqueColor(fillRgb);
                if (cd.ShowDialog(this) == DialogResult.OK)
                {
                    fillRgb = cd.Color.ToArgb() & 0xFFFFFF;
                    UpdateUi(true);
                    lblStatus.Text = "已修改中心颜色，点击“应用并预览”生效";
                    lblStatus.ForeColor = Color.FromArgb(85, 85, 85);
                }
            }
        }

        private void PickBorder()
        {
            using (ColorDialog cd = new ColorDialog())
            {
                cd.FullOpen = true;
                cd.AnyColor = true;
                cd.Color = Program.OpaqueColor(borderRgb);
                if (cd.ShowDialog(this) == DialogResult.OK)
                {
                    borderRgb = cd.Color.ToArgb() & 0xFFFFFF;
                    UpdateUi(true);
                    lblStatus.Text = "已修改外圈颜色，点击“应用并预览”生效";
                    lblStatus.ForeColor = Color.FromArgb(85, 85, 85);
                }
            }
        }

        private void Apply()
        {
            int vf = 0, vb = 0;
            if (!Program.TryParseHexColor(txtFillHex.Text, out vf))
            {
                lblStatus.Text = "中心颜色色号格式不对，应为 6 位十六进制，例如 F89029";
                lblStatus.ForeColor = Color.FromArgb(190, 95, 20);
                txtFillHex.Focus();
                return;
            }
            if (!Program.TryParseHexColor(txtBorderHex.Text, out vb))
            {
                lblStatus.Text = "外圈边框色号格式不对，应为 6 位十六进制，例如 FFFFFF";
                lblStatus.ForeColor = Color.FromArgb(190, 95, 20);
                txtBorderHex.Focus();
                return;
            }
            fillRgb = vf; borderRgb = vb;
            try
            {
                bool running = Program.SaveSettings(fillRgb, borderRgb, fillDiameter, borderWidth);
                if (running)
                {
                    lblStatus.Text = "已应用！填充 " + fillDiameter + " px、边框 " + borderWidth + " px，移动鼠标即可看到效果";
                    lblStatus.ForeColor = Color.FromArgb(28, 125, 75);
                }
                else
                {
                    lblStatus.Text = "设置已保存；启动 CatCursor 后生效";
                    lblStatus.ForeColor = Color.FromArgb(172, 104, 15);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存设置失败：" + ex.Message, Program.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
