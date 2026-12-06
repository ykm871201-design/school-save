// AI 다듬기 화면 (프로그램은 AI를 쓰지 않음)
// ① 모든 학생의 교과·창체·행발을 정리한 엑셀 파일 저장 + 그 파일을 고쳐 달라는 프롬프트 복사
// ② 개인 AI가 돌려준 엑셀 파일을 열어 바뀐 줄만 미리 보고 적용
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Saenggibu
{
    public class AiForm : Form
    {
        readonly AppData data;
        public bool NoSave;            // 시험용
        public bool Changed;

        CheckBox chkSubj, chkAct, chkBeh, chkDedup, chkNeg, chkSpell, chkMask, chkNames, chkClean;
        ComboBox cbTerm, cbLength, cbFilter;
        TextBox tbExtra, tbPrompt;
        Label lbSummary, lbStatus, lbResult, lbFile;
        RoundButton btnSave, btnCopy, btnFolder, btnApply;
        DataGridView grid;
        bool loading;

        AiPrompt.Export export;
        string exportKey, savedKey, savedPath;

        List<KeyValuePair<string, List<string[]>>> lastSheets;
        string lastSource;
        AiPrompt.ImportResult result;
        List<AiPrompt.Change> visible = new List<AiPrompt.Change>();

        public AiForm(AppData data, Item start)
        {
            this.data = data;
            Ui.Form(this, "AI 다듬기 — 엑셀 파일을 내 AI에게 맡기고 다시 넣기", 1240, 760);
            MinimumSize = new Size(Ui.S(1000), Ui.S(600));
            KeyPreview = true;

            // ── 왼쪽: ① 엑셀 파일과 프롬프트 만들기
            var left = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(18), Ui.S(14), Ui.S(18), Ui.S(12)) };
            var t1 = Ui.Lbl("① 엑셀 파일과 프롬프트 만들기", 11.5f, true);
            var s1 = Ui.Lbl("엑셀 파일을 저장하고 프롬프트를 복사해, 내 AI 대화창에 파일과 함께 보내세요.", 9.5f, false, Ui.Muted);
            s1.Margin = new Padding(Ui.S(3), 0, Ui.S(3), Ui.S(8));

            chkSubj = Opt("교과", true);
            cbTerm = Combo.Make(132, 10f, 32);
            cbTerm.Items.AddRange(new object[] { "1·2학기 모두", "1학기만", "2학기만" });
            cbTerm.SelectedIndex = 0;
            cbTerm.Margin = new Padding(0, Ui.S(3), Ui.S(14), Ui.S(3));
            chkAct = Opt("창체", true);
            chkBeh = Opt("행발", true);
            chkDedup = Opt("겹치는 문장 바꾸기", true);
            chkNeg = Opt("부정 표현", true);
            chkSpell = Opt("맞춤법", true);
            cbLength = Combo.Make(240, 10f, 32);
            cbLength.Items.AddRange(new object[] { "지금 글자수와 비슷하게", "최대 글자수에 가깝게 늘리기", "조금 짧게 줄이기" });
            cbLength.SelectedIndex = 0;
            chkMask = Opt("문장 속 이름 ○○으로 가리기", true);
            chkNames = Opt("이름 열 넣기", false);
            tbExtra = new TextBox { Width = Ui.S(360), Font = Ui.F(10f) };
            Ui.Cue(tbExtra, "예: 협력하는 모습을 더 살려 주세요");

            var opts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ui.Surface };
            opts.Controls.Add(t1);
            opts.Controls.Add(s1);
            opts.Controls.Add(Line("담을 내용", chkSubj, cbTerm, chkAct, chkBeh));
            opts.Controls.Add(Line("다듬기", chkDedup, chkNeg, chkSpell));
            opts.Controls.Add(Line("길이", cbLength));
            opts.Controls.Add(Line("개인정보", chkMask, chkNames));
            opts.Controls.Add(Line("더 바라는 점", tbExtra));

            // 요약 + 버튼
            lbSummary = Ui.Lbl("", 10f, false, Ui.Sub);
            var sumCard = new Card { Fill = Ui.Bg, Border = Ui.Bg, Radius = 10, Height = Ui.S(40), Width = Ui.S(520), Padding = new Padding(Ui.S(12), 0, Ui.S(12), 0), Margin = new Padding(Ui.S(3), Ui.S(10), Ui.S(3), Ui.S(4)) };
            lbSummary.AutoSize = false; lbSummary.Dock = DockStyle.Fill; lbSummary.TextAlign = ContentAlignment.MiddleLeft; lbSummary.Margin = Padding.Empty;
            sumCard.Controls.Add(lbSummary);
            opts.Controls.Add(sumCard);
            opts.SizeChanged += (s, e) => sumCard.Width = Math.Max(Ui.S(200), opts.ClientSize.Width - Ui.S(8));
            left.SizeChanged += (s, e) => sumCard.Width = Math.Max(Ui.S(200), left.ClientSize.Width - left.Padding.Horizontal - Ui.S(8));

            btnSave = Ui.Btn("1  엑셀 파일 저장…", (s, e) => SaveExcel(), true);
            btnCopy = Ui.Btn("2  프롬프트 복사", (s, e) => CopyPrompt(), true);
            btnFolder = Ui.Btn("폴더 열기", (s, e) => OpenFolder(), BtnKind.Ghost, 34);
            btnFolder.Visible = false;
            var rBtn = Ui.Row(btnSave, btnCopy, btnFolder); rBtn.Dock = DockStyle.None; rBtn.Padding = new Padding(0, Ui.S(6), 0, 0);
            rBtn.WrapContents = false;
            opts.Controls.Add(rBtn);
            lbStatus = Ui.Lbl("", 9.5f, false, Ui.Muted);
            lbStatus.Margin = new Padding(Ui.S(3), Ui.S(4), Ui.S(3), Ui.S(10));
            opts.Controls.Add(lbStatus);
            var pv = Ui.Lbl("프롬프트 미리보기", 9.5f, true, Ui.Sub);
            pv.Margin = new Padding(Ui.S(3), Ui.S(4), Ui.S(3), Ui.S(6));
            opts.Controls.Add(pv);

            tbPrompt = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = Ui.F(9.5f), BackColor = Color.FromArgb(0xF7, 0xF8, 0xFA), BorderStyle = BorderStyle.FixedSingle, WordWrap = true };
            var privacy = Ui.Lbl("학생 이름 대신 번호만 넣습니다. 문장 내용은 AI 서비스로 전송되니\r\n학교의 개인정보·AI 사용 지침을 확인해 주세요.", 9f, false, Ui.Muted);
            privacy.Dock = DockStyle.Bottom; privacy.AutoSize = false; privacy.Height = Ui.S(44); privacy.TextAlign = ContentAlignment.BottomLeft;
            left.Controls.Add(tbPrompt);
            left.Controls.Add(opts);
            left.Controls.Add(privacy);

            // ── 오른쪽: ② AI가 고친 파일 넣기
            var right = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(18), Ui.S(14), Ui.S(18), Ui.S(12)) };
            var t2 = Ui.Lbl("② AI가 고친 파일 넣기", 11.5f, true);
            var s2 = Ui.Lbl("AI가 돌려준 엑셀 파일을 여세요. 항목 코드와 번호로 학생을 찾아, 바뀐 줄만 보여 줍니다.\r\n고를 줄만 체크하고 [적용]을 눌러야 바뀝니다. 적용 전에 자동으로 백업합니다.", 9.5f, false, Ui.Muted);
            s2.Margin = new Padding(Ui.S(3), 0, Ui.S(3), Ui.S(8));
            var bOpen = Ui.Btn("AI가 고친 파일 열기…", (s, e) => OpenResult(), true);
            var bPaste = Ui.Btn("표 붙여넣기", (s, e) => PasteResult());
            chkClean = Opt("특수문자·띄어쓰기 정리", true);
            chkClean.CheckedChanged += (s, e) => Reimport();
            var rOpen = Ui.Row(bOpen, bPaste, chkClean); rOpen.Dock = DockStyle.None; rOpen.Padding = Padding.Empty; rOpen.WrapContents = false;
            cbFilter = Combo.Make(250, 10f, 32);
            cbFilter.SelectedIndexChanged += (s, e) => { if (!loading) FillGrid(); };
            var bAll = Ui.Btn("모두 체크", (s, e) => SetAll(true), BtnKind.Ghost, 32);
            var bNone = Ui.Btn("모두 해제", (s, e) => SetAll(false), BtnKind.Ghost, 32);
            lbFile = Ui.Lbl("", 9f, false, Ui.Muted);
            lbFile.Margin = new Padding(Ui.S(3), Ui.S(2), Ui.S(3), Ui.S(2));
            lbFile.Visible = false;
            var rFilter = Ui.Row(Ui.Lbl("보기"), cbFilter, bAll, bNone); rFilter.Dock = DockStyle.None; rFilter.Padding = new Padding(0, Ui.S(4), 0, Ui.S(6)); rFilter.WrapContents = false;
            var top2 = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ui.Surface };
            top2.Controls.AddRange(new Control[] { t2, s2, rOpen, lbFile, rFilter });

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, EditMode = DataGridViewEditMode.EditOnEnter, ShowCellToolTips = true,
            };
            Ui.Table(grid);
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Padding = new Padding(Ui.S(6), Ui.S(7), Ui.S(6), Ui.S(7));
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "use", HeaderText = "적용", Width = Ui.S(46) });
            grid.Columns.Add("item", "항목"); grid.Columns.Add("no", "번호"); grid.Columns.Add("name", "이름"); grid.Columns.Add("len", "글자수"); grid.Columns.Add("text", "고친 내용 (마우스를 올리면 원래 문장)");
            grid.Columns[1].Width = Ui.S(104); grid.Columns[2].Width = Ui.S(46); grid.Columns[3].Width = Ui.S(66); grid.Columns[4].Width = Ui.S(86);
            grid.Columns[5].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[0].DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopCenter;
            grid.Columns[2].DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopCenter;
            for (int i = 1; i < 6; i++) { grid.Columns[i].ReadOnly = true; grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable; }
            grid.CellValueChanged += (s, e) =>
            {
                if (loading || e.ColumnIndex != 0 || e.RowIndex < 0 || e.RowIndex >= visible.Count) return;
                var v = grid.Rows[e.RowIndex].Cells[0].Value;
                visible[e.RowIndex].Use = v is bool && (bool)v;
                UpdateApply();
            };
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.Resize += (s, e) => SizeRows(false);
            grid.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || (e.ColumnIndex != 5 && e.ColumnIndex != 1)) return;
                e.Paint(e.CellBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
                var pad = e.CellStyle.Padding;
                var b = e.CellBounds;
                bool sel = (e.State & DataGridViewElementStates.Selected) != 0;
                var color = sel ? e.CellStyle.SelectionForeColor : e.CellStyle.ForeColor;
                TextRenderer.DrawText(e.Graphics, e.FormattedValue as string ?? "", e.CellStyle.Font,
                    new Rectangle(b.X + pad.Left, b.Y + pad.Top, b.Width - pad.Horizontal, b.Height - pad.Vertical), color,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
                e.Handled = true;
            };

            lbResult = Ui.Lbl("", 9.5f, false, Ui.Sub);
            lbResult.AutoSize = false; lbResult.Dock = DockStyle.Fill; lbResult.TextAlign = ContentAlignment.MiddleLeft;
            btnApply = Ui.Btn("적용", (s, e) => Apply(), true);
            btnApply.Enabled = false;
            var close = Ui.Btn("닫기", (s, e) => Close());
            CancelButton = close;
            var bar2 = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(56), BackColor = Ui.Surface, Padding = new Padding(0, Ui.S(12), 0, 0) };
            var bar2r = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Ui.Surface };
            bar2r.Controls.Add(close);
            bar2r.Controls.Add(btnApply);
            bar2.Controls.Add(lbResult);
            bar2.Controls.Add(bar2r);
            right.Controls.Add(grid);
            right.Controls.Add(top2);
            right.Controls.Add(bar2);

            var split = new SplitContainer { Dock = DockStyle.Fill, BackColor = Ui.Bg, SplitterWidth = Ui.S(16), TabStop = false };
            split.Panel1.BackColor = Ui.Bg; split.Panel2.BackColor = Ui.Bg;
            split.Panel1.Controls.Add(left);
            split.Panel2.Controls.Add(right);
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(16)), BackColor = Ui.Bg };
            body.Controls.Add(split);
            Controls.Add(body);
            Load += (s, e) => { try { split.SplitterDistance = Math.Max(Ui.S(540), (split.Width - split.SplitterWidth) * 45 / 100); } catch { } };

            foreach (var c in new[] { chkSubj, chkAct, chkBeh, chkDedup, chkNeg, chkSpell, chkMask, chkNames }) c.CheckedChanged += (s, e) => Rebuild();
            chkSubj.CheckedChanged += (s, e) => cbTerm.Enabled = chkSubj.Checked;
            cbTerm.SelectedIndexChanged += (s, e) => Rebuild();
            cbLength.SelectedIndexChanged += (s, e) => Rebuild();
            tbExtra.TextChanged += (s, e) => Rebuild();
            Rebuild();
            ClearResult();
        }

        static CheckBox Opt(string text, bool on)
        {
            return new CheckBox { Text = text, Checked = on, AutoSize = true, Font = Ui.F(10f), BackColor = Color.Transparent };
        }

        /// 왼쪽에 같은 너비의 이름표를 둔 설정 줄
        static FlowLayoutPanel Line(string label, params Control[] cs)
        {
            var l = Ui.Lbl(label, 10f, true, Ui.Sub);
            l.AutoSize = false; l.Width = Ui.S(92); l.Height = Ui.S(26); l.TextAlign = ContentAlignment.MiddleLeft;
            var r = Ui.Row(new Control[] { l }.Concat(cs).ToArray());
            r.Dock = DockStyle.None; r.Padding = new Padding(0, Ui.S(1), 0, Ui.S(1)); r.WrapContents = false;
            return r;
        }

        AiOptions Options()
        {
            return new AiOptions
            {
                Subjects = chkSubj.Checked, Term = cbTerm.SelectedIndex, Activities = chkAct.Checked, Behavior = chkBeh.Checked,
                Dedup = chkDedup.Checked, Negative = chkNeg.Checked, Spelling = chkSpell.Checked, Mask = chkMask.Checked, Names = chkNames.Checked,
                Length = cbLength.SelectedIndex, Extra = tbExtra.Text,
            };
        }

        /// 지금 설정으로 만든 프롬프트 (시험에서도 씀)
        public string PromptText { get { return tbPrompt.Text; } }

        void Rebuild()
        {
            var o = Options();
            if (export == null || exportKey != o.FileKey) { export = AiPrompt.Collect(data, o); exportKey = o.FileKey; }
            string name = savedPath != null && savedKey == o.FileKey ? Path.GetFileName(savedPath) : null;
            tbPrompt.Text = export.Rows.Count == 0 ? "" : AiPrompt.Build(data, o, export, name).Replace("\n", "\r\n").Replace("\r\r\n", "\r\n");
            bool none = export.Rows.Count == 0;
            lbSummary.Text = none ? "고른 범위에 쓴 내용이 아직 없습니다."
                : "학생 " + export.Students + "명 · 항목 " + export.ItemCount + "개 · " + export.Rows.Count + "줄 · 학생끼리 겹치는 문장 " + export.Dups.Count + "개";
            lbSummary.ForeColor = none ? Ui.Warn : Ui.Sub;
            btnSave.Enabled = btnCopy.Enabled = !none;
            if (savedPath != null && savedKey != o.FileKey)
                Status("담을 내용·개인정보 설정이 바뀌었습니다. 엑셀 파일을 다시 저장해 주세요.", Ui.CautionInk);
            else if (savedPath != null)
                Status("저장했습니다: " + Path.GetFileName(savedPath), Ui.Good);
            else
                Status("파일에는 내용을 쓴 칸만 들어갑니다. AI가 '고친 내용' 열을 채워 돌려줍니다.", Ui.Muted);
        }

        void Status(string text, Color color)
        {
            lbStatus.Text = text;
            lbStatus.ForeColor = color;
        }

        /// 시험용: 대화상자 없이 저장
        public void SaveExcelTo(string path)
        {
            var o = Options();
            if (export == null || exportKey != o.FileKey) Rebuild();
            savedPath = path; savedKey = o.FileKey;
            string prompt = AiPrompt.Build(data, o, export, Path.GetFileName(path));
            AiPrompt.SaveWorkbook(data, o, export, path, prompt);
            btnFolder.Visible = true;
            Rebuild();
        }

        void SaveExcel()
        {
            if (export == null || export.Rows.Count == 0) return;
            string dir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (savedPath != null) dir = Path.GetDirectoryName(savedPath);
            using (var d = new SaveFileDialog { Filter = "엑셀 파일 (*.xlsx)|*.xlsx", FileName = AiPrompt.DefaultFileName(data), InitialDirectory = dir, OverwritePrompt = true })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { SaveExcelTo(d.FileName); }
                catch (IOException ex)
                {
                    MessageBox.Show(this, "파일을 저장하지 못했습니다. 같은 이름의 파일이 엑셀에서 열려 있다면 닫고 다시 해 주세요.\r\n" + ex.Message, "엑셀 파일 저장");
                }
                catch (Exception ex) { MessageBox.Show(this, "파일을 저장하지 못했습니다.\r\n" + ex.Message, "엑셀 파일 저장"); }
            }
        }

        void OpenFolder()
        {
            if (savedPath == null || !File.Exists(savedPath)) return;
            try { Process.Start("explorer.exe", "/select,\"" + savedPath + "\""); } catch { }
        }

        void CopyPrompt()
        {
            if (tbPrompt.TextLength == 0) return;
            NeisSender.SetClipboard(tbPrompt.Text);
            if (savedPath == null || savedKey != Options().FileKey)
                Status("프롬프트를 복사했습니다. 엑셀 파일도 저장해서 AI 대화창에 함께 올려 주세요.", Ui.CautionInk);
            else
                Status("복사했습니다. AI 대화창에 " + Path.GetFileName(savedPath) + " 파일을 올리고 붙여넣어 보내세요.", Ui.Good);
        }

        /* ───────────── ② 돌려받은 파일 ───────────── */

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) && !(ActiveControl is TextBoxBase)) { PasteResult(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void OpenResult()
        {
            using (var d = new OpenFileDialog { Filter = "AI가 고친 파일 (*.xlsx;*.csv)|*.xlsx;*.xlsm;*.csv;*.tsv;*.txt|모든 파일 (*.*)|*.*" })
            {
                if (savedPath != null) d.InitialDirectory = Path.GetDirectoryName(savedPath);
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { LoadSheets(AiPrompt.ReadSheets(d.FileName), Path.GetFileName(d.FileName)); }
                catch (IOException ex) { MessageBox.Show(this, "파일을 읽지 못했습니다. 엑셀에서 열려 있다면 닫고 다시 해 주세요.\r\n" + ex.Message, "파일 열기"); }
                catch (Exception ex) { MessageBox.Show(this, "파일을 읽지 못했습니다.\r\n" + ex.Message, "파일 열기"); }
            }
        }

        void PasteResult()
        {
            string text = "";
            try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch { }
            if (text.Trim().Length == 0) { MessageBox.Show(this, "복사한 표가 없습니다. AI가 준 표(항목 코드 | 번호 | 고친 내용)를 복사한 뒤 다시 눌러 주세요.", "표 붙여넣기"); return; }
            LoadSheets(new List<KeyValuePair<string, List<string[]>>> { new KeyValuePair<string, List<string[]>>("붙여넣기", AiPrompt.ParseTable(text)) }, "붙여넣은 표");
        }

        /// 읽은 표를 학생·항목에 맞춰 미리보기 (시험에서도 씀)
        public void LoadSheets(List<KeyValuePair<string, List<string[]>>> sheets, string source)
        {
            lastSheets = sheets;
            lastSource = source;
            Reimport();
        }

        void Reimport()
        {
            if (lastSheets == null) return;
            result = AiPrompt.Import(data, lastSheets, chkClean.Checked);
            lbFile.Visible = true;
            lbFile.Text = "읽은 파일: " + lastSource + (result.Sheet != null && result.Sheet != lastSource && lastSheets.Count > 1 ? " · " + result.Sheet + " 시트" : "");
            loading = true;
            var keep = cbFilter.SelectedIndex > 0 ? cbFilter.SelectedItem as FilterItem : null;
            cbFilter.Items.Clear();
            cbFilter.Items.Add(new FilterItem { Key = null, Text = "바뀐 줄 모두 (" + result.Changes.Count + ")" });
            foreach (var g in result.Changes.GroupBy(c => c.Item.Key))
                cbFilter.Items.Add(new FilterItem { Key = g.Key, Text = AiPrompt.Group(g.First().Item) + " · " + AiPrompt.ShortLabel(g.First().Item) + " (" + g.Count() + ")" });
            int sel = 0;
            if (keep != null) for (int i = 1; i < cbFilter.Items.Count; i++) if (((FilterItem)cbFilter.Items[i]).Key == keep.Key) sel = i;
            cbFilter.SelectedIndex = sel;
            loading = false;
            FillGrid();
        }

        class FilterItem { public string Key, Text; public override string ToString() { return Text; } }

        void ClearResult()
        {
            result = null;
            visible.Clear();
            grid.Rows.Clear();
            cbFilter.Items.Clear();
            cbFilter.Items.Add(new FilterItem { Text = "바뀐 줄 모두" });
            cbFilter.SelectedIndex = 0;
            lbResult.Text = "아직 읽은 파일이 없습니다.";
            lbResult.ForeColor = Ui.Muted;
            btnApply.Enabled = false;
        }

        void FillGrid()
        {
            if (result == null) return;
            var f = cbFilter.SelectedItem as FilterItem;
            visible = result.Changes.Where(c => f == null || f.Key == null || c.Item.Key == f.Key).ToList();
            loading = true;
            grid.Rows.Clear();
            foreach (var c in visible)
            {
                int lim = AiPrompt.LimitOf(data, c.Item);
                int n = TextTools.Chars(c.New), old = TextTools.Chars(c.Old);
                int i = grid.Rows.Add(c.Use, AiPrompt.ShortLabel(c.Item), c.S.No, c.S.Name, old + " → " + n, c.New);
                var row = grid.Rows[i];
                row.Cells[5].ToolTipText = "원래: " + (c.Old.Length == 0 ? "비어 있음" : c.Old);
                if (n > lim) { row.Cells[4].Style.ForeColor = Ui.Warn; row.Cells[4].ToolTipText = "최대 " + lim + "자를 넘습니다."; }
                if (c.New.Contains(AiPrompt.MaskText)) row.Cells[5].Style.ForeColor = Ui.CautionInk;
            }
            loading = false;
            SizeRows(true);
            UpdateNotes();
        }

        void UpdateNotes()
        {
            var r = result;
            if (r == null) return;
            if (r.Error != null)
            {
                lbResult.Text = r.Error + " 프로그램이 만든 엑셀 파일 그대로 돌려 달라고 AI에게 다시 부탁해 보세요.";
                lbResult.ForeColor = Ui.Warn;
                UpdateApply();
                return;
            }
            int over = r.Changes.Count(c => TextTools.Chars(c.New) > AiPrompt.LimitOf(data, c.Item));
            int masked = r.Changes.Count(c => c.New.Contains(AiPrompt.MaskText));
            int dups = AiPrompt.DupsAfter(data, r.Changes);
            var notes = new List<string> { "바뀐 줄 " + r.Changes.Count };
            if (r.Same > 0) notes.Add("그대로 " + r.Same);
            if (r.Blank > 0) notes.Add("고친 내용 빈 줄 " + r.Blank);
            if (r.InPlace > 0) notes.Add("원래 내용 칸을 고친 줄 " + r.InPlace);
            if (over > 0) notes.Add("글자수 초과 " + over);
            if (dups > 0) notes.Add("적용 후에도 겹치는 문장 " + dups);
            if (masked > 0) notes.Add(AiPrompt.MaskText + " 남음 " + masked);
            if (r.Unknown > 0) notes.Add("찾지 못한 줄 " + r.Unknown);
            if (r.Repeated > 0) notes.Add("같은 줄 " + r.Repeated + "개 빼고 읽음");
            if (r.Missing > 0) notes.Add("파일에 없는 칸 " + r.Missing);
            lbResult.Text = string.Join(" · ", notes);
            lbResult.ForeColor = r.Changes.Count == 0 || over > 0 || r.Unknown > 0 ? Ui.Warn : dups > 0 || masked > 0 || r.Blank > 0 ? Ui.CautionInk : Ui.Sub;
            if (r.Changes.Count == 0 && r.Blank > 0) lbResult.Text += "  — AI가 '고친 내용' 열을 채우지 않았습니다.";
            UpdateApply();
        }

        int sizedWidth = -1;

        void SizeRows(bool force)
        {
            var pad = grid.DefaultCellStyle.Padding;
            int w = grid.Columns[5].Width - pad.Horizontal;
            if (w <= 0 || (!force && w == sizedWidth)) return;
            sizedWidth = w;
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            var font = grid.DefaultCellStyle.Font ?? grid.Font;
            int wItem = grid.Columns[1].Width - pad.Horizontal;
            for (int i = 0; i < grid.Rows.Count && i < visible.Count; i++)
            {
                int h = TextRenderer.MeasureText(visible[i].New, font, new Size(w, 0), flags).Height;
                h = Math.Max(h, TextRenderer.MeasureText(AiPrompt.ShortLabel(visible[i].Item), font, new Size(wItem, 0), flags).Height);
                h = Math.Max(Ui.S(34), h + pad.Vertical + Ui.S(2));
                if (grid.Rows[i].Height != h) grid.Rows[i].Height = h;
            }
        }

        void SetAll(bool on)
        {
            if (result == null) return;
            foreach (var c in visible) c.Use = on;
            loading = true;
            for (int i = 0; i < grid.Rows.Count; i++) grid.Rows[i].Cells[0].Value = on;
            loading = false;
            UpdateApply();
        }

        void UpdateApply()
        {
            int n = result == null ? 0 : result.Changes.Count(c => c.Use);
            btnApply.Text = n > 0 ? n + "줄 적용" : "적용";
            btnApply.Enabled = n > 0;
        }

        void Apply()
        {
            if (result == null) return;
            var use = result.Changes.Where(c => c.Use).ToList();
            if (use.Count == 0) return;
            int students = use.Select(c => c.S.Id).Distinct().Count(), items = use.Select(c => c.Item.Key).Distinct().Count();
            if (MessageBox.Show(this, use.Count + "줄(학생 " + students + "명, 항목 " + items + "개)을 AI가 고친 문장으로 바꿀까요?\r\n(바꾸기 전에 지금 자료를 백업합니다. ⋯ 메뉴의 백업에서 되살릴 수 있습니다.)",
                "AI 다듬기", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            ApplyNow();
            MessageBox.Show(this, use.Count + "줄을 바꿨습니다.\r\nAI가 고친 문장은 꼭 학생별로 읽어 보고 다듬어 주세요.", "AI 다듬기");
        }

        /// 시험용: 확인 없이 적용
        public int ApplyNow()
        {
            var use = result == null ? new List<AiPrompt.Change>() : result.Changes.Where(c => c.Use).ToList();
            if (use.Count == 0) return 0;
            if (!NoSave) { try { Storage.Save(data); Storage.Backup("before_ai"); } catch { } }
            foreach (var c in use) data.Set(c.Item.Key, c.S.Id, c.New);
            Changed = true;
            if (!NoSave) { try { Storage.Save(data); } catch { } }
            export = null;
            Rebuild();
            Reimport();
            return use.Count;
        }
    }
}
