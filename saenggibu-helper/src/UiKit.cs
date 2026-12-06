// 화면 공통: 색, 글꼴, 크기 보정, 버튼
using System;
using System.Drawing;
using System.Windows.Forms;

namespace Saenggibu
{
    public static class Ui
    {
        public static readonly Color Bg = Color.FromArgb(244, 245, 242);
        public static readonly Color Surface = Color.White;
        public static readonly Color Ink = Color.FromArgb(29, 37, 33);
        public static readonly Color Muted = Color.FromArgb(118, 128, 122);
        public static readonly Color Line = Color.FromArgb(222, 226, 220);
        public static readonly Color Accent = Color.FromArgb(31, 111, 92);
        public static readonly Color AccentSoft = Color.FromArgb(227, 241, 236);
        public static readonly Color Dark = Color.FromArgb(23, 51, 43);
        public static readonly Color Warn = Color.FromArgb(214, 51, 108);
        public static readonly Color Caution = Color.FromArgb(214, 120, 0);
        public static readonly Color Good = Color.FromArgb(43, 138, 62);
        public static readonly Color Level0 = Color.FromArgb(43, 138, 62);
        public static readonly Color Level1 = Color.FromArgb(25, 113, 194);
        public static readonly Color Level2 = Color.FromArgb(230, 119, 0);

        public static string FontName = "맑은 고딕";
        public static float Dpi = 1f;

        public static int S(int px) { return (int)Math.Round(px * Dpi); }

        public static Font F(float size) { return new Font(FontName, size); }
        public static Font FB(float size) { return new Font(FontName, size, FontStyle.Bold); }

        public static void Init()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) Dpi = g.DpiX / 96f;
            using (var test = new Font(FontName, 10f)) if (test.Name != FontName) FontName = SystemFonts.MessageBoxFont.Name;
        }

        public static void Form(Form f, string title, int w, int h)
        {
            f.Text = title;
            f.Font = F(10f);
            f.BackColor = Bg;
            f.ForeColor = Ink;
            f.AutoScaleMode = AutoScaleMode.None;
            f.ClientSize = new Size(S(w), S(h));
            f.StartPosition = FormStartPosition.CenterParent;
            try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        }

        public static Button Btn(string text, EventHandler onClick, bool primary = false)
        {
            var b = new Button
            {
                Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlatStyle = FlatStyle.Flat, Padding = new Padding(S(8), S(3), S(8), S(3)),
                Margin = new Padding(S(3)), Cursor = Cursors.Hand,
                BackColor = primary ? Accent : Surface, ForeColor = primary ? Color.White : Ink,
                UseVisualStyleBackColor = false,
            };
            b.FlatAppearance.BorderColor = primary ? Accent : Line;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(24, 90, 74) : Color.FromArgb(248, 249, 247);
            if (primary) b.Font = FB(10f);
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Label Lbl(string text, float size = 10f, bool bold = false, Color? color = null)
        {
            return new Label
            {
                Text = text, AutoSize = true, Font = bold ? FB(size) : F(size),
                ForeColor = color ?? Ink, Margin = new Padding(S(3), S(6), S(3), S(3)), BackColor = Color.Transparent,
            };
        }

        public static FlowLayoutPanel Row(params Control[] cs)
        {
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true, Padding = new Padding(S(4)), BackColor = Color.Transparent,
            };
            p.Controls.AddRange(cs);
            return p;
        }

        public static Color LevelColor(int lv)
        {
            return lv == 0 ? Level0 : lv == 1 ? Level1 : Level2;
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string value, bool multiline = false)
        {
            using (var f = new Form())
            {
                Form(f, title, 460, multiline ? 320 : 150);
                f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MinimizeBox = false; f.MaximizeBox = false;
                var lb = Lbl(prompt); lb.Dock = DockStyle.Top; lb.Padding = new Padding(S(8));
                var tb = new TextBox { Text = value ?? "", Dock = DockStyle.Fill, Multiline = multiline, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None, Font = F(11f) };
                var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(10), 0, S(10), S(4)) };
                wrap.Controls.Add(tb);
                var ok = Btn("확인", (s, e) => { f.DialogResult = DialogResult.OK; }, true);
                var cancel = Btn("취소", (s, e) => { f.DialogResult = DialogResult.Cancel; });
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(S(6)) };
                bar.Controls.Add(ok); bar.Controls.Add(cancel);
                f.Controls.Add(wrap); f.Controls.Add(bar); f.Controls.Add(lb);
                if (!multiline) f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }
    }
}
