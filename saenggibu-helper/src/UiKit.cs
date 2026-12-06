// 화면 공통: 색, 글꼴, 크기 보정, 버튼·카드 같은 직접 그리는 컨트롤
// 디자인 규칙 (A · 클린 블루)
//  - 간격은 4의 배수: 4 아이콘·글자 / 8 버튼 사이 / 12 줄 사이 / 16 카드 사이 / 24 구역 사이
//  - 글자 크기 다섯 가지: 15pt 학생 이름, 11pt 편집 본문, 10.5pt 기본, 10pt 보조, 9pt 숫자·상태 (이보다 작게 쓰지 않음)
//  - 버튼 세 단계: 주 버튼(파랑, 화면마다 하나) / 보조(회색 면) / 글자 버튼(배경 없음). 지우기는 빨간 글자
//  - 모서리: 버튼·입력칸 8, 카드 12
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Saenggibu
{
    public static class Ui
    {
        static Color C(int rgb) { return Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

        public static readonly Color Bg = C(0xF2F4F6);
        public static readonly Color Surface = Color.White;
        public static readonly Color Ink = C(0x191F28);
        public static readonly Color Sub = C(0x4E5968);
        public static readonly Color Muted = C(0x6B7684);
        public static readonly Color Line = C(0xE5E8EB);
        public static readonly Color LineStrong = C(0xD1D6DB);
        public static readonly Color Field = C(0xF2F4F6);
        public static readonly Color FieldHover = C(0xE8EBEE);
        public static readonly Color Accent = C(0x3182F6);
        public static readonly Color AccentHover = C(0x1B64DA);
        public static readonly Color AccentSoft = C(0xE8F3FF);
        public static readonly Color AccentInk = C(0x1B64DA);
        public static readonly Color Dark = C(0x191F28);
        public static readonly Color Warn = C(0xE42939);
        public static readonly Color WarnSoft = C(0xFFEEEE);
        public static readonly Color Caution = C(0xE07A00);
        public static readonly Color CautionSoft = C(0xFFF4E0);
        public static readonly Color CautionInk = C(0x8A4B00);
        public static readonly Color Good = C(0x1E9E5A);
        public static readonly Color Recommend = C(0xFFFAEB);
        // 상·중·하: 글자색과 배지 바탕
        public static readonly Color Level0 = C(0x137A43);
        public static readonly Color Level1 = C(0x1B64DA);
        public static readonly Color Level2 = C(0xB35A00);
        static readonly Color[] LevelSofts = { C(0xE3F6EA), C(0xE8F3FF), C(0xFFF1E0) };

        public static string FontName = "맑은 고딕";
        public static float Dpi = 1f;

        public static int S(int px) { return (int)Math.Round(px * Dpi); }
        public static float Sf(float px) { return px * Dpi; }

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
            f.Load += (s, e) => Polish(f);
        }

        /// 입체 테두리(옛 Windows 모양)를 가는 선으로
        public static void Polish(Control root)
        {
            foreach (Control c in root.Controls)
            {
                var tb = c as TextBoxBase;
                if (tb != null && tb.BorderStyle == BorderStyle.Fixed3D) tb.BorderStyle = BorderStyle.FixedSingle;
                var ud = c as UpDownBase;
                if (ud != null && ud.BorderStyle == BorderStyle.Fixed3D) ud.BorderStyle = BorderStyle.FixedSingle;
                var lb = c as ListBox;
                if (lb != null && lb.BorderStyle == BorderStyle.Fixed3D) lb.BorderStyle = BorderStyle.FixedSingle;
                if (c.HasChildren) Polish(c);
            }
        }

        /// 기본 버튼. primary면 파란 주 버튼, 아니면 흰 보조 버튼
        public static RoundButton Btn(string text, EventHandler onClick, bool primary = false)
        {
            var b = new RoundButton(primary ? BtnKind.Primary : BtnKind.Outline) { Text = text, Height = S(34) };
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static RoundButton Btn(string text, EventHandler onClick, BtnKind kind, int height)
        {
            var b = new RoundButton(kind) { Text = text, Height = S(height) };
            if (onClick != null) b.Click += onClick;
            return b;
        }

        public static Label Lbl(string text, float size = 10f, bool bold = false, Color? color = null)
        {
            return new Label
            {
                Text = text, AutoSize = true, Font = bold ? FB(size) : F(size),
                ForeColor = color ?? Ink, Margin = new Padding(S(3), S(5), S(3), S(5)), BackColor = Color.Transparent,
            };
        }

        /// 가로로 늘어서는 줄. 줄 안에서 높이가 다른 컨트롤은 세로 가운데로 맞춤
        public static FlowLayoutPanel Row(params Control[] cs)
        {
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true, Padding = new Padding(S(4)), BackColor = Color.Transparent,
            };
            p.ControlAdded += (s, e) =>
            {
                if (e.Control.Dock == DockStyle.None) e.Control.Anchor = AnchorStyles.Left;
                if (e.Control is RadioButton || e.Control is CheckBox) e.Control.Margin = new Padding(S(4), S(3), S(10), S(3));
            };
            p.Controls.AddRange(cs);
            return p;
        }

        public static Color LevelColor(int lv)
        {
            return lv == 0 ? Level0 : lv == 1 ? Level1 : Level2;
        }

        public static Color LevelSoft(int lv)
        {
            return lv >= 0 && lv < 3 ? LevelSofts[lv] : Field;
        }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            using (var path = Round(r, radius)) using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }

        public static void DrawRound(Graphics g, Color c, RectangleF r, float radius, float width = 1f)
        {
            using (var path = Round(r, radius)) using (var pen = new Pen(c, width)) g.DrawPath(pen, path);
        }

        /// 부모의 바탕색 (투명 컨트롤이 모서리 바깥을 칠할 때)
        public static Color BackOf(Control c)
        {
            for (var p = c.Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255) return p.BackColor;
            return Bg;
        }

        /// 표 공통 모양: 가로줄만, 머리글은 옅은 회색 굵은 글자, 줄 높이 32, 고른 칸은 옅은 파랑.
        /// levelCol을 주면 그 열의 상·중·하를 색 배지로 그림. 줄을 넣기 전에 부름
        public static void Table(DataGridView g, Func<int, bool> levelCol = null)
        {
            StyleGrid(g);
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            if (g.ColumnHeadersHeightSizeMode != DataGridViewColumnHeadersHeightSizeMode.AutoSize)
            {
                g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
                g.ColumnHeadersHeight = S(36);
            }
            g.RowTemplate.Height = S(32);
            g.DefaultCellStyle.Padding = new Padding(S(6), 0, S(6), 0);
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(S(6), S(6), S(6), S(6));
            if (levelCol != null)
                g.CellPainting += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && levelCol(e.ColumnIndex)) PaintLevel(e); };
        }

        /// 상·중·하 칸: 옅은 바탕의 둥근 배지
        public static void PaintLevel(DataGridViewCellPaintingEventArgs e)
        {
            var text = e.FormattedValue as string;
            int lv = text == null ? -1 : Array.IndexOf(Bank.LevelNames, text);
            if (lv < 0) return;
            e.Paint(e.CellBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
            var g = e.Graphics;
            using (var f = FB(9.5f))
            {
                var flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                int w = TextRenderer.MeasureText(text, f, Size.Empty, flags | TextFormatFlags.NoPadding).Width + S(18), h = S(22);
                var b = e.CellBounds;
                var r = new Rectangle(b.X + (b.Width - w) / 2, b.Y + (b.Height - h) / 2, w, h);
                var old = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                FillRound(g, LevelSoft(lv), r, Sf(6));
                g.SmoothingMode = old;
                TextRenderer.DrawText(g, text, f, r, LevelColor(lv), flags);
            }
            e.Handled = true;
        }

        public static void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Surface;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = Line;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            g.ColumnHeadersDefaultCellStyle.BackColor = C(0xF7F8FA);
            g.ColumnHeadersDefaultCellStyle.ForeColor = Sub;
            g.ColumnHeadersDefaultCellStyle.Font = FB(9.5f);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = C(0xF7F8FA);
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(S(4), S(6), S(4), S(6));
            g.DefaultCellStyle.SelectionBackColor = AccentSoft;
            g.DefaultCellStyle.SelectionForeColor = Ink;
            g.RowHeadersDefaultCellStyle.BackColor = C(0xF7F8FA);
            g.RowHeadersDefaultCellStyle.SelectionBackColor = AccentSoft;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        /// 입력칸 안의 흐린 안내 글자
        public static void Cue(TextBox tb, string text)
        {
            tb.HandleCreated += (s, e) => { try { SendMessage(tb.Handle, 0x1501, (IntPtr)1, text); } catch { } };
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string value, bool multiline = false)
        {
            using (var f = new Form())
            {
                Form(f, title, 460, multiline ? 330 : 170);
                f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MinimizeBox = false; f.MaximizeBox = false;
                var lb = Lbl(prompt); lb.Dock = DockStyle.Top; lb.Padding = new Padding(S(12), S(12), S(12), S(4));
                var tb = new TextBox { Text = value ?? "", Dock = DockStyle.Fill, Multiline = multiline, ScrollBars = multiline ? ScrollBars.Vertical : ScrollBars.None, Font = F(11f), BorderStyle = BorderStyle.FixedSingle };
                var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(16), S(4), S(16), S(4)) };
                wrap.Controls.Add(tb);
                var ok = Btn("확인", (s, e) => { f.DialogResult = DialogResult.OK; }, true);
                var cancel = Btn("취소", (s, e) => { f.DialogResult = DialogResult.Cancel; });
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(S(12), S(8), S(12), S(12)) };
                bar.Controls.Add(ok); bar.Controls.Add(cancel);
                f.Controls.Add(wrap); f.Controls.Add(bar); f.Controls.Add(lb);
                if (!multiline) f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text : null;
            }
        }
    }

    public enum BtnKind { Primary, Secondary, Outline, Ghost, Danger, Icon }
    public enum Glyph { None, Gear, More, Left, Right }

    /// 둥근 버튼 (직접 그림). 마우스 올림·누름·초점 표시 포함
    public class RoundButton : Button
    {
        public BtnKind Kind;
        public Glyph Glyph;
        public string Hint;            // 글자 뒤에 흐리게 붙는 단축키 표시 (예: F3)
        bool hover, down;

        public RoundButton(BtnKind kind)
        {
            Kind = kind;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Margin = new Padding(Ui.S(4));
            Font = kind == BtnKind.Primary ? Ui.FB(10f) : Ui.F(10f);
            Height = Ui.S(34);
        }

        public override Size GetPreferredSize(Size proposed)
        {
            if (Kind == BtnKind.Icon) return new Size(Height, Height);
            int pad = Ui.S(Kind == BtnKind.Primary ? 16 : Kind == BtnKind.Ghost || Kind == BtnKind.Danger ? 10 : 12);
            int w = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
            if (!string.IsNullOrEmpty(Hint)) w += Ui.S(6) + TextRenderer.MeasureText(Hint, HintFont, Size.Empty, TextFormatFlags.NoPadding).Width;
            if (Glyph != Glyph.None) w += Ui.S(14);
            return new Size(w + pad * 2, Height);
        }

        Font hintFont;
        Font HintFont { get { return hintFont ?? (hintFont = Ui.F(9f)); } }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (AutoSize) Size = GetPreferredSize(Size.Empty); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill, ink, border = Color.Empty;
            switch (Kind)
            {
                case BtnKind.Primary:
                    fill = down ? Ui.AccentHover : hover ? Color.FromArgb(0x27, 0x72, 0xE8) : Ui.Accent; ink = Color.White; break;
                case BtnKind.Secondary:
                    fill = down ? Ui.LineStrong : hover ? Ui.FieldHover : Ui.Field; ink = Ui.Ink; break;
                case BtnKind.Outline:
                    fill = down ? Ui.FieldHover : hover ? Ui.Field : Ui.Surface; ink = Ui.Ink; border = Ui.LineStrong; break;
                case BtnKind.Danger:
                    fill = down ? Ui.WarnSoft : hover ? Color.FromArgb(0xFF, 0xF5, 0xF5) : Color.Empty; ink = Ui.Warn; break;
                default:
                    fill = down ? Ui.FieldHover : hover ? Ui.Field : Color.Empty; ink = Kind == BtnKind.Icon ? Ui.Muted : Ui.Sub; break;
            }
            if (!Enabled) { ink = Ui.LineStrong; if (Kind == BtnKind.Primary) { fill = Ui.Field; ink = Ui.Muted; } }
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float rad = Ui.Sf(8);
            if (fill != Color.Empty) Ui.FillRound(g, fill, r, rad);
            if (border != Color.Empty) Ui.DrawRound(g, hover ? Ui.Muted : border, r, rad);
            if (Focused && ShowFocusCues)
                Ui.DrawRound(g, Ui.Accent, new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f), rad - 1, Ui.Sf(1.6f));

            if (Kind == BtnKind.Icon) { DrawGlyph(g, ink, new RectangleF(0, 0, Width, Height)); return; }
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            int tw = TextRenderer.MeasureText(Text, Font, Size.Empty, flags).Width;
            int hw = string.IsNullOrEmpty(Hint) ? 0 : Ui.S(6) + TextRenderer.MeasureText(Hint, HintFont, Size.Empty, flags).Width;
            int gw = Glyph == Glyph.None ? 0 : Ui.S(14);
            int x = (Width - tw - hw - gw) / 2;
            if (Glyph == Glyph.Left) { DrawGlyph(g, ink, new RectangleF(x, 0, Ui.S(10), Height)); x += gw; }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, tw + 2, Height), ink, flags);
            x += tw;
            if (hw > 0) { TextRenderer.DrawText(g, Hint, HintFont, new Rectangle(x + Ui.S(6), 0, hw, Height), Ui.Muted, flags); x += hw; }
            if (Glyph == Glyph.Right) DrawGlyph(g, ink, new RectangleF(x + Ui.S(4), 0, Ui.S(10), Height));
        }

        void DrawGlyph(Graphics g, Color c, RectangleF box)
        {
            float cx = box.X + box.Width / 2, cy = box.Y + box.Height / 2, u = Ui.Sf(1);
            using (var pen = new Pen(c, 1.7f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(c))
            {
                switch (Glyph)
                {
                    case Glyph.More:
                        for (int i = -1; i <= 1; i++) g.FillEllipse(br, cx + i * 6 * u - 1.8f * u, cy - 1.8f * u, 3.6f * u, 3.6f * u);
                        break;
                    case Glyph.Gear:
                        g.DrawEllipse(pen, cx - 5.5f * u, cy - 5.5f * u, 11 * u, 11 * u);
                        g.DrawEllipse(pen, cx - 2.2f * u, cy - 2.2f * u, 4.4f * u, 4.4f * u);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = Math.PI * i / 4;
                            g.DrawLine(pen, cx + (float)Math.Cos(a) * 5.5f * u, cy + (float)Math.Sin(a) * 5.5f * u, cx + (float)Math.Cos(a) * 8f * u, cy + (float)Math.Sin(a) * 8f * u);
                        }
                        break;
                    case Glyph.Left:
                        g.DrawLines(pen, new[] { new PointF(cx + 2 * u, cy - 4.5f * u), new PointF(cx - 2.5f * u, cy), new PointF(cx + 2 * u, cy + 4.5f * u) });
                        break;
                    case Glyph.Right:
                        g.DrawLines(pen, new[] { new PointF(cx - 2 * u, cy - 4.5f * u), new PointF(cx + 2.5f * u, cy), new PointF(cx - 2 * u, cy + 4.5f * u) });
                        break;
                }
            }
        }
    }

    /// 흰 바탕, 둥근 모서리(12), 옅은 테두리의 카드. 안쪽 컨트롤이 모서리를 덮지 않게 Padding 4 이상
    public class Card : Panel
    {
        public int Radius = 12;
        public Color Fill = Ui.Surface;
        public Color Border = Ui.Line;

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.Surface;
            Padding = new Padding(Ui.S(4));
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Ui.FillRound(g, Fill, r, Ui.Sf(Radius));
            if (Border != Color.Empty) Ui.DrawRound(g, Border, r, Ui.Sf(Radius));
        }
    }

    /// 아래(또는 위)에 1px 선이 있는 띠
    public class Strip : Panel
    {
        public bool LineBottom = true, LineTop;
        public Strip()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Ui.Surface;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Ui.Line))
            {
                if (LineBottom) e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
                if (LineTop) e.Graphics.DrawLine(p, 0, 0, Width, 0);
            }
        }
    }

    /// 둥근 바탕의 작은 이름표 (반 정보, 항목 표시, 경고 띠)
    public class Chip : Label
    {
        public Color Fill = Ui.Field;
        public int Radius = 6;
        public bool Center;
        public Chip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AutoSize = true;
            Padding = new Padding(Ui.S(8), Ui.S(3), Ui.S(8), Ui.S(3));
            Margin = new Padding(Ui.S(4));
            BackColor = Color.Transparent;
            Font = Ui.F(9f);
            ForeColor = Ui.Sub;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.FillRound(g, Fill, new RectangleF(0, 0, Width, Height), Ui.Sf(Radius));
            var flags = Center ? TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                : TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.Left | (AutoSize ? TextFormatFlags.VerticalCenter : TextFormatFlags.Top);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(Padding.Left, Padding.Top, Width - Padding.Horizontal, Height - Padding.Vertical), ForeColor, flags);
        }
    }

    /// 붙은 탭 모양 선택 (예: 전체·상·중·하)
    public class Segmented : Control
    {
        public string[] Options;
        int sel;
        public event EventHandler Changed;

        public Segmented(params string[] options)
        {
            Options = options;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = Ui.F(10f);
            Height = Ui.S(34);
            Width = Ui.S(44) * options.Length + Ui.S(6);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public int SelectedIndex
        {
            get { return sel; }
            set { if (value == sel || value < 0 || value >= Options.Length) return; sel = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        }

        RectangleF Seg(int i)
        {
            float pad = Ui.Sf(3), w = (Width - pad * 2) / Options.Length;
            return new RectangleF(pad + w * i, pad, w, Height - pad * 2);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            for (int i = 0; i < Options.Length; i++) if (Seg(i).Contains(e.Location)) SelectedIndex = i;
        }

        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) SelectedIndex = Math.Max(0, sel - 1);
            if (e.KeyCode == Keys.Right) SelectedIndex = Math.Min(Options.Length - 1, sel + 1);
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Ui.FillRound(g, Ui.Field, new RectangleF(0, 0, Width, Height), Ui.Sf(8));
            for (int i = 0; i < Options.Length; i++)
            {
                var r = Seg(i);
                bool on = i == sel;
                if (on)
                {
                    Ui.FillRound(g, Ui.Surface, r, Ui.Sf(6));
                    Ui.DrawRound(g, Focused ? Ui.Accent : Ui.LineStrong, r, Ui.Sf(6));
                }
                using (var f = on ? Ui.FB(10f) : null)
                    TextRenderer.DrawText(g, Options[i], f ?? Font, Rectangle.Round(r), on ? Ui.Ink : Ui.Sub,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }

    /// 가는 막대 (글자수 채움 정도)
    public class Meter : Control
    {
        float val;
        public Color Bar = Ui.Accent;
        public Meter()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(Ui.S(140), Ui.S(6));
        }
        public float Value { get { return val; } set { val = Math.Max(0, Math.Min(1, value)); Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float rad = Height / 2f;
            Ui.FillRound(g, Ui.Field, new RectangleF(0, 0, Width, Height), rad);
            if (val > 0) Ui.FillRound(g, Bar, new RectangleF(0, 0, Math.Max(Height, Width * val), Height), rad);
        }
    }

    /// 회색 둥근 바탕 안에 테두리 없는 입력칸 (돋보기 아이콘 선택)
    public class FieldBox : Panel
    {
        public readonly TextBox Box;
        public bool SearchIcon;
        public FieldBox(TextBox box, bool searchIcon)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Box = box; SearchIcon = searchIcon;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Ui.Field;
            box.Font = Ui.F(10.5f);
            BackColor = Ui.Field;
            Height = Ui.S(36);
            Controls.Add(box);
            box.GotFocus += (s, e) => Invalidate();
            box.LostFocus += (s, e) => Invalidate();
            Cursor = Cursors.IBeam;
            Click += (s, e) => box.Focus();
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int left = Ui.S(SearchIcon ? 34 : 12);
            Box.SetBounds(left, (Height - Box.Height) / 2, Math.Max(10, Width - left - Ui.S(10)), Box.Height);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Ui.BackOf(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Ui.FillRound(g, Ui.Field, r, Ui.Sf(8));
            if (Box.Focused) Ui.DrawRound(g, Ui.Accent, r, Ui.Sf(8), Ui.Sf(1.4f));
            if (SearchIcon)
            {
                float u = Ui.Sf(1), cx = Ui.Sf(18), cy = Height / 2f;
                using (var p = new Pen(Ui.Muted, 1.8f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawEllipse(p, cx - 6 * u, cy - 6 * u, 10 * u, 10 * u);
                    g.DrawLine(p, cx + 2.6f * u, cy + 2.6f * u, cx + 6 * u, cy + 6 * u);
                }
            }
        }
    }

    /// 높이를 정할 수 있는 드롭다운 (직접 그림)
    public static class Combo
    {
        public static ComboBox Make(int width, float fontSize = 10.5f, int height = 36)
        {
            var cb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, FlatStyle = FlatStyle.Flat,
                Font = Ui.F(fontSize), Width = Ui.S(width), MaxDropDownItems = 30, BackColor = Ui.Surface, ForeColor = Ui.Ink,
                Margin = new Padding(Ui.S(4)),
            };
            cb.ItemHeight = Math.Max(cb.Font.Height + Ui.S(6), Ui.S(height) - Ui.S(6));
            cb.DrawItem += (s, e) =>
            {
                if (e.Index < 0) return;
                bool edit = (e.State & DrawItemState.ComboBoxEdit) != 0;
                bool sel = (e.State & DrawItemState.Selected) != 0 && !edit;
                using (var b = new SolidBrush(sel ? Ui.AccentSoft : edit ? cb.BackColor : Ui.Surface)) e.Graphics.FillRectangle(b, e.Bounds);
                var r = new Rectangle(e.Bounds.X + Ui.S(edit ? 6 : 10), e.Bounds.Y, e.Bounds.Width - Ui.S(12), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, r, sel ? Ui.AccentInk : Ui.Ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            };
            return cb;
        }
    }
}
