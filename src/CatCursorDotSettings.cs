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
        internal static int ReadColor(string name, int fallback)
        {
            object v = Registry.GetValue(@"HKEY_CURRENT_USER\Software\CatCursor", name, fallback);
            if (v is int) return ((int)v) & 0xFFFFFF;
            return fallback;
        }

        internal static bool SaveColors(int fill, int border)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\CatCursor", true) ?? Registry.CurrentUser.CreateSubKey(@"Software\CatCursor"))
            {
                if (k == null) return false;
                k.SetValue("DotFill", fill & 0xFFFFFF, RegistryValueKind.DWord);
                k.SetValue("DotBorder", border & 0xFFFFFF, RegistryValueKind.DWord);
            }
            IntPtr h = Native.FindWindow("CatCursorMsgWnd", null);
            if (h == IntPtr.Zero) return false;
            return Native.PostMessage(h, 0x111, (IntPtr)1009, IntPtr.Zero);
        }

        internal static bool TryParseHexColor(string text, out int rgb)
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
            if (args.Length >= 2)
            {
                int fill, border;
                if (TryParseHexColor(args[0], out fill) && TryParseHexColor(args[1], out border))
                {
                    bool ok = SaveColors(fill, border);
                    if (args.Length >= 3 && args[2] == "--quiet") return 0;
                    return ok ? 0 : 2;
                }
                return 1;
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

            float d = Math.Min(Width, Height) - 30f;
            float cx = Width / 2f, cy = Height / 2f;
            float ring = d * 0.105f;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(26, 20, 16, 8)))
                g.FillEllipse(shadow, cx - d / 2f + 3f, cy - d / 2f + 6f, d, d);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(BorderRgb)))
                g.FillEllipse(b, cx - d / 2f, cy - d / 2f, d, d);
            using (SolidBrush f = new SolidBrush(Color.FromArgb(FillRgb)))
                g.FillEllipse(f, cx - d / 2f + ring, cy - d / 2f + ring, d - 2f * ring, d - 2f * ring);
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
        private int fillRgb, borderRgb;
        private bool syncing;
        private DotPreview preview;
        private Button btnFill, btnBorder, btnApply, btnClose;
        private TextBox txtFillHex, txtBorderHex;
        private Label lblStatus;

        public DotSettingsForm()
        {
            fillRgb = Program.ReadColor("DotFill", 0x000000);
            borderRgb = Program.ReadColor("DotBorder", 0xFFFFFF);
            Text = Program.Title;
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.FromArgb(250, 249, 246);
            ClientSize = new Size(500, 448);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            preview = new DotPreview();
            preview.SetBounds(175, 18, 150, 150);
            Controls.Add(preview);

            lblStatus = new Label();
            lblStatus.SetBounds(24, 174, 452, 26);
            lblStatus.TextAlign = ContentAlignment.MiddleCenter;
            lblStatus.ForeColor = Color.FromArgb(85, 85, 85);
            Controls.Add(lblStatus);

            Label lblFill = MakeLabel("中心颜色", 48, 217, 82);
            Controls.Add(lblFill);
            btnFill = MakeColorButton(132, 212, 96);
            btnFill.Click += delegate(object s, EventArgs e) { PickFill(); };
            Controls.Add(btnFill);
            txtFillHex = MakeHexBox(244, 214);
            txtFillHex.TextChanged += delegate(object s, EventArgs e) { OnHexEdited(); };
            Controls.Add(txtFillHex);
            Label hint1 = MakeHint("6 位色号，如 F89029", 378, 220, 118);
            Controls.Add(hint1);

            Label lblBorder = MakeLabel("外圈边框", 48, 265, 82);
            Controls.Add(lblBorder);
            btnBorder = MakeColorButton(132, 260, 96);
            btnBorder.Click += delegate(object s, EventArgs e) { PickBorder(); };
            Controls.Add(btnBorder);
            txtBorderHex = MakeHexBox(244, 262);
            txtBorderHex.TextChanged += delegate(object s, EventArgs e) { OnHexEdited(); };
            Controls.Add(txtBorderHex);
            Label hint2 = MakeHint("6 位色号，如 FFFFFF", 378, 268, 118);
            Controls.Add(hint2);

            Label quick = new Label();
            quick.Text = "快速配色";
            quick.SetBounds(54, 321, 72, 24);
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
                b.SetBounds(132 + i * 80, 318, 76, 29);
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
            btnApply.SetBounds(144, 382, 140, 40);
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
            btnClose.SetBounds(300, 382, 100, 40);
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
            btnFill.BackColor = Color.FromArgb(fillRgb);
            btnFill.ForeColor = ReadableText(fillRgb);
            btnBorder.Text = "点击选色";
            btnBorder.BackColor = Color.FromArgb(borderRgb);
            btnBorder.ForeColor = ReadableText(borderRgb);
            preview.FillRgb = fillRgb;
            preview.BorderRgb = borderRgb;
            preview.Invalidate();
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
                cd.Color = Color.FromArgb(fillRgb);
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
                cd.Color = Color.FromArgb(borderRgb);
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
                bool running = Program.SaveColors(fillRgb, borderRgb);
                if (running)
                {
                    lblStatus.Text = "已应用！把鼠标移到桌面或空白处即可看到新圆点";
                    lblStatus.ForeColor = Color.FromArgb(28, 125, 75);
                }
                else
                {
                    lblStatus.Text = "配色已保存；启动 CatCursor 后生效";
                    lblStatus.ForeColor = Color.FromArgb(172, 104, 15);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "保存配色失败：" + ex.Message, Program.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
