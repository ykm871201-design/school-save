// 메인 화면: 학생 목록 | 문장 편집 | 예시문
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Saenggibu
{
    public class MainForm : Form
    {
        public AppData Data;
        public bool NoSave;           // 화면 캡처 시험용: 파일에 저장하지 않음
        List<Item> items = new List<Item>();
        List<Student> students = new List<Student>();
        int cur = -1;                 // 현재 학생 인덱스
        bool loading;

        ComboBox cbItem;
        Label lbStudent, lbCount, lbLimit, lbBytes, lbSave, lbDot, lbProgress, lbTitle;
        Chip lbClass, chipItem, lbWarn;
        Panel warnWrap;
        Card edFrame;
        Meter meter;
        StudentList lvStudents;
        TextBox editor;
        // 예시문
        ComboBox cbCat;
        TextBox tbSearch;
        Segmented segLevel;
        DataGridView bank;
        Label lbBankInfo;
        Timer saveTimer;
        bool dirty;

        class Row { public BankItem Item; public int Level; public string Text; public bool Recommend; }
        List<Row> bankRows = new List<Row>();

        public MainForm(AppData data)
        {
            Data = data;
            Ui.Form(this, "우리반 생기부 도우미", 1280, 780);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(Ui.S(980), Ui.S(600));
            KeyPreview = true;
            var wa = Screen.PrimaryScreen.WorkingArea;
            if (Width > wa.Width || Height > wa.Height)
            {
                Size = new Size(Math.Min(Width, wa.Width), Math.Min(Height, wa.Height));
                if (Width >= wa.Width - 40 || Height >= wa.Height - 40) WindowState = FormWindowState.Maximized;
            }
            BuildUi();
            saveTimer = new Timer { Interval = 1500 };
            saveTimer.Tick += (s, e) => { saveTimer.Stop(); SaveNow(); };
            ReloadAll(null);
        }

        /* ======================= 화면 구성 ======================= */
        // 상단 도구줄 56 | 본문 여백 16, 카드 사이 16 (나누는 선을 끌어 폭 조절)
        // 학생 240 | 편집 (남는 폭) | 예시문 400

        static FlowLayoutPanel Flow(DockStyle dock, Padding pad)
        {
            var p = new FlowLayoutPanel { Dock = dock, WrapContents = false, Padding = pad, BackColor = Color.Transparent, Margin = Padding.Empty };
            if (dock != DockStyle.Fill) { p.AutoSize = true; p.AutoSizeMode = AutoSizeMode.GrowAndShrink; }
            p.ControlAdded += (s, e) => e.Control.Anchor = AnchorStyles.Left;   // 줄 안에서 세로 가운데
            return p;
        }

        static Panel Divider(int height)
        {
            return new Panel { Width = 1, Height = Ui.S(height), BackColor = Ui.Line, Margin = new Padding(Ui.S(8), 0, Ui.S(8), 0) };
        }

        static Label Cap(string text, float size, bool bold, Color color, ContentAlignment align, DockStyle dock)
        {
            return new Label { Text = text, AutoSize = false, Dock = dock, TextAlign = align, Font = bold ? Ui.FB(size) : Ui.F(size), ForeColor = color, BackColor = Color.Transparent };
        }

        void BuildUi()
        {
            var tip = new ToolTip();

            // ── 위쪽 도구줄: [지금 어디] ····· [작성 도구] | [나이스로 옮기기] [설정] [⋯]
            var top = new Strip { Dock = DockStyle.Top, Height = Ui.S(56) };
            int barPad = (Ui.S(56) - Ui.S(36)) / 2;
            var tl = Flow(DockStyle.Left, new Padding(Ui.S(12), barPad, 0, 0));
            var tr = Flow(DockStyle.Right, new Padding(0, barPad, Ui.S(12), 0));

            var logo = new Chip { Text = "생", AutoSize = false, Size = new Size(Ui.S(28), Ui.S(28)), Fill = Ui.Accent, ForeColor = Color.White, Font = Ui.FB(10f), Radius = 8, Center = true, Padding = Padding.Empty };
            lbTitle = Ui.Lbl("생기부 도우미", 11.5f, true);
            lbTitle.Margin = new Padding(Ui.S(4), 0, Ui.S(8), 0);
            lbClass = new Chip { Radius = 12, Padding = new Padding(Ui.S(10), Ui.S(4), Ui.S(10), Ui.S(4)) };
            var lbItem = Ui.Lbl("항목", 10f, false, Ui.Muted);
            lbItem.Margin = new Padding(0, 0, Ui.S(4), 0);
            cbItem = Combo.Make(250, 10.5f, 36);
            cbItem.BackColor = Ui.Field;
            cbItem.SelectedIndexChanged += (s, e) => { if (!loading) { Commit(); OnItemChanged(); } };
            tl.Controls.AddRange(new Control[] { logo, lbTitle, lbClass, Divider(24), lbItem, cbItem });

            Action<string, EventHandler> tool = (text, click) =>
            {
                var b = Ui.Btn(text, click, BtnKind.Ghost, 36);
                b.Font = Ui.F(10.5f);
                b.Margin = new Padding(Ui.S(2), 0, Ui.S(2), 0);
                tr.Controls.Add(b);
            };
            tool("학생 명부", (s, e) => OpenStudents());
            tool("교과 자동 배치", (s, e) => OpenAutoFill());
            tool("수행평가", (s, e) => OpenAssess());
            tool("점검", (s, e) => OpenCheck());
            tool("AI 다듬기", (s, e) => OpenAi());
            tr.Controls.Add(Divider(24));
            var bNeis = Ui.Btn("나이스로 옮기기", (s, e) => OpenNeis(), BtnKind.Primary, 36);
            bNeis.Margin = new Padding(0, 0, Ui.S(4), 0);
            tr.Controls.Add(bNeis);
            var bSet = Ui.Btn("", (s, e) => OpenSettings(), BtnKind.Icon, 36);
            bSet.Glyph = Glyph.Gear; bSet.Margin = new Padding(Ui.S(2), 0, 0, 0); bSet.AccessibleName = "설정";
            tip.SetToolTip(bSet, "설정");
            var bMore = Ui.Btn("", null, BtnKind.Icon, 36);
            bMore.Glyph = Glyph.More; bMore.Margin = new Padding(Ui.S(2), 0, 0, 0); bMore.AccessibleName = "백업·불러오기, 업데이트 확인";
            tip.SetToolTip(bMore, "백업·불러오기 · 업데이트 확인");
            bMore.Click += (s, e) => MoreMenu().Show(bMore, new Point(bMore.Width - Ui.S(240), bMore.Height + Ui.S(4)));
            tr.Controls.Add(bSet);
            tr.Controls.Add(bMore);
            top.Controls.Add(tl);
            top.Controls.Add(tr);
            // 창이 좁으면 덜 중요한 것부터 숨김 (반 정보 → 프로그램 이름)
            Func<Control, int> W = c => c.Width + c.Margin.Horizontal;
            fitTop = () =>
            {
                int all = tl.Padding.Horizontal + tl.Controls.Cast<Control>().Sum(W);
                int avail = top.Width - tr.Width - Ui.S(16);
                lbClass.Visible = all <= avail;
                lbTitle.Visible = all - W(lbClass) <= avail;
            };
            top.Resize += (s, e) => fitTop();

            // ── 왼쪽: 학생 목록
            var left = new Card();
            lvStudents = new StudentList { Dock = DockStyle.Fill };
            lvStudents.SelectedIndexChanged += (s, e) =>
            {
                if (loading || lvStudents.SelectedIndex < 0) return;
                int i = lvStudents.SelectedIndex;
                if (i != cur) { Commit(); ShowStudent(i); }
            };
            var leftHead = new Strip { Dock = DockStyle.Top, Height = Ui.S(44) };
            lbProgress = Cap("", 9f, false, Ui.Muted, ContentAlignment.MiddleRight, DockStyle.Right);
            lbProgress.Width = Ui.S(130); lbProgress.Padding = new Padding(0, 0, Ui.S(8), 0);
            var leftTitle = Cap("학생", 10.5f, true, Ui.Ink, ContentAlignment.MiddleLeft, DockStyle.Fill);
            leftTitle.Padding = new Padding(Ui.S(8), 0, 0, 0);
            leftHead.Controls.Add(leftTitle);
            leftHead.Controls.Add(lbProgress);
            var listWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, Ui.S(4), 0, 0), BackColor = Ui.Surface };
            listWrap.Controls.Add(lvStudents);
            left.Controls.Add(listWrap);
            left.Controls.Add(leftHead);
            left.Dock = DockStyle.Fill;

            // ── 가운데: 편집
            var mid = new Card { Dock = DockStyle.Fill };
            var head = new Panel { Dock = DockStyle.Top, Height = Ui.S(60), BackColor = Ui.Surface };
            var hl = Flow(DockStyle.Fill, new Padding(Ui.S(12), Ui.S(14), 0, 0));
            var hr = Flow(DockStyle.Right, new Padding(0, Ui.S(14), Ui.S(12), 0));
            lbStudent = Ui.Lbl("", 15f, true, Ui.Ink);
            lbStudent.Margin = new Padding(Ui.S(4), 0, Ui.S(8), 0);
            chipItem = new Chip { Fill = Ui.AccentSoft, ForeColor = Ui.AccentInk, Font = Ui.FB(9f) };
            hl.Controls.Add(lbStudent);
            hl.Controls.Add(chipItem);
            var bPrev = Ui.Btn("이전", (s, e) => Go(-1), BtnKind.Secondary, 32);
            bPrev.Glyph = Glyph.Left; bPrev.Hint = "F2";
            var bNext = Ui.Btn("다음", (s, e) => Go(1), BtnKind.Secondary, 32);
            bNext.Glyph = Glyph.Right; bNext.Hint = "F3";
            bNext.Margin = new Padding(Ui.S(4), Ui.S(4), 0, Ui.S(4));
            hr.Controls.Add(bPrev);
            hr.Controls.Add(bNext);
            head.Controls.Add(hl);
            head.Controls.Add(hr);

            editor = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, AcceptsTab = false,
                Font = Ui.F(Data.Settings.FontSize), BorderStyle = BorderStyle.None, HideSelection = false, BackColor = Ui.Surface, ForeColor = Ui.Ink,
            };
            editor.TextChanged += (s, e) => { if (loading) return; dirty = true; UpdateCount(); saveTimer.Stop(); saveTimer.Start(); SetSaved("입력 중…", Ui.Muted); };
            edFrame = new Card { Dock = DockStyle.Fill, Radius = 10, Border = Ui.LineStrong, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(4), Ui.S(12)) };
            edFrame.Controls.Add(editor);
            editor.GotFocus += (s, e) => { edFrame.Border = Ui.Accent; edFrame.Invalidate(); };
            editor.LostFocus += (s, e) => { edFrame.Border = Ui.LineStrong; edFrame.Invalidate(); };
            var edWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(16), 0, Ui.S(16), 0), BackColor = Ui.Surface };
            edWrap.Controls.Add(edFrame);

            // 경고 띠: 경고가 있을 때만 보임
            lbWarn = new Chip { AutoSize = false, Dock = DockStyle.Fill, Radius = 8, Font = Ui.F(10f), Padding = new Padding(Ui.S(12), Ui.S(8), Ui.S(12), Ui.S(8)) };
            warnWrap = new Panel { Dock = DockStyle.Bottom, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(16), 0), BackColor = Ui.Surface, Visible = false };
            warnWrap.Controls.Add(lbWarn);
            warnWrap.Resize += (s, e) => FitWarn();

            // 편집 도구: 자주 쓰는 것은 글자 버튼, 지우기는 오른쪽 끝 빨간 글자
            var acts = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(48), BackColor = Ui.Surface };
            var al = Flow(DockStyle.Fill, new Padding(Ui.S(8), Ui.S(8), 0, 0));
            var ar = Flow(DockStyle.Right, new Padding(0, Ui.S(8), Ui.S(8), 0));
            foreach (var b in new[] {
                Ui.Btn("특수문자·띄어쓰기 정리", (s, e) => CleanCurrent(), BtnKind.Ghost, 32),
                Ui.Btn("복사", (s, e) => { Commit(); NeisSender.SetClipboard(editor.Text); lbSave.Text = "복사했습니다."; }, BtnKind.Ghost, 32),
                Ui.Btn("내 문장으로 저장", (s, e) => SaveMine(), BtnKind.Ghost, 32) })
            {
                b.Margin = new Padding(Ui.S(2), 0, Ui.S(2), 0);
                al.Controls.Add(b);
            }
            ar.Controls.Add(Ui.Btn("모두 지우기", (s, e) => { if (editor.TextLength > 0 && Confirm("이 학생의 내용을 모두 지울까요?")) { editor.SelectAll(); editor.Paste(""); } }, BtnKind.Danger, 32));
            acts.Controls.Add(al);
            acts.Controls.Add(ar);

            // 상태줄: 글자수 + 막대 + 바이트 ······ ● 저장됨
            var foot = new Strip { Dock = DockStyle.Bottom, Height = Ui.S(48), LineBottom = false, LineTop = true };
            var fl = Flow(DockStyle.Fill, new Padding(Ui.S(14), 0, 0, 0));
            var fr = Flow(DockStyle.Right, new Padding(0, 0, Ui.S(14), 0));
            lbCount = Ui.Lbl("", 10.5f, true);
            lbCount.Margin = new Padding(Ui.S(2), 0, 0, 0);
            lbLimit = Ui.Lbl("", 10f, false, Ui.Muted);
            lbLimit.Margin = new Padding(Ui.S(2), 0, Ui.S(12), 0);
            meter = new Meter { Margin = new Padding(0, 0, Ui.S(12), 0) };
            lbBytes = Ui.Lbl("", 9f, false, Ui.Muted);
            lbBytes.Margin = Padding.Empty;
            fl.Controls.AddRange(new Control[] { lbCount, lbLimit, meter, lbBytes });
            lbDot = Ui.Lbl("●", 7f, false, Ui.Good);
            lbDot.Margin = new Padding(0, 0, Ui.S(2), 0);
            lbSave = Ui.Lbl("", 9f, false, Ui.Muted);
            lbSave.Margin = Padding.Empty;
            fr.Controls.Add(lbDot);
            fr.Controls.Add(lbSave);
            foot.Controls.Add(fl);
            foot.Controls.Add(fr);
            // 상태줄 안 줄 높이를 띠 높이에 맞춰 세로 가운데로
            foot.Resize += (s, e) => { int h = foot.Height; fl.Padding = new Padding(Ui.S(14), (h - lbCount.PreferredHeight) / 2, 0, 0); fr.Padding = new Padding(0, (h - lbSave.PreferredHeight) / 2, Ui.S(14), 0); };

            mid.Controls.Add(edWrap);
            mid.Controls.Add(head);
            mid.Controls.Add(warnWrap);
            mid.Controls.Add(acts);
            mid.Controls.Add(foot);

            // ── 오른쪽: 예시문
            var right = new Card { Dock = DockStyle.Fill };
            var rh = new Strip { Dock = DockStyle.Top, Height = Ui.S(140), Padding = new Padding(Ui.S(8), Ui.S(6), Ui.S(8), Ui.S(12)) };
            var r1 = new Panel { Dock = DockStyle.Top, Height = Ui.S(30), BackColor = Ui.Surface };
            r1.Controls.Add(Cap("예시문", 10.5f, true, Ui.Ink, ContentAlignment.MiddleLeft, DockStyle.Fill));
            var hint = Cap("두 번 클릭하면 끝에 붙어요", 9f, false, Ui.Muted, ContentAlignment.MiddleRight, DockStyle.Right);
            hint.Width = Ui.S(200);
            r1.Controls.Add(hint);
            tbSearch = new TextBox();
            Ui.Cue(tbSearch, "예시문 찾기  (Ctrl+F)");
            tbSearch.TextChanged += (s, e) => FillBank();
            var search = new FieldBox(tbSearch, true) { Dock = DockStyle.Top };
            cbCat = Combo.Make(170, 10f, 34);
            cbCat.Dock = DockStyle.Fill;
            cbCat.SelectedIndexChanged += (s, e) => { if (!loading) FillBank(); };
            segLevel = new Segmented("전체", "상", "중", "하") { Dock = DockStyle.Right };
            segLevel.Changed += (s, e) => FillBank();
            var r3 = new Panel { Dock = DockStyle.Top, Height = Ui.S(34), BackColor = Ui.Surface };
            r3.Controls.Add(cbCat);
            r3.Controls.Add(new Panel { Dock = DockStyle.Right, Width = Ui.S(8), BackColor = Ui.Surface });
            r3.Controls.Add(segLevel);
            rh.Controls.Add(r3);
            rh.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Ui.S(8), BackColor = Ui.Surface });
            rh.Controls.Add(search);
            rh.Controls.Add(new Panel { Dock = DockStyle.Top, Height = Ui.S(6), BackColor = Ui.Surface });
            rh.Controls.Add(r1);

            bank = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, ColumnHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.None,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, GridColor = Ui.Line,
            };
            bank.Columns.Add("topic", "주제");
            bank.Columns.Add("lv", "수준");
            bank.Columns.Add("text", "문장");
            bank.Columns[0].Visible = false;
            bank.Columns[1].Visible = false;
            bank.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            bank.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            bank.DefaultCellStyle.Font = Ui.F(10.5f);
            bank.DefaultCellStyle.ForeColor = Ui.Ink;
            bank.DefaultCellStyle.SelectionBackColor = Ui.AccentSoft;
            bank.DefaultCellStyle.SelectionForeColor = Ui.Ink;
            // 위쪽 36은 수준 배지와 주제 자리
            bank.DefaultCellStyle.Padding = new Padding(Ui.S(14), Ui.S(36), Ui.S(14), Ui.S(12));
            bank.CellPainting += PaintBankCell;
            bank.Resize += (s, e) => SizeBankRows(false);
            bank.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) InsertBank(e.RowIndex); };
            bank.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && bank.CurrentRow != null) { InsertBank(bank.CurrentRow.Index); e.Handled = true; }
            };
            var cm = new ContextMenuStrip { Font = Ui.F(10f) };
            cm.Items.Add("문장 끝에 넣기", null, (s, e) => { if (bank.CurrentRow != null) InsertBank(bank.CurrentRow.Index); });
            cm.Items.Add("복사", null, (s, e) => { if (bank.CurrentRow != null) NeisSender.SetClipboard(bankRows[bank.CurrentRow.Index].Text); });
            cm.Items.Add("내 문장 삭제", null, (s, e) => DeleteMine());
            bank.ContextMenuStrip = cm;
            bank.CellMouseDown += (s, e) => { if (e.Button == MouseButtons.Right && e.RowIndex >= 0) bank.CurrentCell = bank.Rows[e.RowIndex].Cells[2]; };

            var infoBar = new Strip { Dock = DockStyle.Bottom, Height = Ui.S(36), LineBottom = false, LineTop = true };
            lbBankInfo = Cap("", 9f, false, Ui.Muted, ContentAlignment.MiddleLeft, DockStyle.Fill);
            lbBankInfo.Padding = new Padding(Ui.S(8), 0, Ui.S(8), 0);
            lbBankInfo.AutoEllipsis = true;
            infoBar.Controls.Add(lbBankInfo);
            right.Controls.Add(bank);
            right.Controls.Add(rh);
            right.Controls.Add(infoBar);

            // ── 세 카드: 사이 16은 끌어서 폭을 바꿀 수 있는 나누는 선
            var split2 = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2, BackColor = Ui.Bg, SplitterWidth = Ui.S(16), TabStop = false };
            split2.Panel1.Controls.Add(mid);
            split2.Panel2.Controls.Add(right);
            split2.Panel1.BackColor = Ui.Bg; split2.Panel2.BackColor = Ui.Bg;
            var split1 = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, BackColor = Ui.Bg, SplitterWidth = Ui.S(16), TabStop = false };
            split1.Panel1.Controls.Add(left);
            split1.Panel2.Controls.Add(split2);
            split1.Panel1.BackColor = Ui.Bg; split1.Panel2.BackColor = Ui.Bg;
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(16)), BackColor = Ui.Bg };
            body.Controls.Add(split1);

            Controls.Add(body);
            Controls.Add(top);

            SetSaved("1.5초마다 자동 저장", Ui.Good);
            Shown += (s, e) => { LayoutPanes(split1, split2); editor.Focus(); };
            layoutPanes = () => LayoutPanes(split1, split2);
        }

        Action layoutPanes, fitTop;
        /// 화면 캡처 시험처럼 Shown 없이 그릴 때 쓰는 배치
        public void LayoutForShot() { if (layoutPanes != null) layoutPanes(); }

        void LayoutPanes(SplitContainer split1, SplitContainer split2)
        {
            try
            {
                split1.SplitterDistance = Ui.S(240);
                split2.SplitterDistance = Math.Max(Ui.S(320), split2.Width - Ui.S(400) - split2.SplitterWidth);
            }
            catch { }
        }

        ContextMenuStrip MoreMenu()
        {
            var m = BackupMenu();
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("업데이트 확인…", null, (s, e) => OpenUpdate());
            return m;
        }

        void SetSaved(string text, Color dot)
        {
            lbSave.Text = text;
            lbDot.ForeColor = dot;
        }

        void FitWarn()
        {
            if (!warnWrap.Visible) return;
            int w = warnWrap.Width - warnWrap.Padding.Horizontal - lbWarn.Padding.Horizontal;
            if (w <= 0) return;
            int h = TextRenderer.MeasureText(lbWarn.Text, lbWarn.Font, new Size(w, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
            int want = h + lbWarn.Padding.Vertical + warnWrap.Padding.Vertical;
            if (warnWrap.Height != want) warnWrap.Height = want;
        }

        int bankSizedWidth = -1;

        /// 예시문 줄 높이를 문장 길이에 맞춤 (자동 줄 높이는 위쪽 여백을 정확히 계산하지 못해 직접 잼)
        void SizeBankRows(bool force)
        {
            if (bank.Columns.Count < 3) return;
            var pad = bank.DefaultCellStyle.Padding;
            int w = bank.Columns[2].Width - pad.Horizontal;
            if (w <= 0 || (!force && w == bankSizedWidth)) return;
            bankSizedWidth = w;
            var font = bank.DefaultCellStyle.Font;
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            for (int i = 0; i < bank.Rows.Count && i < bankRows.Count; i++)
            {
                int h = TextRenderer.MeasureText(bankRows[i].Text ?? "", font, new Size(w, 0), flags).Height + pad.Vertical;
                if (bank.Rows[i].Height != h) bank.Rows[i].Height = h;
            }
        }

        /// 예시문 한 줄: 위에 [상] 주제, 아래에 문장
        void PaintBankCell(object sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 2 || e.RowIndex >= bankRows.Count) return;
            var g = e.Graphics;
            var b = e.CellBounds;
            var r = bankRows[e.RowIndex];
            bool sel = (e.State & DataGridViewElementStates.Selected) != 0;
            var back = sel ? Ui.AccentSoft : r.Recommend ? Ui.Recommend : Ui.Surface;
            using (var br = new SolidBrush(back)) g.FillRectangle(br, b);
            using (var p = new Pen(Ui.Line)) g.DrawLine(p, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1);

            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            string lv = r.Level < 0 ? "내 문장" : Bank.LevelNames[Math.Min(2, r.Level)];
            using (var bf = Ui.FB(9f))
            using (var sf = Ui.F(9f))
            {
                var tw = TextRenderer.MeasureText(lv, bf, Size.Empty, flags | TextFormatFlags.NoPadding).Width;
                var badge = new Rectangle(b.X + Ui.S(14), b.Y + Ui.S(10), tw + Ui.S(12), Ui.S(20));
                var oldMode = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Ui.FillRound(g, r.Level < 0 ? Ui.Field : Ui.LevelSoft(r.Level), badge, Ui.Sf(4));
                g.SmoothingMode = oldMode;
                TextRenderer.DrawText(g, lv, bf, badge, r.Level < 0 ? Ui.Sub : Ui.LevelColor(r.Level), flags | TextFormatFlags.HorizontalCenter);
                string topic = (r.Recommend ? "추천 · " : "") + (r.Item != null ? r.Item.Topic ?? "" : "");
                var tr = new Rectangle(badge.Right + Ui.S(8), badge.Y, Math.Max(0, b.Right - badge.Right - Ui.S(22)), badge.Height);
                TextRenderer.DrawText(g, topic, sf, tr, Ui.Muted, flags | TextFormatFlags.EndEllipsis);
            }
            var pad = e.CellStyle.Padding;
            var textRect = new Rectangle(b.X + pad.Left, b.Y + pad.Top, b.Width - pad.Horizontal, b.Height - pad.Vertical);
            TextRenderer.DrawText(g, e.FormattedValue as string ?? "", e.CellStyle.Font, textRect, e.CellStyle.ForeColor,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
            e.Handled = true;
        }

        /* ======================= 상태 ======================= */

        Item CurItem { get { return cbItem.SelectedItem as Item; } }
        Student CurStudent { get { return cur >= 0 && cur < students.Count ? students[cur] : null; } }

        int Limit(Item it)
        {
            int n;
            return it != null && Data.Settings.Limits.TryGetValue(it.Area, out n) ? n : 500;
        }

        /// 명부·설정이 바뀐 뒤 전체 다시 그리기
        public void ReloadAll(string keepKey)
        {
            loading = true;
            var info = Data.Info;
            lbClass.Text = info.Year + "학년도 " + info.Grade + "학년 " + info.ClassNo + "반" + (string.IsNullOrEmpty(info.School) ? "" : " · " + info.School);
            if (fitTop != null) fitTop();
            items = Items.Build(Data);
            string key = keepKey ?? (CurItem != null ? CurItem.Key : null);
            cbItem.Items.Clear();
            foreach (var it in items) cbItem.Items.Add(it);
            int idx = key == null ? -1 : items.FindIndex(i => i.Key == key);
            if (idx < 0) idx = items.FindIndex(i => i.Key == "종합");
            cbItem.SelectedIndex = Math.Max(0, idx);
            editor.Font = Ui.F(Data.Settings.FontSize);
            loading = false;
            OnItemChanged();
        }

        void OnItemChanged()
        {
            string keepId = CurStudent != null ? CurStudent.Id : null;
            students = Data.SortedStudents();
            FillStudents();
            FillCategories();
            int i = keepId == null ? 0 : Math.Max(0, students.FindIndex(s => s.Id == keepId));
            ShowStudent(students.Count == 0 ? -1 : i);
        }

        void FillStudents()
        {
            loading = true;
            lvStudents.BeginUpdate();
            lvStudents.Items.Clear();
            foreach (var s in students) lvStudents.Items.Add(new StudentRow { No = s.No, Name = s.Name });
            for (int i = 0; i < students.Count; i++) PaintStudent(i, false);
            lvStudents.EndUpdate();
            UpdateProgress();
            loading = false;
        }

        void PaintStudent(int i, bool refresh = true)
        {
            if (i < 0 || i >= students.Count || i >= lvStudents.Items.Count || CurItem == null) return;
            var row = (StudentRow)lvStudents.Items[i];
            var text = Data.Get(CurItem.Key, students[i].Id);
            int n = TextTools.Chars(text);
            bool over = n > Limit(CurItem);
            row.Count = n == 0 ? "—" : over ? n + " 초과" : n.ToString();
            row.NameInk = n == 0 ? Ui.Muted : over ? Ui.Warn : Ui.Ink;
            row.CountInk = over ? Ui.Warn : Ui.Muted;
            if (refresh) { lvStudents.Invalidate(lvStudents.GetItemRectangle(i)); UpdateProgress(); }
        }

        void UpdateProgress()
        {
            if (CurItem == null) { lbProgress.Text = ""; return; }
            int done = students.Count(s => TextTools.Chars(Data.Get(CurItem.Key, s.Id)) > 0);
            lbProgress.Text = "작성 " + done + " / " + students.Count + "명";
        }

        void ShowStudent(int i)
        {
            loading = true;
            cur = i;
            var s = CurStudent;
            if (s == null)
            {
                lbStudent.Text = Data.Students.Count == 0 ? "먼저 [학생 명부]에서 학생을 입력하세요." : "";
                chipItem.Visible = false;
                editor.Text = ""; editor.Enabled = false;
            }
            else
            {
                lbStudent.Text = s.No + "번 " + s.Name;
                chipItem.Text = CurItem.Label;
                chipItem.Visible = true;
                editor.Enabled = true;
                editor.Text = Data.Get(CurItem.Key, s.Id);
                editor.SelectionStart = editor.TextLength;
                editor.ClearUndo();
                if (lvStudents.SelectedIndex != i) lvStudents.SelectedIndex = i;
            }
            loading = false;
            dirty = false;
            UpdateCount();
            FillBank();
        }

        void UpdateCount()
        {
            var t = editor.Text;
            int n = TextTools.Chars(t), lim = Limit(CurItem), b = TextTools.NeisBytes(t);
            bool over = n > lim, overB = b > lim * 3;
            lbCount.Text = n.ToString("#,0");
            lbLimit.Text = "/ " + lim.ToString("#,0") + "자";
            lbCount.ForeColor = over ? Ui.Warn : n > lim * 0.9 ? Ui.Caution : Ui.Ink;
            meter.Bar = over || overB ? Ui.Warn : n > lim * 0.9 ? Ui.Caution : Ui.Accent;
            meter.Value = lim > 0 ? n / (float)lim : 0;
            lbBytes.Text = b.ToString("#,0") + " / " + (lim * 3).ToString("#,0") + " 바이트";
            lbBytes.ForeColor = overB ? Ui.Warn : Ui.Muted;
            var warns = new List<string>();
            if (over) warns.Add("글자수가 " + (n - lim) + "자 넘습니다.");
            else if (overB) warns.Add("나이스 바이트가 " + (b - lim * 3) + " 넘습니다.");
            var odd = TextTools.OddChars(t);
            if (odd.Count > 0) warns.Add("나이스에서 문제 될 수 있는 문자: " + string.Join(" ", odd.Take(10)) + "  → [특수문자·띄어쓰기 정리]");
            if (Data.Settings.WarnNegative)
            {
                var neg = TextTools.FindNegative(t);
                if (neg.Count > 0) warns.Add("부정적으로 읽힐 수 있는 표현: " + string.Join(", ", neg));
            }
            bool severe = over || overB;
            lbWarn.Text = string.Join("\r\n", warns);
            lbWarn.Fill = severe ? Ui.WarnSoft : Ui.CautionSoft;
            lbWarn.ForeColor = severe ? Ui.Warn : Ui.CautionInk;
            lbWarn.Invalidate();
            bool show = warns.Count > 0;
            if (warnWrap.Visible != show) warnWrap.Visible = show;
            FitWarn();
        }

        /* ======================= 저장 ======================= */

        void Commit()
        {
            saveTimer.Stop();
            var s = CurStudent;
            if (s == null || CurItem == null || !dirty) return;
            Data.Set(CurItem.Key, s.Id, editor.Text.Trim().Length == 0 ? "" : editor.Text.TrimEnd());
            dirty = false;
            SaveNow();
        }

        public void SaveNow()
        {
            var s = CurStudent;
            if (dirty && s != null && CurItem != null)
            {
                Data.Set(CurItem.Key, s.Id, editor.Text.Trim().Length == 0 ? "" : editor.Text.TrimEnd());
                dirty = false;
            }
            try
            {
                if (!NoSave) Storage.Save(Data);
                SetSaved("저장됨 " + DateTime.Now.ToString("HH:mm:ss"), Ui.Good);
            }
            catch (Exception ex)
            {
                SetSaved("저장 실패!", Ui.Warn);
                MessageBox.Show(this, "저장하지 못했습니다.\n" + ex.Message, "저장 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            if (cur >= 0) PaintStudent(cur);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Commit();
            SaveNow();
            base.OnFormClosing(e);
        }

        /* ======================= 편집 동작 ======================= */

        void Go(int d)
        {
            if (students.Count == 0) return;
            Commit();
            int n = cur + d;
            if (n < 0 || n >= students.Count) { System.Media.SystemSounds.Beep.Play(); return; }
            ShowStudent(n);
            editor.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.F2: case Keys.Control | Keys.PageUp: Go(-1); return true;
                case Keys.F3: case Keys.Control | Keys.PageDown: Go(1); return true;
                case Keys.Control | Keys.S: Commit(); SaveNow(); return true;
                case Keys.Control | Keys.F: tbSearch.Focus(); tbSearch.SelectAll(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void CleanCurrent()
        {
            var t = TextTools.Clean(editor.Text, Data.Settings.Replacements, true);
            if (t == editor.Text) { lbSave.Text = "정리할 것이 없습니다."; return; }
            editor.SelectAll();
            editor.Paste(t);
        }

        void AppendSentence(string sentence)
        {
            if (CurStudent == null) return;
            var t = editor.Text;
            var joined = TextTools.Append(t, sentence);
            // 붙일 부분만 Paste 해서 Ctrl+Z로 되돌릴 수 있게 함
            string trimmed = t.TrimEnd();
            if (trimmed.Length != t.Length) { editor.Select(trimmed.Length, t.Length - trimmed.Length); editor.Paste(""); }
            editor.Select(editor.TextLength, 0);
            editor.Paste(joined.Substring(trimmed.Length));
            editor.Focus();
        }

        bool Confirm(string msg)
        {
            return MessageBox.Show(this, msg, "확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        /* ======================= 예시문 ======================= */

        void FillCategories()
        {
            loading = true;
            string keep = cbCat.SelectedItem as string;
            cbCat.Items.Clear();
            cbCat.Items.Add("전체");
            if (CurItem != null)
            {
                var a = Data.GetAssessment(CurItem.Key, false);
                if (a != null && a.Topics.Count > 0) cbCat.Items.Add("★ 수행평가 추천");
                foreach (var c in Bank.For(CurItem, Data).Select(b => b.Mine ? "내 문장" : (string.IsNullOrEmpty(b.Category) ? "기타" : b.Category)).Distinct())
                    cbCat.Items.Add(c);
            }
            int i = keep == null ? 0 : cbCat.Items.IndexOf(keep);
            cbCat.SelectedIndex = Math.Max(0, i);
            loading = false;
        }

        void FillBank()
        {
            if (loading || CurItem == null) return;
            string cat = cbCat.SelectedItem as string ?? "전체";
            string q = tbSearch.Text.Trim();
            int lvFilter = segLevel.SelectedIndex - 1;
            bankRows = new List<Row>();

            // 수행평가 결과 추천
            var s = CurStudent;
            var a = Data.GetAssessment(CurItem.Key, false);
            if (s != null && a != null && (cat == "전체" || cat == "★ 수행평가 추천"))
            {
                foreach (var tp in a.Topics)
                {
                    int lv;
                    if (!tp.Levels.TryGetValue(s.Id, out lv) || lv < 0 || lv >= tp.S.Count) continue;
                    if (q.Length > 0 && !tp.S[lv].Contains(q) && !(tp.Topic ?? "").Contains(q)) continue;
                    bankRows.Add(new Row { Item = null, Level = lv, Text = tp.S[lv], Recommend = true });
                    bankRows[bankRows.Count - 1].Item = new BankItem { Topic = tp.Topic, Category = "★ 수행평가 추천" };
                }
            }
            if (cat != "★ 수행평가 추천")
            {
                foreach (var b in Bank.For(CurItem, Data))
                {
                    string bc = b.Mine ? "내 문장" : (string.IsNullOrEmpty(b.Category) ? "기타" : b.Category);
                    if (cat != "전체" && bc != cat) continue;
                    for (int k = 0; k < b.S.Count; k++)
                    {
                        if (string.IsNullOrWhiteSpace(b.S[k])) continue;
                        if (lvFilter >= 0 && !b.Mine && k != lvFilter) continue;
                        if (q.Length > 0 && !b.S[k].Contains(q) && !(b.Topic ?? "").Contains(q)) continue;
                        bankRows.Add(new Row { Item = b, Level = b.Mine ? -1 : k, Text = b.S[k] });
                    }
                }
            }

            bank.SuspendLayout();
            bank.Rows.Clear();
            string used = editor.Text;
            foreach (var r in bankRows)
            {
                string lvName = r.Level < 0 ? "내" : Bank.LevelNames[Math.Min(2, r.Level)];
                int i = bank.Rows.Add(r.Item.Topic, lvName, r.Text);
                var row = bank.Rows[i];
                if (r.Level >= 0) row.Cells[1].Style.ForeColor = Ui.LevelColor(r.Level);
                if (r.Recommend) row.DefaultCellStyle.BackColor = Ui.Recommend;
                if (used.Length > 0 && used.Contains(r.Text)) row.Cells[2].Style.ForeColor = Ui.Muted;
            }
            SizeBankRows(true);
            bank.ResumeLayout();
            int total = Bank.For(CurItem, Data).Count();
            lbBankInfo.Text = (Bank.HasPlan(CurItem, Data) ? "학교 평가영역 예시문 · " : "") + bankRows.Count.ToString("#,0") + "문장 · 주제 " + total.ToString("#,0") + "개 · 이미 넣은 문장은 흐리게";
            if (total == 0 && CurItem.Area == "교과")
                lbBankInfo.Text = "이 과목·학년군 예시문이 아직 없어요. 직접 쓰고 [내 문장으로 저장]을 쓰세요.";
        }

        void InsertBank(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= bankRows.Count) return;
            AppendSentence(bankRows[rowIndex].Text);
            bank.Rows[rowIndex].Cells[2].Style.ForeColor = Ui.Muted;
        }

        void SaveMine()
        {
            if (CurItem == null) return;
            string text = editor.SelectionLength > 0 ? editor.SelectedText : editor.Text;
            text = TextTools.Clean(text, Data.Settings.Replacements, true);
            if (text.Length == 0) { MessageBox.Show(this, "저장할 문장을 입력하거나 선택하세요.", "내 문장"); return; }
            var topic = Ui.Ask(this, "내 문장으로 저장", "주제(나중에 찾기 쉽게 짧게):\r\n" + TextTools.Ellipsis(text, 80), "");
            if (topic == null) return;
            Data.MyBank.Add(new BankItem
            {
                Area = CurItem.Area, Subject = CurItem.Area == "교과" ? CurItem.Subject : "", Band = "",
                Category = "내 문장", Topic = topic.Trim().Length == 0 ? "내 문장" : topic.Trim(), Mine = true,
                S = new List<string> { text },
            });
            SaveNow();
            FillCategories();
            FillBank();
            lbSave.Text = "내 문장에 저장했습니다.";
        }

        void DeleteMine()
        {
            if (bank.CurrentRow == null) return;
            var r = bankRows[bank.CurrentRow.Index];
            if (r.Item == null || !r.Item.Mine) { MessageBox.Show(this, "기본 예시문은 지울 수 없습니다. 내 문장만 지울 수 있습니다.", "예시문"); return; }
            if (!Confirm("이 내 문장을 지울까요?\r\n\r\n" + TextTools.Ellipsis(r.Text, 100))) return;
            Data.MyBank.Remove(r.Item);
            SaveNow();
            FillCategories();
            FillBank();
        }

        /* ======================= 다른 화면 ======================= */

        public void OpenStudentsPublic() { OpenStudents(); }

        public void OpenByName(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "neis": OpenNeis(); break;
                case "assess": OpenAssess(); break;
                case "autofill": OpenAutoFill(); break;
                case "ai": OpenAi(); break;
                case "students": OpenStudents(); break;
                case "check": OpenCheck(); break;
                case "settings": OpenSettings(); break;
                case "update": OpenUpdate(); break;
            }
        }

        void OpenStudents()
        {
            Commit();
            using (var f = new StudentsForm(Data))
            {
                if (f.ShowDialog(this) == DialogResult.OK) { SaveNow(); ReloadAll(null); }
            }
        }

        void OpenAssess()
        {
            Commit();
            if (Data.Students.Count == 0) { MessageBox.Show(this, "먼저 학생 명부를 입력하세요.", "수행평가"); return; }
            using (var f = new AssessForm(Data, CurItem))
            {
                f.ShowDialog(this);
                SaveNow();
                OnItemChanged();
            }
        }

        void OpenAutoFill()
        {
            Commit();
            if (Data.Students.Count == 0) { MessageBox.Show(this, "먼저 학생 명부를 입력하세요.", "교과 자동 배치"); return; }
            using (var f = new AutoFillForm(Data, CurItem))
            {
                f.ShowDialog(this);
                SaveNow();
                OnItemChanged();
            }
        }

        void OpenAi()
        {
            Commit();
            if (Data.Students.Count == 0) { MessageBox.Show(this, "먼저 학생 명부를 입력하세요.", "AI 다듬기"); return; }
            using (var f = new AiForm(Data, CurItem))
            {
                f.ShowDialog(this);
                if (f.Changed) { SaveNow(); OnItemChanged(); }
            }
        }

        void OpenNeis()
        {
            Commit();
            if (Data.Students.Count == 0) { MessageBox.Show(this, "먼저 학생 명부를 입력하세요.", "나이스"); return; }
            var f = new NeisForm(Data, CurItem != null ? CurItem.Key : null, () => { try { Storage.Save(Data); } catch { } });
            f.FormClosed += (s, e) => { Show(); Activate(); };
            f.Show();
            // 나이스 화면을 가리지 않도록 메인 창은 작게
            WindowState = FormWindowState.Minimized;
        }

        void OpenCheck()
        {
            Commit();
            using (var f = new CheckForm(Data, CurItem))
            {
                f.ShowDialog(this);
                if (f.Changed) SaveNow();
                if (f.GoKey != null)
                {
                    ReloadAll(f.GoKey);
                    int i = students.FindIndex(s => s.Id == f.GoStudent);
                    if (i >= 0) ShowStudent(i);
                }
                else if (f.Changed) ReloadAll(null);
            }
        }

        void OpenSettings()
        {
            Commit();
            using (var f = new SettingsForm(Data))
            {
                if (f.ShowDialog(this) == DialogResult.OK) { SaveNow(); ReloadAll(null); }
            }
        }

        void OpenUpdate()
        {
            Commit();
            using (var f = new UpdateForm(() => { Commit(); SaveNow(); try { Storage.Backup("update"); } catch { } }))
            {
                f.ShowDialog(this);
                if (f.InstallerStarted) Close();   // 설치 파일이 이 프로그램이 닫히기를 기다림
            }
        }

        ContextMenuStrip BackupMenu()
        {
            var m = new ContextMenuStrip { Font = Ui.F(10f) };
            m.Items.Add("지금 백업하기", null, (s, e) =>
            {
                Commit(); SaveNow();
                var p = Storage.Backup("manual");
                MessageBox.Show(this, p == null ? "백업할 자료가 없습니다." : "백업했습니다.\r\n" + p, "백업");
            });
            m.Items.Add("백업에서 되살리기…", null, (s, e) => RestoreFrom(Storage.BackupDir));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("다른 곳에 저장(내보내기)…", null, (s, e) => ExportFile());
            m.Items.Add("파일에서 불러오기…", null, (s, e) => RestoreFrom(null));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("현재 항목을 엑셀용으로 복사", null, (s, e) => CopyItemTsv());
            m.Items.Add("자료 폴더 열기", null, (s, e) => { try { Process.Start("explorer.exe", Storage.Dir); } catch { } });
            return m;
        }

        void ExportFile()
        {
            Commit(); SaveNow();
            using (var d = new SaveFileDialog { Filter = "생기부 도우미 자료 (*.json)|*.json", FileName = "생기부도우미_" + DateTime.Now.ToString("yyyyMMdd") + ".json" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(d.FileName, Storage.ToJson(Data), new UTF8Encoding(false));
                MessageBox.Show(this, "저장했습니다.\r\n" + d.FileName, "내보내기");
            }
        }

        void RestoreFrom(string dir)
        {
            Commit(); SaveNow();
            using (var d = new OpenFileDialog { Filter = "생기부 도우미 자료 (*.json)|*.json" })
            {
                if (dir != null && Directory.Exists(dir)) d.InitialDirectory = dir;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                AppData nd;
                try { nd = Storage.FromJson(File.ReadAllText(d.FileName, Encoding.UTF8)); }
                catch (Exception ex) { MessageBox.Show(this, "읽을 수 없는 파일입니다.\r\n" + ex.Message, "불러오기"); return; }
                int filled = nd.Comments.Values.Sum(x => x.Count);
                if (!Confirm("이 파일로 지금 자료를 바꿀까요?\r\n학생 " + nd.Students.Count + "명, 작성된 문장 " + filled + "개\r\n(지금 자료는 먼저 백업해 둡니다.)")) return;
                Storage.Backup("before_restore");
                Data = nd;
                SaveNow();
                cur = -1;
                ReloadAll(null);
            }
        }

        void CopyItemTsv()
        {
            Commit();
            if (CurItem == null) return;
            var sb = new StringBuilder("번호\t이름\t" + CurItem.Label + "\r\n");
            foreach (var s in Data.SortedStudents())
                sb.Append(s.No).Append('\t').Append(s.Name).Append('\t').Append(TextTools.Clean(Data.Get(CurItem.Key, s.Id), Data.Settings.Replacements, true)).Append("\r\n");
            NeisSender.SetClipboard(sb.ToString());
            lbSave.Text = "엑셀용으로 복사했습니다.";
        }
    }

    class StudentRow { public int No; public string Name, Count = ""; public Color NameInk = Ui.Ink, CountInk = Ui.Muted; }

    /// 학생 목록: 줄 높이 36, 번호(회색) · 이름 · 글자수(오른쪽). 고른 학생은 옅은 파랑 둥근 띠
    class StudentList : ListBox
    {
        int hover = -1;
        readonly Font small = Ui.F(9f), bold = Ui.FB(10.5f);

        public StudentList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = Ui.S(36);
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            BackColor = Ui.Surface;
            Font = Ui.F(10.5f);
        }

        void Inv(int i) { if (i >= 0 && i < Items.Count) Invalidate(GetItemRectangle(i)); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexFromPoint(e.Location);
            if (i != hover) { Inv(hover); hover = i; Inv(hover); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { Inv(hover); hover = -1; base.OnMouseLeave(e); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            var r = (StudentRow)Items[e.Index];
            var g = e.Graphics;
            var bd = e.Bounds;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(BackColor)) g.FillRectangle(b, bd);
            var box = new RectangleF(bd.X + Ui.S(4), bd.Y + 1, bd.Width - Ui.S(8), bd.Height - 2);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (sel) Ui.FillRound(g, Ui.AccentSoft, box, Ui.Sf(8));
            else if (e.Index == hover) Ui.FillRound(g, Ui.Field, box, Ui.Sf(8));
            g.SmoothingMode = SmoothingMode.Default;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            int x = bd.X + Ui.S(8), cw = Ui.S(64);
            TextRenderer.DrawText(g, r.No.ToString(), small, new Rectangle(x, bd.Y, Ui.S(24), bd.Height), sel ? Ui.AccentInk : Ui.Muted, flags | TextFormatFlags.Right);
            TextRenderer.DrawText(g, r.Name, sel ? bold : Font, new Rectangle(x + Ui.S(34), bd.Y, bd.Right - x - Ui.S(34) - cw - Ui.S(12), bd.Height), sel ? Ui.AccentInk : r.NameInk, flags | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, r.Count, small, new Rectangle(bd.Right - cw - Ui.S(14), bd.Y, cw, bd.Height), sel && r.CountInk != Ui.Warn ? Ui.AccentInk : r.CountInk, flags | TextFormatFlags.Right);
        }
    }

}
