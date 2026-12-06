// AI 다듬기 화면: ① 프롬프트 만들어 복사 → 개인 AI에 붙여넣기 → ② AI 답(표·엑셀)을 읽어 미리 보고 적용
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Saenggibu
{
    public class AiForm : Form
    {
        readonly AppData data;
        readonly List<Item> items;
        public bool NoSave;            // 시험용
        public bool Changed;

        ComboBox cbItem, cbLength;
        CheckBox chkDedup, chkNeg, chkSpell, chkMask, chkClean;
        TextBox tbExtra, tbPrompt;
        Label lbPrompt, lbResult;
        DataGridView grid;
        RoundButton btnApply;
        bool loading;

        class ResultRow { public Student S; public string Old, New; }
        List<ResultRow> results = new List<ResultRow>();

        public AiForm(AppData data, Item start)
        {
            this.data = data;
            items = Items.Build(data);
            Ui.Form(this, "AI 다듬기 — 내 AI에게 맡기고 결과를 다시 넣기", 1180, 720);
            MinimumSize = new Size(Ui.S(940), Ui.S(560));
            KeyPreview = true;

            // ── 왼쪽: ① 프롬프트 만들기
            var left = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(16), Ui.S(12)) };
            var t1 = Ui.Lbl("① 프롬프트 만들기", 11.5f, true);
            cbItem = Combo.Make(250, 10f, 34);
            foreach (var it in items) cbItem.Items.Add(it);
            cbItem.SelectedIndexChanged += (s, e) => { Rebuild(); ClearResult(); };
            chkDedup = Opt("학생끼리 겹치는 문장 바꾸기", true);
            chkNeg = Opt("부정 표현 다듬기", true);
            chkSpell = Opt("맞춤법·띄어쓰기", true);
            chkMask = Opt("문장 속 이름은 ○○으로 가리기", true);
            cbLength = Combo.Make(220, 10f, 34);
            cbLength.Items.AddRange(new object[] { "지금과 비슷하게", "최대 글자수에 가깝게 늘리기", "조금 짧게 줄이기" });
            cbLength.SelectedIndex = 0;
            cbLength.SelectedIndexChanged += (s, e) => Rebuild();
            tbExtra = new TextBox { Width = Ui.S(340), Font = Ui.F(10f) };
            Ui.Cue(tbExtra, "예: 협력하는 모습을 살려 주세요");
            tbExtra.TextChanged += (s, e) => Rebuild();

            var opts = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ui.Surface, Padding = new Padding(0, Ui.S(4), 0, Ui.S(8)) };
            var rItem = Ui.Row(Ui.Lbl("항목"), cbItem); rItem.Dock = DockStyle.None; rItem.Padding = Padding.Empty;
            var rChk1 = Ui.Row(chkDedup, chkNeg); rChk1.Dock = DockStyle.None; rChk1.Padding = Padding.Empty;
            var rChk2 = Ui.Row(chkSpell, chkMask); rChk2.Dock = DockStyle.None; rChk2.Padding = Padding.Empty;
            var rLen = Ui.Row(Ui.Lbl("길이"), cbLength); rLen.Dock = DockStyle.None; rLen.Padding = Padding.Empty;
            var rExtra = Ui.Row(Ui.Lbl("더 바라는 점"), tbExtra); rExtra.Dock = DockStyle.None; rExtra.Padding = Padding.Empty;
            opts.Controls.AddRange(new Control[] { t1, rItem, rChk1, rChk2, rLen, rExtra });

            tbPrompt = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = Ui.F(9.5f), BackColor = Color.FromArgb(0xF7, 0xF8, 0xFA), BorderStyle = BorderStyle.FixedSingle, WordWrap = true };
            lbPrompt = Ui.Lbl("", 9f, false, Ui.Muted);
            var copy = Ui.Btn("프롬프트 복사", (s, e) => CopyPrompt(), true);
            var lb1 = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Ui.Surface, Padding = new Padding(0, Ui.S(8), 0, 0) };
            lb1.ControlAdded += (s, e) => e.Control.Anchor = AnchorStyles.Left;
            lb1.Controls.Add(copy);
            lb1.Controls.Add(lbPrompt);
            var privacy = Ui.Lbl("학생 이름은 빼고 번호만 보냅니다. 학교의 AI 사용 지침을 확인해 주세요.", 9f, false, Ui.Muted);
            privacy.Dock = DockStyle.Bottom; privacy.AutoSize = false; privacy.Height = Ui.S(24);
            left.Controls.Add(tbPrompt);
            left.Controls.Add(opts);
            left.Controls.Add(lb1);
            left.Controls.Add(privacy);

            // ── 오른쪽: ② AI 답 넣기
            var right = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(16), Ui.S(12), Ui.S(16), Ui.S(12)) };
            var t2 = Ui.Lbl("② AI 답 넣기", 11.5f, true);
            var help = Ui.Lbl("AI의 답(표)을 통째로 복사한 뒤 [붙여넣기]를 누르거나, AI가 만든 엑셀·CSV 파일을 여세요.\r\n번호로 학생을 찾아 넣습니다. 미리 보고 [적용]을 눌러야 바뀝니다.", 9f, false, Ui.Muted);
            chkClean = Opt("특수문자·띄어쓰기 정리해서 넣기", true);
            chkClean.CheckedChanged += (s, e) => { if (results.Count > 0) ShowResult(lastParsed); };
            var bPaste = Ui.Btn("붙여넣기 (Ctrl+V)", (s, e) => PasteResult());
            var bOpen = Ui.Btn("엑셀·CSV 파일 열기…", (s, e) => OpenResult());
            var top2 = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ui.Surface, Padding = new Padding(0, Ui.S(4), 0, Ui.S(8)) };
            var rBtns = Ui.Row(bPaste, bOpen, chkClean); rBtns.Dock = DockStyle.None; rBtns.Padding = Padding.Empty;
            top2.Controls.AddRange(new Control[] { t2, help, rBtns });

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None, EditMode = DataGridViewEditMode.EditOnEnter, ShowCellToolTips = true,
            };
            Ui.Table(grid);
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Padding = new Padding(Ui.S(6), Ui.S(6), Ui.S(6), Ui.S(6));
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.TopLeft;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "use", HeaderText = "적용", Width = Ui.S(48) });
            grid.Columns.Add("no", "번호"); grid.Columns.Add("name", "이름"); grid.Columns.Add("len", "글자수"); grid.Columns.Add("text", "새 문장 (마우스를 올리면 지금 문장)");
            grid.Columns[1].Width = Ui.S(50); grid.Columns[2].Width = Ui.S(72); grid.Columns[3].Width = Ui.S(84);
            grid.Columns[4].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            for (int i = 1; i < 5; i++) { grid.Columns[i].ReadOnly = true; grid.Columns[i].SortMode = DataGridViewColumnSortMode.NotSortable; }
            grid.CellValueChanged += (s, e) => { if (!loading && e.ColumnIndex == 0) UpdateApply(); };
            grid.Resize += (s, e) => SizeRows(false);
            grid.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 4) return;
                e.Paint(e.CellBounds, e.PaintParts & ~DataGridViewPaintParts.ContentForeground);
                var pad = e.CellStyle.Padding;
                var b = e.CellBounds;
                TextRenderer.DrawText(e.Graphics, e.FormattedValue as string ?? "", e.CellStyle.Font,
                    new Rectangle(b.X + pad.Left, b.Y + pad.Top, b.Width - pad.Horizontal, b.Height - pad.Vertical), e.CellStyle.ForeColor,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
                e.Handled = true;
            };
            grid.CurrentCellDirtyStateChanged += (s, e) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };

            lbResult = Ui.Lbl("", 9.5f, false, Ui.Sub);
            lbResult.AutoSize = false; lbResult.Dock = DockStyle.Fill; lbResult.TextAlign = ContentAlignment.MiddleLeft;
            btnApply = Ui.Btn("적용", (s, e) => Apply(), true);
            btnApply.Enabled = false;
            var close = Ui.Btn("닫기", (s, e) => Close());
            CancelButton = close;
            var bar2 = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(52), BackColor = Ui.Surface, Padding = new Padding(0, Ui.S(10), 0, 0) };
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
            Load += (s, e) => { try { split.SplitterDistance = Math.Max(Ui.S(420), (split.Width - split.SplitterWidth) * 46 / 100); } catch { } };

            foreach (var c in new[] { chkDedup, chkNeg, chkSpell, chkMask }) c.CheckedChanged += (s, e) => Rebuild();
            int idx = start == null ? -1 : items.FindIndex(i => i.Key == start.Key);
            if (items.Count > 0) cbItem.SelectedIndex = Math.Max(0, idx);
            ClearResult();
        }

        static CheckBox Opt(string text, bool on)
        {
            return new CheckBox { Text = text, Checked = on, AutoSize = true, Font = Ui.F(10f), BackColor = Color.Transparent };
        }

        Item CurItem { get { return cbItem.SelectedItem as Item; } }

        int Limit
        {
            get { int n; return CurItem != null && data.Settings.Limits.TryGetValue(CurItem.Area, out n) ? n : 500; }
        }

        AiOptions Options()
        {
            return new AiOptions
            {
                Dedup = chkDedup.Checked, Negative = chkNeg.Checked, Spelling = chkSpell.Checked, Mask = chkMask.Checked,
                Length = cbLength.SelectedIndex, Extra = tbExtra.Text,
            };
        }

        /// 지금 설정으로 만든 프롬프트 (시험에서도 씀)
        public string PromptText { get { return tbPrompt.Text; } }

        void Rebuild()
        {
            if (CurItem == null) { tbPrompt.Text = ""; return; }
            int n, dups;
            tbPrompt.Text = AiPrompt.Build(data, CurItem, Limit, Options(), out n, out dups);
            lbPrompt.Text = n == 0 ? "이 항목에 쓴 내용이 아직 없습니다."
                : "학생 " + n + "명 · 겹치는 문장 " + dups + "개 · " + tbPrompt.TextLength.ToString("#,0") + "자";
            lbPrompt.ForeColor = n == 0 ? Ui.Warn : Ui.Muted;
        }

        void CopyPrompt()
        {
            if (tbPrompt.TextLength == 0 || CurItem == null) return;
            NeisSender.SetClipboard(tbPrompt.Text);
            lbPrompt.Text = "복사했습니다. 내 AI 대화창에 붙여넣어 보내세요.";
            lbPrompt.ForeColor = Ui.Good;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) && !(ActiveControl is TextBoxBase)) { PasteResult(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void PasteResult()
        {
            string text = "";
            try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch { }
            if (text.Trim().Length == 0) { MessageBox.Show(this, "복사한 글이 없습니다. AI의 답을 복사한 뒤 다시 눌러 주세요.", "붙여넣기"); return; }
            ShowResult(AiPrompt.ParseText(text));
        }

        void OpenResult()
        {
            using (var d = new OpenFileDialog { Filter = "AI 결과 파일 (*.xlsx;*.csv;*.tsv;*.txt)|*.xlsx;*.xlsm;*.csv;*.tsv;*.txt|모든 파일 (*.*)|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try { ShowResult(AiPrompt.ReadFile(d.FileName)); }
                catch (Exception ex) { MessageBox.Show(this, "파일을 읽지 못했습니다.\r\n" + ex.Message, "파일 열기"); }
            }
        }

        AiPrompt.Parsed lastParsed;

        void ClearResult()
        {
            results.Clear();
            lastParsed = null;
            grid.Rows.Clear();
            lbResult.Text = "아직 읽은 답이 없습니다.";
            lbResult.ForeColor = Ui.Muted;
            btnApply.Enabled = false;
        }

        /// 읽은 답을 학생 번호로 맞춰 미리보기 (시험에서도 씀)
        public void ShowResult(AiPrompt.Parsed p)
        {
            if (p == null || CurItem == null) return;
            lastParsed = p;
            results.Clear();
            var byNo = data.SortedStudents().GroupBy(s => s.No).ToDictionary(g => g.Key, g => g.First());
            int unknown = 0;
            foreach (var kv in p.Rows.OrderBy(k => k.Key))
            {
                Student s;
                if (!byNo.TryGetValue(kv.Key, out s)) { unknown++; continue; }
                var t = kv.Value.Trim();
                if (chkClean.Checked) t = TextTools.Clean(t, data.Settings.Replacements, true);
                results.Add(new ResultRow { S = s, Old = data.Get(CurItem.Key, s.Id) ?? "", New = t });
            }

            loading = true;
            grid.Rows.Clear();
            int lim = Limit, over = 0, masked = 0, same = 0;
            foreach (var r in results)
            {
                int n = TextTools.Chars(r.New), old = TextTools.Chars(r.Old);
                bool isSame = r.New == r.Old.Trim();
                int i = grid.Rows.Add(!isSame, r.S.No, r.S.Name, old + " → " + n, r.New);
                var row = grid.Rows[i];
                row.Cells[4].ToolTipText = "지금 문장: " + (r.Old.Length == 0 ? "비어 있음" : r.Old);
                if (n > lim) { over++; row.Cells[3].Style.ForeColor = Ui.Warn; }
                if (r.New.Contains(AiPrompt.MaskText)) { masked++; row.Cells[4].Style.ForeColor = Ui.CautionInk; }
                if (isSame) { same++; row.DefaultCellStyle.ForeColor = Ui.Muted; }
            }
            loading = false;
            SizeRows(true);

            // 결과 안에서도 같은 문장이 남았는지
            var drafts = results.Select(r => new AiPrompt.Draft { S = r.S, Text = r.New });
            int dups = AiPrompt.Duplicates(drafts).Count;
            var notes = new List<string> { results.Count + "명 읽음" };
            if (over > 0) notes.Add("글자수 초과 " + over + "명");
            if (dups > 0) notes.Add("아직 겹치는 문장 " + dups + "개");
            if (masked > 0) notes.Add(AiPrompt.MaskText + " 남음 " + masked + "명");
            if (same > 0) notes.Add("그대로 " + same + "명");
            if (unknown > 0) notes.Add("없는 번호 " + unknown + "줄");
            if (p.Skipped > 0) notes.Add("번호 없는 줄 " + p.Skipped + "개(줄바꿈된 문장일 수 있음)");
            if (p.Repeated > 0) notes.Add("같은 번호 " + p.Repeated + "줄 빼고 읽음");
            int missing = AiPrompt.Drafts(data, CurItem, false).Count(d => !p.Rows.ContainsKey(d.S.No));
            if (missing > 0) notes.Add("답에 없는 학생 " + missing + "명");
            lbResult.Text = results.Count == 0 ? "번호와 문장을 찾지 못했습니다. AI에게 '번호 | 문장 표로 다시 달라'고 해 보세요." : string.Join(" · ", notes);
            lbResult.ForeColor = results.Count == 0 || over > 0 || p.Skipped > 0 ? Ui.Warn : dups > 0 || masked > 0 ? Ui.CautionInk : Ui.Sub;
            UpdateApply();
        }

        int sizedWidth = -1;

        /// 줄 높이를 문장 길이에 맞춤
        void SizeRows(bool force)
        {
            var pad = grid.DefaultCellStyle.Padding;
            int w = grid.Columns[4].Width - pad.Horizontal;
            if (w <= 0 || (!force && w == sizedWidth)) return;
            sizedWidth = w;
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            var font = grid.DefaultCellStyle.Font ?? grid.Font;
            for (int i = 0; i < grid.Rows.Count && i < results.Count; i++)
            {
                int h = Math.Max(Ui.S(32), TextRenderer.MeasureText(results[i].New, font, new Size(w, 0), flags).Height + pad.Vertical + Ui.S(2));
                if (grid.Rows[i].Height != h) grid.Rows[i].Height = h;
            }
        }

        int CheckedCount()
        {
            int n = 0;
            foreach (DataGridViewRow r in grid.Rows) if (r.Cells[0].Value is bool && (bool)r.Cells[0].Value) n++;
            return n;
        }

        void UpdateApply()
        {
            int n = CheckedCount();
            btnApply.Text = n > 0 ? n + "명 적용" : "적용";
            btnApply.Enabled = n > 0;
        }

        void Apply()
        {
            int n = CheckedCount();
            if (n == 0 || CurItem == null) return;
            if (MessageBox.Show(this, CurItem.Label + " 항목에서 " + n + "명의 문장을 AI 답으로 바꿀까요?\r\n(바꾸기 전에 지금 자료를 백업합니다. 백업·불러오기 메뉴에서 되살릴 수 있습니다.)",
                "AI 다듬기", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (!NoSave) { try { Storage.Save(data); Storage.Backup("before_ai"); } catch { } }
            for (int i = 0; i < grid.Rows.Count && i < results.Count; i++)
            {
                var v = grid.Rows[i].Cells[0].Value;
                if (v is bool && (bool)v) data.Set(CurItem.Key, results[i].S.Id, results[i].New);
            }
            Changed = true;
            if (!NoSave) { try { Storage.Save(data); } catch { } }
            MessageBox.Show(this, n + "명의 문장을 바꿨습니다.\r\nAI가 고친 문장은 꼭 학생별로 읽어 보고 다듬어 주세요.", "AI 다듬기");
            Rebuild();
            ShowResult(lastParsed);
        }
    }
}
