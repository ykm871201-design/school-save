// 수행평가(주제별 상·중·하) 입력 → 문장 자동 작성
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Saenggibu
{
    public class AssessForm : Form
    {
        readonly AppData data;
        readonly List<Item> items;
        ComboBox cbItem;
        DataGridView grid;
        Label lbInfo;
        List<Student> students;
        Assessment cur;

        public AssessForm(AppData data, Item start)
        {
            this.data = data;
            items = Items.Build(data);
            Ui.Form(this, "수행평가로 작성", 1100, 700);
            MinimumSize = new Size(Ui.S(800), Ui.S(500));
            students = data.SortedStudents();

            cbItem = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(270), MaxDropDownItems = 30 };
            foreach (var it in items) cbItem.Items.Add(it);
            cbItem.SelectedIndexChanged += (s, e) => LoadItem();

            var r1 = Ui.Row(Ui.Lbl("항목"), cbItem,
                Ui.Btn("예시문에서 주제 고르기", (s, e) => PickTopics(), true),
                Ui.Btn("주제 직접 만들기", (s, e) => AddCustom()),
                Ui.Btn("선택한 열(주제) 빼기", (s, e) => RemoveTopic()),
                Ui.Btn("◀ 열 이동", (s, e) => ShiftTopic(-1)),
                Ui.Btn("열 이동 ▶", (s, e) => ShiftTopic(1)));
            var help = Ui.Lbl("칸을 누르면 상 → 중 → 하 → 빈칸 순으로 바뀝니다.  키보드: 1=상 2=중 3=하 0/Delete=지우기 (입력 후 아래 칸으로).  머리글을 오른쪽 클릭하면 열 전체 채우기.", 9f, false, Ui.Muted);
            help.Dock = DockStyle.Top; help.Padding = new Padding(Ui.S(8), 0, 0, Ui.S(4));

            grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = true,
                BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            };
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.DefaultCellStyle.Font = Ui.FB(11f);
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 236, 153);
            grid.DefaultCellStyle.SelectionForeColor = Ui.Ink;
            grid.CellClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex >= 2) Cycle(e.RowIndex, e.ColumnIndex); };
            grid.KeyDown += OnGridKey;
            grid.ColumnHeaderMouseClick += (s, e) => { if (e.Button == MouseButtons.Right && e.ColumnIndex >= 2) ColumnMenu(e.ColumnIndex); };
            grid.CellToolTipTextNeeded += (s, e) =>
            {
                if (e.ColumnIndex < 2 || cur == null) return;
                var tp = cur.Topics[e.ColumnIndex - 2];
                e.ToolTipText = tp.Topic + "\r\n상: " + At(tp.S, 0) + "\r\n중: " + At(tp.S, 1) + "\r\n하: " + At(tp.S, 2);
            };

            lbInfo = Ui.Lbl("", 9.5f, false, Ui.Muted);
            var rbEmpty = new RadioButton { Text = "빈 학생만", Checked = true, AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(8), Ui.S(3), 0) };
            var rbAppend = new RadioButton { Text = "기존 내용 뒤에 붙이기", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(8), Ui.S(3), 0) };
            var rbOver = new RadioButton { Text = "모두 새로 쓰기(덮어쓰기)", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(8), Ui.S(3), 0) };
            var gen = Ui.Btn("문장 자동 작성", (s, e) => Generate(rbEmpty.Checked ? 0 : rbAppend.Checked ? 1 : 2), true);
            var close = Ui.Btn("닫기", (s, e) => Close());
            var bottom = Ui.Row(gen, rbEmpty, rbAppend, rbOver, lbInfo, close);
            bottom.Dock = DockStyle.Bottom;
            CancelButton = close;

            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8), 0, Ui.S(8), 0) };
            wrap.Controls.Add(grid);
            Controls.Add(wrap);
            Controls.Add(help);
            Controls.Add(r1);
            Controls.Add(bottom);

            int idx = start == null ? 0 : items.FindIndex(i => i.Key == start.Key);
            cbItem.SelectedIndex = Math.Max(0, idx);
        }

        static string At(List<string> l, int i) { return i < l.Count ? l[i] : ""; }

        Item CurItem { get { return (Item)cbItem.SelectedItem; } }

        void LoadItem()
        {
            cur = data.GetAssessment(CurItem.Key, true);
            grid.Columns.Clear();
            grid.Rows.Clear();
            grid.Columns.Add("no", "번호");
            grid.Columns.Add("name", "이름");
            grid.Columns[0].Width = Ui.S(58); grid.Columns[1].Width = Ui.S(84);
            grid.Columns[0].DefaultCellStyle.Font = Ui.F(10f); grid.Columns[1].DefaultCellStyle.Font = Ui.F(10f);
            grid.Columns[0].Frozen = true; grid.Columns[1].Frozen = true;
            foreach (var tp in cur.Topics)
            {
                int c = grid.Columns.Add("t" + tp.Id, tp.Topic);
                grid.Columns[c].Width = Ui.S(96);
                grid.Columns[c].SortMode = DataGridViewColumnSortMode.NotSortable;
            }
            foreach (var s in students)
            {
                var vals = new object[2 + cur.Topics.Count];
                vals[0] = s.No; vals[1] = s.Name;
                int i = grid.Rows.Add(vals);
                for (int k = 0; k < cur.Topics.Count; k++) PaintCell(i, k + 2);
            }
            UpdateInfo();
        }

        void PaintCell(int row, int col)
        {
            var tp = cur.Topics[col - 2];
            int lv;
            var cell = grid.Rows[row].Cells[col];
            if (tp.Levels.TryGetValue(students[row].Id, out lv) && lv >= 0 && lv <= 2)
            {
                cell.Value = Bank.LevelNames[lv];
                cell.Style.ForeColor = Ui.LevelColor(lv);
            }
            else { cell.Value = ""; }
        }

        void SetLevel(int row, int col, int lv)
        {
            if (col < 2 || row < 0) return;
            var tp = cur.Topics[col - 2];
            if (lv < 0) tp.Levels.Remove(students[row].Id); else tp.Levels[students[row].Id] = lv;
            PaintCell(row, col);
        }

        void Cycle(int row, int col)
        {
            if (grid.SelectedCells.Count > 1) return;
            int lv;
            var tp = cur.Topics[col - 2];
            if (!tp.Levels.TryGetValue(students[row].Id, out lv)) lv = -1;
            int next = lv == -1 ? 0 : lv == 2 ? -1 : lv + 1;
            SetLevel(row, col, next);
            UpdateInfo();
        }

        void OnGridKey(object sender, KeyEventArgs e)
        {
            int lv = -2;
            switch (e.KeyCode)
            {
                case Keys.D1: case Keys.NumPad1: lv = 0; break;
                case Keys.D2: case Keys.NumPad2: lv = 1; break;
                case Keys.D3: case Keys.NumPad3: lv = 2; break;
                case Keys.D0: case Keys.NumPad0: case Keys.Delete: case Keys.Back: lv = -1; break;
            }
            if (lv == -2) return;
            e.Handled = true; e.SuppressKeyPress = true;
            var cells = grid.SelectedCells.Cast<DataGridViewCell>().Where(c => c.ColumnIndex >= 2).ToList();
            foreach (var c in cells) SetLevel(c.RowIndex, c.ColumnIndex, lv);
            if (cells.Count == 1)
            {
                var c = cells[0];
                if (c.RowIndex + 1 < grid.Rows.Count) grid.CurrentCell = grid.Rows[c.RowIndex + 1].Cells[c.ColumnIndex];
            }
            UpdateInfo();
        }

        void ColumnMenu(int col)
        {
            var m = new ContextMenuStrip { Font = Ui.F(10f) };
            for (int lv = 0; lv < 3; lv++)
            {
                int l = lv;
                m.Items.Add("빈칸을 모두 '" + Bank.LevelNames[lv] + "'(으)로", null, (s, e) => FillColumn(col, l, false));
            }
            m.Items.Add("열 전체를 '중'으로", null, (s, e) => FillColumn(col, 1, true));
            m.Items.Add("열 전체 지우기", null, (s, e) => FillColumn(col, -1, true));
            m.Items.Add(new ToolStripSeparator());
            var tp = cur.Topics[col - 2];
            m.Items.Add("이 주제 문장 고치기…", null, (s, e) => EditTopic(tp));
            m.Show(Cursor.Position);
        }

        void FillColumn(int col, int lv, bool all)
        {
            var tp = cur.Topics[col - 2];
            for (int r = 0; r < students.Count; r++)
                if (all || !tp.Levels.ContainsKey(students[r].Id)) SetLevel(r, col, lv);
            UpdateInfo();
        }

        void UpdateInfo()
        {
            if (cur == null) return;
            int filled = students.Count(s => cur.Topics.Any(t => t.Levels.ContainsKey(s.Id)));
            lbInfo.Text = "  주제 " + cur.Topics.Count + "개 · 평가 입력된 학생 " + filled + "/" + students.Count + "명";
        }

        int SelectedTopicCol()
        {
            if (grid.CurrentCell == null || grid.CurrentCell.ColumnIndex < 2) return -1;
            return grid.CurrentCell.ColumnIndex;
        }

        void RemoveTopic()
        {
            int c = SelectedTopicCol();
            if (c < 0) { MessageBox.Show(this, "뺄 주제 열의 칸을 하나 고르세요.", "수행평가"); return; }
            var tp = cur.Topics[c - 2];
            if (tp.Levels.Count > 0 && MessageBox.Show(this, "'" + tp.Topic + "' 주제와 입력한 평가를 뺄까요?", "수행평가", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            cur.Topics.RemoveAt(c - 2);
            LoadItem();
        }

        void ShiftTopic(int d)
        {
            int c = SelectedTopicCol();
            if (c < 0) return;
            int i = c - 2, j = i + d;
            if (j < 0 || j >= cur.Topics.Count) return;
            var t = cur.Topics[i]; cur.Topics[i] = cur.Topics[j]; cur.Topics[j] = t;
            int row = grid.CurrentCell.RowIndex;
            LoadItem();
            grid.CurrentCell = grid.Rows[row].Cells[j + 2];
        }

        void AddTopic(string cat, string topic, List<string> s)
        {
            if (cur.Topics.Any(t => t.Topic == topic && t.S.SequenceEqual(s))) return;
            cur.Topics.Add(new AssessTopic { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Category = cat, Topic = topic, S = s.ToList() });
        }

        void PickTopics()
        {
            var pool = Bank.For(CurItem, data).Where(b => b.S.Count >= 2).ToList();
            if (pool.Count == 0) { MessageBox.Show(this, "이 항목에 쓸 수 있는 예시문 주제가 없습니다. [주제 직접 만들기]를 쓰세요.", "수행평가"); return; }
            using (var f = new Form())
            {
                Ui.Form(f, "예시문에서 주제 고르기 — " + CurItem.Label, 760, 560);
                var search = new TextBox { Width = Ui.S(220) };
                var list = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, Font = Ui.F(10f) };
                list.Columns.Add("분류", Ui.S(130)); list.Columns.Add("주제", Ui.S(160)); list.Columns.Add("상 문장 (미리보기)", Ui.S(420));
                var checkedSet = new HashSet<BankItem>();
                Action fill = () =>
                {
                    list.BeginUpdate(); list.Items.Clear();
                    string q = search.Text.Trim();
                    foreach (var b in pool)
                    {
                        if (q.Length > 0 && !(b.Topic + b.Category + string.Join("", b.S)).Contains(q)) continue;
                        var lv = new ListViewItem(new[] { b.Category, b.Topic, TextTools.Ellipsis(At(b.S, 0), 70) }) { Tag = b, Checked = checkedSet.Contains(b) };
                        list.Items.Add(lv);
                    }
                    list.EndUpdate();
                };
                list.ItemChecked += (s, e) => { var b = (BankItem)e.Item.Tag; if (e.Item.Checked) checkedSet.Add(b); else checkedSet.Remove(b); };
                search.TextChanged += (s, e) => fill();
                fill();
                var ok = Ui.Btn("추가", (s, e) => { f.DialogResult = DialogResult.OK; }, true);
                var cancel = Ui.Btn("취소", (s, e) => { f.DialogResult = DialogResult.Cancel; });
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(Ui.S(6)) };
                bar.Controls.Add(ok); bar.Controls.Add(cancel);
                var top = Ui.Row(Ui.Lbl("찾기"), search, Ui.Lbl("  평가할 주제를 체크하세요 (수행평가 영역 순서대로).", 9f, false, Ui.Muted));
                var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8), 0, Ui.S(8), 0) };
                wrap.Controls.Add(list);
                f.Controls.Add(wrap); f.Controls.Add(top); f.Controls.Add(bar);
                f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                foreach (var b in pool.Where(checkedSet.Contains)) AddTopic(b.Category, b.Topic, b.S);
            }
            LoadItem();
        }

        void AddCustom()
        {
            var tp = new AssessTopic { Id = Guid.NewGuid().ToString("N").Substring(0, 8), Category = "직접", Topic = "", S = new List<string> { "", "", "" } };
            if (!EditTopicDialog(tp)) return;
            cur.Topics.Add(tp);
            LoadItem();
        }

        void EditTopic(AssessTopic tp)
        {
            if (EditTopicDialog(tp)) LoadItem();
        }

        bool EditTopicDialog(AssessTopic tp)
        {
            using (var f = new Form())
            {
                Ui.Form(f, "수행평가 주제", 640, 430);
                var tbT = new TextBox { Text = tp.Topic, Width = Ui.S(400), Font = Ui.F(11f) };
                var boxes = new TextBox[3];
                var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(Ui.S(10)) };
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.S(60)));
                panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                panel.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.S(40)));
                panel.Controls.Add(Ui.Lbl("주제"), 0, 0); panel.Controls.Add(tbT, 1, 0);
                for (int i = 0; i < 3; i++)
                {
                    panel.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
                    boxes[i] = new TextBox { Text = At(tp.S, i), Multiline = true, Dock = DockStyle.Fill, Font = Ui.F(10.5f), ScrollBars = ScrollBars.Vertical };
                    var l = Ui.Lbl(Bank.LevelNames[i], 11f, true, Ui.LevelColor(i));
                    panel.Controls.Add(l, 0, i + 1); panel.Controls.Add(boxes[i], 1, i + 1);
                }
                var ok = Ui.Btn("확인", (s, e) => { f.DialogResult = DialogResult.OK; }, true);
                var cancel = Ui.Btn("취소", (s, e) => { f.DialogResult = DialogResult.Cancel; });
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(Ui.S(6)) };
                bar.Controls.Add(ok); bar.Controls.Add(cancel);
                f.Controls.Add(panel); f.Controls.Add(bar);
                f.CancelButton = cancel;
                while (true)
                {
                    if (f.ShowDialog(this) != DialogResult.OK) return false;
                    if (tbT.Text.Trim().Length == 0 || boxes.All(b => b.Text.Trim().Length == 0))
                    { MessageBox.Show(f, "주제와 문장을 하나 이상 입력하세요.", "수행평가"); continue; }
                    break;
                }
                tp.Topic = tbT.Text.Trim();
                tp.S = boxes.Select(b => TextTools.Clean(b.Text, data.Settings.Replacements, true)).ToList();
                return true;
            }
        }

        /// mode 0: 빈 학생만, 1: 뒤에 붙이기, 2: 덮어쓰기
        void Generate(int mode)
        {
            if (cur.Topics.Count == 0) { MessageBox.Show(this, "먼저 주제를 추가하고 상·중·하를 입력하세요.", "수행평가"); return; }
            int made = 0, skipped = 0, none = 0;
            var results = new List<KeyValuePair<Student, string>>();
            foreach (var s in students)
            {
                string text = "";
                foreach (var tp in cur.Topics)
                {
                    int lv;
                    if (tp.Levels.TryGetValue(s.Id, out lv) && lv >= 0 && lv < tp.S.Count && tp.S[lv].Trim().Length > 0)
                        text = TextTools.Append(text, tp.S[lv]);
                }
                if (text.Length == 0) { none++; continue; }
                var old = data.Get(CurItem.Key, s.Id);
                if (mode == 0 && old.Trim().Length > 0) { skipped++; continue; }
                results.Add(new KeyValuePair<Student, string>(s, mode == 1 ? TextTools.Append(old, text) : text));
            }
            if (results.Count == 0)
            {
                MessageBox.Show(this, "새로 쓸 학생이 없습니다." + (skipped > 0 ? "\r\n이미 내용이 있는 학생 " + skipped + "명은 건너뛰었습니다." : ""), "수행평가");
                return;
            }
            string msg = results.Count + "명의 문장을 " + (mode == 2 ? "새로 씁니다(기존 내용 덮어씀)" : mode == 1 ? "기존 내용 뒤에 붙입니다" : "씁니다") + ".";
            if (mode == 2) msg += "\r\n덮어쓰기 전에 백업을 만듭니다.";
            if (MessageBox.Show(this, msg + "\r\n계속할까요?", "문장 자동 작성", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            if (mode == 2) { try { Storage.Save(data); Storage.Backup("before_assess"); } catch { } }
            int limit;
            if (!data.Settings.Limits.TryGetValue(CurItem.Area, out limit)) limit = 500;
            int over = 0;
            foreach (var kv in results)
            {
                data.Set(CurItem.Key, kv.Key.Id, kv.Value);
                if (TextTools.Chars(kv.Value) > limit) over++;
                made++;
            }
            try { Storage.Save(data); } catch { }
            MessageBox.Show(this, made + "명 작성 완료." +
                (skipped > 0 ? "\r\n이미 내용이 있어 건너뜀: " + skipped + "명" : "") +
                (none > 0 ? "\r\n평가 입력이 없어 건너뜀: " + none + "명" : "") +
                (over > 0 ? "\r\n글자수 초과: " + over + "명 (메인 화면에서 빨간색으로 보입니다)" : "") +
                "\r\n\r\n같은 수준의 학생은 문장이 같아지니, 메인 화면에서 학생별로 조금씩 다듬어 주세요.", "문장 자동 작성");
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { Storage.Save(data); } catch { }
            base.OnFormClosing(e);
        }
    }
}
