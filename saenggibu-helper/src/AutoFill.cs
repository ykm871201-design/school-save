// 교과 자동 배치: 학생 수준(상·중·하)에 맞는 예시문을 골라 글자수에 맞게 자동으로 채움
// 같은 문장은 정해진 학생 수(기본 3명)까지만 쓰고, 학생마다 되도록 다른 문장이 가도록 섞음
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Saenggibu
{
    /// 배치 계산 (화면과 떨어져 있어 자체 시험에서 확인)
    public static class AutoFill
    {
        public class Result
        {
            public Dictionary<string, List<int>> Picks = new Dictionary<string, List<int>>(); // 학생Id -> 고른 예시문 번호(pool 순서)
            public Dictionary<string, string> Texts = new Dictionary<string, string>();
            public int Relaxed;   // 문장이 모자라 최대 학생 수를 넘겨 쓴 횟수
            public int MaxUse;    // 한 문장을 쓴 최대 학생 수
        }

        static string Sent(BankItem b, int lv)
        {
            return lv >= 0 && lv < b.S.Count ? (b.S[lv] ?? "").Trim() : "";
        }

        /// sids: 배치할 학생, levels: 학생 수준, pool: 쓸 예시문(단원 순서), room: 학생별로 쓸 수 있는 최대 글자수
        public static Result Plan(IList<string> sids, IDictionary<string, int> levels, IList<BankItem> pool,
            int target, IDictionary<string, int> room, int maxShare, Random rnd)
        {
            var res = new Result();
            if (maxShare < 1) maxShare = 1;
            var use = new Dictionary<int, int>();                 // 문장 -> 쓴 학생 수
            var owners = new Dictionary<int, List<string>>();     // 문장 -> 쓴 학생
            var pair = new Dictionary<string, int>();             // 두 학생이 함께 쓴 문장 수
            var order = sids.Where(s => levels.ContainsKey(s) && levels[s] >= 0 && levels[s] <= 2).OrderBy(s => rnd.Next()).ToList();

            foreach (var sid in order)
            {
                int lv = levels[sid];
                int max;
                if (!room.TryGetValue(sid, out max)) max = target;
                int want = Math.Min(target, max);
                var picked = new List<int>();
                var cats = new Dictionary<string, int>();
                int len = 0;
                while (len < want - 10)
                {
                    int best = -1, bestAdd = 0;
                    double bestScore = double.MaxValue;
                    for (int i = 0; i < pool.Count; i++)
                    {
                        string s = Sent(pool[i], lv);
                        if (s.Length == 0 || picked.Contains(i)) continue;
                        int add = (len == 0 ? 0 : 1) + TextTools.Chars(s);
                        if (len + add > max) continue;
                        int key = i * 3 + lv, u, c;
                        use.TryGetValue(key, out u);
                        double score = (u >= maxShare ? 10000 : 0) + u * 10;
                        List<string> who;
                        if (owners.TryGetValue(key, out who))
                            foreach (var o in who) { int n; pair.TryGetValue(PairKey(sid, o), out n); score += 8 * n; }
                        cats.TryGetValue(pool[i].Category ?? "", out c);
                        score += 3 * c;                                         // 여러 단원에서 고르게
                        int newLen = len + add;
                        if (newLen > want + 20) score += 6 + (newLen - want) / 10.0; // 목표 글자수를 크게 넘지 않게
                        score += rnd.NextDouble() * 4;
                        if (score < bestScore) { bestScore = score; best = i; bestAdd = add; }
                    }
                    if (best < 0) break;
                    int bk = best * 3 + lv, bu;
                    if (bestScore >= 10000) res.Relaxed++;
                    List<string> bw;
                    if (!owners.TryGetValue(bk, out bw)) { bw = new List<string>(); owners[bk] = bw; }
                    foreach (var o in bw) { string pk = PairKey(sid, o); int n; pair.TryGetValue(pk, out n); pair[pk] = n + 1; }
                    bw.Add(sid);
                    use.TryGetValue(bk, out bu); use[bk] = bu + 1;
                    res.MaxUse = Math.Max(res.MaxUse, bu + 1);
                    int bc; string cat = pool[best].Category ?? "";
                    cats.TryGetValue(cat, out bc); cats[cat] = bc + 1;
                    picked.Add(best);
                    len += bestAdd;
                }
                picked.Sort();
                string text = "";
                foreach (var i in picked) text = TextTools.Append(text, Sent(pool[i], lv));
                res.Picks[sid] = picked;
                res.Texts[sid] = text;
            }
            return res;
        }

        /// 고른 범위로 배치하면 같은 문장을 maxShare명보다 많이 써야 할 것 같은 수준(0상 1중 2하)
        public static List<int> Short(IList<BankItem> pool, IEnumerable<int> studentLevels, int target, int maxShare)
        {
            var res = new List<int>();
            var counts = new int[3];
            foreach (var l in studentLevels) if (l >= 0 && l <= 2) counts[l]++;
            for (int lv = 0; lv < 3; lv++)
            {
                if (counts[lv] == 0) continue;
                var lens = pool.Select(b => Sent(b, lv)).Where(s => s.Length > 0).Select(s => TextTools.Chars(s) + 1).ToList();
                if (lens.Count == 0) { res.Add(lv); continue; }
                double avg = lens.Average();
                int need = Math.Min(lens.Count, (int)Math.Ceiling(target / avg));
                if ((long)counts[lv] * need > (long)lens.Count * Math.Max(1, maxShare)) res.Add(lv);
            }
            return res;
        }

        static string PairKey(string a, string b)
        {
            return string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a;
        }
    }

    public class AutoFillForm : Form
    {
        readonly AppData data;
        readonly List<Item> items;
        readonly List<Student> students;
        ComboBox cbItem;
        DataGridView grid;
        CheckedListBox cats;
        NumericUpDown nuTarget, nuShare;
        RadioButton rbEmpty, rbAppend, rbOver;
        Label lbCount, lbLimit, lbPool;
        bool loading;
        public bool NoSave;   // 자체 시험 화면 캡처용: 닫을 때 저장하지 않음

        class CatEntry
        {
            public string Name;
            public bool Unit;
            public int Count;
            public override string ToString() { return (Unit ? "[단원] " : "[영역] ") + Name + "  (" + Count + ")"; }
        }

        public AutoFillForm(AppData data, Item start)
        {
            this.data = data;
            items = Items.Build(data).Where(i => i.Area == "교과").ToList();
            students = data.SortedStudents();
            Ui.Form(this, "교과 자동 배치 — 수준에 맞는 예시문을 학생마다 다르게", 1060, 700);
            MinimumSize = new Size(Ui.S(860), Ui.S(560));

            cbItem = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(240), MaxDropDownItems = 30 };
            foreach (var it in items) cbItem.Items.Add(it);
            cbItem.SelectedIndexChanged += (s, e) => { SaveSetting(); LoadItem(); };
            var top = Ui.Row(Ui.Lbl("항목"), cbItem,
                Ui.Lbl("  ① 학생 수준 입력 → ② 예시문 범위·글자수 고르기 → ③ [자동 배치]", 9.5f, false, Ui.Muted));

            // ---- 왼쪽: 학생 수준 ----
            grid = new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, MultiSelect = true,
                BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None, AllowUserToResizeColumns = false,
            };
            grid.DefaultCellStyle.Font = Ui.F(10.5f);
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 236, 153);
            grid.DefaultCellStyle.SelectionForeColor = Ui.Ink;
            grid.Columns.Add("no", "번호"); grid.Columns.Add("name", "이름"); grid.Columns.Add("lv", "수준"); grid.Columns.Add("len", "지금 글자수");
            grid.Columns[0].Width = Ui.S(56); grid.Columns[1].Width = Ui.S(90); grid.Columns[2].Width = Ui.S(70); grid.Columns[3].Width = Ui.S(96);
            grid.Columns[2].DefaultCellStyle.Font = Ui.FB(11f);
            grid.Columns[2].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.Columns[3].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            foreach (var st in students) grid.Rows.Add(st.No, st.Name, "", "");
            grid.CellClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 2 && grid.SelectedCells.Count <= 1) Cycle(e.RowIndex); };
            grid.KeyDown += OnGridKey;

            var levelBar = Ui.Row(Ui.Btn("빈칸 모두 '중'", (s, e) => FillLevels(1, false)),
                Ui.Btn("모두 지우기", (s, e) => { if (Confirm("이 과목의 학생 수준을 모두 지울까요?")) FillLevels(-1, true); }));
            var lvHelp = Ui.Lbl("수준 칸을 누르면 상 → 중 → 하 → 빈칸.\r\n키보드: 1=상 2=중 3=하 0=지우기 (여러 칸 골라서 한 번에)\r\n수준은 과목마다 한 번만 넣으면 1·2학기에 함께 씁니다.", 9f, false, Ui.Muted);
            lvHelp.Dock = DockStyle.Top;
            lbCount = Ui.Lbl("", 9.5f, true, Ui.Ink);
            lbCount.Dock = DockStyle.Bottom;
            var left = new Panel { Dock = DockStyle.Left, Width = Ui.S(360), Padding = new Padding(Ui.S(8), 0, Ui.S(4), 0) };
            left.Controls.Add(grid); left.Controls.Add(lvHelp); left.Controls.Add(levelBar); left.Controls.Add(lbCount);

            // ---- 오른쪽: 범위와 설정 ----
            cats = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, Font = Ui.F(10f), IntegralHeight = false };
            cats.ItemCheck += (s, e) => { if (!loading) BeginInvoke(new Action(UpdatePool)); };
            var catBar = Ui.Row(Ui.Lbl("예시문 범위", 10.5f, true),
                Ui.Btn("단원만", (s, e) => CheckCats(c => c.Unit)),
                Ui.Btn("모두 선택", (s, e) => CheckCats(c => true)),
                Ui.Btn("모두 해제", (s, e) => CheckCats(c => false)));
            lbPool = Ui.Lbl("", 9f, false, Ui.Muted);
            lbPool.AutoSize = false; lbPool.Height = Ui.S(46);
            lbPool.Dock = DockStyle.Bottom;
            var catWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(4), 0, Ui.S(8), 0) };
            catWrap.Controls.Add(cats); catWrap.Controls.Add(catBar); catWrap.Controls.Add(lbPool);

            nuTarget = new NumericUpDown { Minimum = 50, Maximum = 500, Increment = 10, Value = 200, Width = Ui.S(80), Font = Ui.F(11f) };
            nuShare = new NumericUpDown { Minimum = 1, Maximum = 20, Value = 3, Width = Ui.S(60), Font = Ui.F(11f) };
            nuTarget.ValueChanged += (s, e) => { if (!loading) UpdatePool(); };
            nuShare.ValueChanged += (s, e) => { if (!loading) UpdatePool(); };
            lbLimit = Ui.Lbl("", 9f, false, Ui.Muted);
            var tbRow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(Ui.S(4)) };
            foreach (var n in new[] { 100, 150, 200, 250, 300, 400 })
            {
                int v = n;
                var b = Ui.Btn(v + "자", (s, e) => { nuTarget.Value = Math.Min(nuTarget.Maximum, v); });
                tbRow.Controls.Add(b);
            }
            var r1 = Ui.Row(Ui.Lbl("한 학생당 글자수", 10.5f, true), nuTarget, lbLimit);
            var r2 = Ui.Row(Ui.Lbl("같은 문장은 최대", 10.5f, true), nuShare, Ui.Lbl("명까지 (학생끼리 겹치는 정도)", 9.5f, false, Ui.Muted));
            rbEmpty = new RadioButton { Text = "빈 학생만 쓰기", Checked = true, AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(3), 0) };
            rbAppend = new RadioButton { Text = "기존 내용 뒤에 붙이기", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(3), 0) };
            rbOver = new RadioButton { Text = "모두 새로 쓰기 (백업 후 덮어쓰기)", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(3), 0) };
            var r3 = Ui.Row(Ui.Lbl("이미 쓴 내용이 있으면", 10.5f, true), rbEmpty, rbAppend, rbOver);
            var go = Ui.Btn("자동 배치 (미리보기)", (s, e) => Run(), true);
            go.Font = Ui.FB(11.5f);
            var close = Ui.Btn("닫기", (s, e) => Close());
            var r4 = Ui.Row(go, close);
            CancelButton = close;
            // 나중에 넣은 것이 위에 놓임: 위에서부터 r1, tbRow, r2, r3, r4
            var opts = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(290) };
            opts.Controls.Add(r4); opts.Controls.Add(r3); opts.Controls.Add(r2); opts.Controls.Add(tbRow); opts.Controls.Add(r1);

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(catWrap); right.Controls.Add(opts);

            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(top);

            int idx = start == null ? -1 : items.FindIndex(i => i.Key == start.Key);
            if (items.Count > 0) cbItem.SelectedIndex = Math.Max(0, idx);
        }

        Item CurItem { get { return cbItem.SelectedItem as Item; } }

        int Limit
        {
            get { int l; return data.Settings.Limits.TryGetValue("교과", out l) && l > 0 ? l : 500; }
        }

        Dictionary<string, int> Levels { get { return data.LevelsOf(CurItem.Subject); } }

        bool Confirm(string msg)
        {
            return MessageBox.Show(this, msg, "자동 배치", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        void LoadItem()
        {
            if (CurItem == null) return;
            loading = true;
            // 수준과 지금 글자수
            for (int r = 0; r < students.Count; r++) { PaintLevel(r); grid.Rows[r].Cells[3].Value = TextTools.Chars(data.Get(CurItem.Key, students[r].Id)); }
            // 예시문 범위
            AutoFillSetting set;
            data.AutoFills.TryGetValue(CurItem.Key, out set);
            var list = new List<CatEntry>();
            foreach (var b in Bank.For(CurItem, data).Where(x => !x.Mine))
            {
                string name = string.IsNullOrEmpty(b.Category) ? "기타" : b.Category;
                bool unit = Bank.IsUnit(b);
                var ce = list.FirstOrDefault(c => c.Name == name && c.Unit == unit);
                if (ce == null) { ce = new CatEntry { Name = name, Unit = unit }; list.Add(ce); }
                ce.Count++;
            }
            bool anyUnit = list.Any(c => c.Unit);
            bool useSaved = set != null && set.Cats != null && list.Any(c => set.Cats.Contains(Key(c)));
            cats.Items.Clear();
            foreach (var c in list)
                cats.Items.Add(c, useSaved ? set.Cats.Contains(Key(c)) : (!anyUnit || c.Unit));
            int limit = Limit;
            nuTarget.Maximum = Math.Max(50, limit);
            nuTarget.Value = Math.Max(nuTarget.Minimum, Math.Min(nuTarget.Maximum, set != null && set.Target > 0 ? set.Target : Math.Min(200, limit)));
            nuShare.Value = Math.Max(nuShare.Minimum, Math.Min(nuShare.Maximum, set != null && set.MaxShare > 0 ? set.MaxShare : 3));
            lbLimit.Text = "자 (이 항목 최대 " + limit + "자)";
            loading = false;
            UpdateCount();
        }

        static string Key(CatEntry c) { return (c.Unit ? "단원:" : "영역:") + c.Name; }

        void SaveSetting()
        {
            if (CurItem == null || cats.Items.Count == 0) return;
            var set = new AutoFillSetting
            {
                Cats = cats.CheckedItems.Cast<CatEntry>().Select(c => Key(c)).ToList(),
                Target = (int)nuTarget.Value, MaxShare = (int)nuShare.Value,
            };
            data.AutoFills[CurItem.Key] = set;
        }

        void CheckCats(Func<CatEntry, bool> f)
        {
            loading = true;
            for (int i = 0; i < cats.Items.Count; i++) cats.SetItemChecked(i, f((CatEntry)cats.Items[i]));
            loading = false;
            UpdatePool();
        }

        List<BankItem> Pool()
        {
            var keys = new HashSet<string>(cats.CheckedItems.Cast<CatEntry>().Select(c => Key(c)));
            return Bank.For(CurItem, data).Where(b => !b.Mine && b.S.Count >= 3 &&
                keys.Contains((Bank.IsUnit(b) ? "단원:" : "영역:") + (string.IsNullOrEmpty(b.Category) ? "기타" : b.Category))).ToList();
        }

        void UpdatePool()
        {
            if (CurItem == null) return;
            var pool = Pool();
            lbPool.Text = "고른 범위의 주제 " + pool.Count + "개 (주제마다 상·중·하 문장이 하나씩)";
            lbPool.ForeColor = Ui.Muted;
            if (cats.Items.Count == 0) { lbPool.Text = "이 과목·학년의 예시문이 아직 없습니다."; return; }
            var lv = Levels;
            var levels = students.Where(s => lv.ContainsKey(s.Id)).Select(s => lv[s.Id]).ToList();
            var shortLv = AutoFill.Short(pool, levels, (int)nuTarget.Value, (int)nuShare.Value);
            if (pool.Count > 0 && shortLv.Count > 0)
            {
                lbPool.Text += "\r\n※ '" + string.Join("', '", shortLv.Select(l => Bank.LevelNames[l])) + "' 수준 문장이 모자라 같은 문장이 " + nuShare.Value +
                    "명보다 많이 겹칠 수 있습니다. 범위를 넓히거나 글자수를 줄여 보세요.";
                lbPool.ForeColor = Ui.Caution;
            }
        }

        void PaintLevel(int r)
        {
            int lv;
            var cell = grid.Rows[r].Cells[2];
            if (Levels.TryGetValue(students[r].Id, out lv) && lv >= 0 && lv <= 2)
            { cell.Value = Bank.LevelNames[lv]; cell.Style.ForeColor = Ui.LevelColor(lv); }
            else cell.Value = "";
        }

        void SetLevel(int r, int lv)
        {
            if (lv < 0) Levels.Remove(students[r].Id); else Levels[students[r].Id] = lv;
            PaintLevel(r);
        }

        void Cycle(int r)
        {
            int lv;
            if (!Levels.TryGetValue(students[r].Id, out lv)) lv = -1;
            SetLevel(r, lv == -1 ? 0 : lv == 2 ? -1 : lv + 1);
            UpdateCount();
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
            var rows = grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Distinct().ToList();
            foreach (var r in rows) SetLevel(r, lv);
            if (rows.Count == 1 && rows[0] + 1 < grid.Rows.Count) grid.CurrentCell = grid.Rows[rows[0] + 1].Cells[2];
            UpdateCount();
        }

        void FillLevels(int lv, bool all)
        {
            for (int r = 0; r < students.Count; r++)
                if (all || !Levels.ContainsKey(students[r].Id)) SetLevel(r, lv);
            UpdateCount();
        }

        void UpdateCount()
        {
            if (CurItem == null) return;
            var lv = Levels;
            int[] n = new int[3];
            foreach (var s in students) { int v; if (lv.TryGetValue(s.Id, out v) && v >= 0 && v <= 2) n[v]++; }
            int none = students.Count - n[0] - n[1] - n[2];
            if (!loading) UpdatePool();
            lbCount.Text = CurItem.Subject + "  상 " + n[0] + " · 중 " + n[1] + " · 하 " + n[2] + (none > 0 ? " · 미입력 " + none : "") + "명";
        }

        /// 자체 시험 화면 캡처용: 지금 설정으로 배치만 계산 (자료는 바꾸지 않음)
        public AutoFill.Result PlanOnly(int seed)
        {
            var sids = students.Where(s => Levels.ContainsKey(s.Id)).Select(s => s.Id).ToList();
            var room = sids.ToDictionary(s => s, s => Limit);
            return AutoFill.Plan(sids, Levels, Pool(), (int)nuTarget.Value, room, (int)nuShare.Value, new Random(seed));
        }

        void Run()
        {
            if (CurItem == null) return;
            SaveSetting();
            var pool = Pool();
            if (pool.Count == 0) { MessageBox.Show(this, "예시문 범위를 하나 이상 고르세요.", "자동 배치"); return; }
            int mode = rbEmpty.Checked ? 0 : rbAppend.Checked ? 1 : 2;
            int limit = Limit, target = (int)nuTarget.Value;
            var sids = new List<string>();
            var room = new Dictionary<string, int>();
            int noLevel = 0, hasText = 0, full = 0;
            foreach (var s in students)
            {
                if (!Levels.ContainsKey(s.Id)) { noLevel++; continue; }
                string old = data.Get(CurItem.Key, s.Id);
                int oldLen = TextTools.Chars(old);
                if (mode == 0 && old.Trim().Length > 0) { hasText++; continue; }
                int r = mode == 1 && oldLen > 0 ? limit - oldLen - 1 : limit;
                if (r < 30) { full++; continue; }
                sids.Add(s.Id); room[s.Id] = r;
            }
            if (sids.Count == 0)
            {
                MessageBox.Show(this, "배치할 학생이 없습니다." +
                    (noLevel > 0 ? "\r\n수준을 넣지 않은 학생: " + noLevel + "명" : "") +
                    (hasText > 0 ? "\r\n이미 내용이 있는 학생: " + hasText + "명 (뒤에 붙이기나 새로 쓰기를 고르세요)" : "") +
                    (full > 0 ? "\r\n글자수가 꽉 찬 학생: " + full + "명" : ""), "자동 배치");
                return;
            }
            var rnd = new Random();
            var res = AutoFill.Plan(sids, Levels, pool, target, room, (int)nuShare.Value, rnd);
            while (true)
            {
                int answer = Preview(res, mode);
                if (answer == 1) { res = AutoFill.Plan(sids, Levels, pool, target, room, (int)nuShare.Value, rnd); continue; }
                if (answer == 0) return;
                break;
            }
            if (mode == 2) { try { Storage.Save(data); Storage.Backup("before_autofill"); } catch { } }
            int made = 0, over = 0;
            foreach (var kv in res.Texts)
            {
                if (kv.Value.Length == 0) continue;
                string text = mode == 1 ? TextTools.Append(data.Get(CurItem.Key, kv.Key), kv.Value) : kv.Value;
                data.Set(CurItem.Key, kv.Key, text);
                if (TextTools.Chars(text) > limit) over++;
                made++;
            }
            try { Storage.Save(data); } catch { }
            LoadItem();
            MessageBox.Show(this, made + "명 자동 배치 완료." +
                (noLevel > 0 ? "\r\n수준을 넣지 않아 건너뜀: " + noLevel + "명" : "") +
                (hasText > 0 ? "\r\n이미 내용이 있어 건너뜀: " + hasText + "명" : "") +
                (full > 0 ? "\r\n글자수가 꽉 차서 건너뜀: " + full + "명" : "") +
                (over > 0 ? "\r\n글자수 초과: " + over + "명" : "") +
                "\r\n\r\n메인 화면에서 학생별로 읽어 보고, 그 학생만의 모습을 한두 문장 더해 주세요.", "자동 배치");
        }

        /// 미리보기: 2 적용, 1 다시 섞기, 0 취소
        int Preview(AutoFill.Result res, int mode)
        {
            using (var f = PreviewForm(res, mode))
            {
                f.ShowDialog(this);
                return f.Tag is int ? (int)f.Tag : 0;
            }
        }

        public Form PreviewForm(AutoFill.Result res, int mode)
        {
            var f = new Form();
            {
                Ui.Form(f, "자동 배치 미리보기 — " + CurItem.Label, 1000, 640);
                var g = new DataGridView
                {
                    Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                    RowHeadersVisible = false, BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None,
                    AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                };
                g.DefaultCellStyle.Font = Ui.F(10f);
                g.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
                g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 246, 204);
                g.DefaultCellStyle.SelectionForeColor = Ui.Ink;
                g.Columns.Add("no", "번호"); g.Columns.Add("name", "이름"); g.Columns.Add("lv", "수준"); g.Columns.Add("len", "글자수"); g.Columns.Add("text", mode == 1 ? "새로 붙일 문장" : "문장");
                g.Columns[0].Width = Ui.S(50); g.Columns[1].Width = Ui.S(80); g.Columns[2].Width = Ui.S(50); g.Columns[3].Width = Ui.S(64);
                g.Columns[4].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                int total = 0, cnt = 0;
                foreach (var s in students)
                {
                    string t;
                    if (!res.Texts.TryGetValue(s.Id, out t)) continue;
                    int lv = Levels[s.Id];
                    int i = g.Rows.Add(s.No, s.Name, Bank.LevelNames[lv], TextTools.Chars(t), t);
                    g.Rows[i].Cells[2].Style.ForeColor = Ui.LevelColor(lv);
                    total += TextTools.Chars(t); cnt++;
                }
                string info = cnt + "명 · 평균 " + (cnt > 0 ? total / cnt : 0) + "자 · 한 문장을 함께 쓴 학생 최대 " + res.MaxUse + "명";
                if (res.Relaxed > 0) info += "\r\n고른 범위의 문장이 모자라 같은 문장을 " + nuShare.Value + "명보다 많이 쓴 경우가 " + res.Relaxed + "번 있습니다. 범위를 넓히면 줄어듭니다.";
                var lb = Ui.Lbl(info, 9.5f, false, res.Relaxed > 0 ? Ui.Caution : Ui.Ink);
                lb.Dock = DockStyle.Top; lb.Padding = new Padding(Ui.S(8), Ui.S(4), 0, Ui.S(4));
                var ok = Ui.Btn("이대로 적용", (s, e) => { f.Tag = 2; f.Close(); }, true);
                var again = Ui.Btn("다시 섞기", (s, e) => { f.Tag = 1; f.Close(); });
                var cancel = Ui.Btn("취소", (s, e) => { f.Tag = 0; f.Close(); });
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(Ui.S(6)) };
                bar.Controls.Add(ok); bar.Controls.Add(again); bar.Controls.Add(cancel);
                var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8), 0, Ui.S(8), 0) };
                wrap.Controls.Add(g);
                f.Controls.Add(wrap); f.Controls.Add(lb); f.Controls.Add(bar);
                f.CancelButton = cancel;
                return f;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SaveSetting();
            if (!NoSave) try { Storage.Save(data); } catch { }
            base.OnFormClosing(e);
        }
    }
}
