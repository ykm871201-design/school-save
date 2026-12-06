// 나이스로 옮기기 화면: 자동(첫 칸 클릭 후 전체) + 한 명씩(단축키)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Saenggibu
{
    public class NeisForm : Form
    {
        readonly AppData data;
        readonly Action save;
        readonly List<Item> items;
        ComboBox cbItem, cbSpeed, cbMove, cbHotkey;
        TextBox tbMoveCustom;
        NumericUpDown nFrom, nTo;
        CheckBox chkClear, chkSkip, chkJoin, chkHotMove;
        DataGridView grid;
        Label lbStatus;
        Button btnAuto, btnTest, btnHot, btnStop;

        Native.MouseWatcher watcher;
        CancellationTokenSource cts;
        bool armed, running, hotOn;
        int armCount;          // 시험용: 앞의 몇 명만
        int hotIndex;
        List<Student> targets = new List<Student>();
        public bool AllowOwnTarget;   // 자체 시험용

        const int HOT_NEXT = 0x5301, HOT_BACK = 0x5302;

        static readonly int[] SpeedMs = { 200, 400, 700, 1100 };
        static readonly string[] SpeedNames = { "빠름 (0.2초)", "보통 (0.4초)", "느림 (0.7초)", "아주 느림 (1.1초)" };
        static readonly string[] MoveSpecs = { "{TAB}", "{TAB 2}", "{ENTER}", "{DOWN}", "" };
        static readonly string[] MoveNames = { "Tab 한 번", "Tab 두 번", "Enter", "아래 화살표(↓)", "직접 입력" };

        public NeisForm(AppData data, string currentKey, Action save)
        {
            this.data = data; this.save = save;
            items = Items.Build(data);
            Ui.Form(this, "나이스로 옮기기", 900, 640);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(Ui.S(760), Ui.S(520));
            KeyPreview = true;
            Build();
            var cur = items.FindIndex(i => i.Key == currentKey);
            cbItem.SelectedIndex = cur >= 0 ? cur : 0;
            LoadSettings();
            RefreshGrid();
            SetStatus("준비됨. 아래 순서대로 하세요.", Ui.Muted);
        }

        void Build()
        {
            // 설명
            var help = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = Ui.S(118), Padding = new Padding(Ui.S(12), Ui.S(8), Ui.S(12), Ui.S(4)),
                BackColor = Ui.AccentSoft, ForeColor = Ui.Dark, Font = Ui.F(9.5f),
                Text =
                "【자동】 ① 나이스에서 해당 메뉴(교과학습발달상황 / 창의적 체험활동 / 행동특성 및 종합의견)를 열고 학생 목록이 보이게 합니다.\r\n" +
                "            ② 아래에서 [자동 옮기기 시작]을 누른 뒤, 나이스의 첫 학생 입력칸을 클릭하면 나머지는 자동으로 들어갑니다.\r\n" +
                "            ③ 중간에 멈추려면 Esc 키나 마우스 오른쪽 단추. 끝나면 나이스에서 꼭 [저장]을 누르세요.\r\n" +
                "【한 명씩】 [단축키 켜기] 후, 나이스 입력칸에 커서를 두고 단축키를 누를 때마다 다음 학생 문장이 들어갑니다. (Shift+단축키: 한 명 뒤로)\r\n" +
                "※ 처음에는 [2명만 시험]으로 칸 이동이 맞는지 확인하세요. 칸이 어긋나면 '다음 칸 이동'을 바꿔 보세요."
            };

            cbItem = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(260) };
            foreach (var it in items) cbItem.Items.Add(it);
            cbItem.SelectedIndexChanged += (s, e) => { hotIndex = 0; RefreshGrid(); };

            nFrom = new NumericUpDown { Minimum = 0, Maximum = 99, Width = Ui.S(56) };
            nTo = new NumericUpDown { Minimum = 0, Maximum = 99, Width = Ui.S(56) };
            var nos = data.Students.Select(x => x.No).DefaultIfEmpty(1).ToList();
            nFrom.Value = Math.Max(0, Math.Min(99, nos.Min())); nTo.Value = Math.Max(0, Math.Min(99, nos.Max()));
            nFrom.ValueChanged += (s, e) => { hotIndex = 0; RefreshGrid(); };
            nTo.ValueChanged += (s, e) => { hotIndex = 0; RefreshGrid(); };

            cbSpeed = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(150) };
            cbSpeed.Items.AddRange(SpeedNames);
            cbMove = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(150) };
            cbMove.Items.AddRange(MoveNames);
            tbMoveCustom = new TextBox { Width = Ui.S(120), Text = "{TAB}" };
            cbMove.SelectedIndexChanged += (s, e) => { tbMoveCustom.Visible = cbMove.SelectedIndex == MoveSpecs.Length - 1; };

            chkClear = new CheckBox { Text = "기존 내용 지우고 넣기", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(8), 0) };
            chkSkip = new CheckBox { Text = "빈 학생은 건너뛰기(칸만 이동)", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(8), 0) };
            chkJoin = new CheckBox { Text = "줄바꿈을 띄어쓰기로", AutoSize = true, Checked = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(8), 0) };
            chkJoin.CheckedChanged += (s, e) => RefreshGrid();

            cbHotkey = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(70) };
            cbHotkey.Items.AddRange(new object[] { "F6", "F7", "F8", "F9", "F10", "F11", "F12" });
            chkHotMove = new CheckBox { Text = "넣은 뒤 다음 칸으로 이동", AutoSize = true, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(8), 0) };

            btnAuto = Ui.Btn("자동 옮기기 시작", (s, e) => Arm(0), true);
            btnTest = Ui.Btn("2명만 시험", (s, e) => Arm(2));
            btnStop = Ui.Btn("멈춤", (s, e) => StopAll("멈췄습니다."));
            btnHot = Ui.Btn("단축키 켜기", (s, e) => ToggleHotkey());
            var btnCopy = Ui.Btn("전체 복사(엑셀용)", (s, e) => CopyAll());
            var btnClose = Ui.Btn("닫기", (s, e) => Close());

            var r1 = Ui.Row(Ui.Lbl("항목"), cbItem, Ui.Lbl("  번호"), nFrom, Ui.Lbl("~"), nTo, Ui.Lbl("번"));
            var r2 = Ui.Row(Ui.Lbl("속도"), cbSpeed, Ui.Lbl("  다음 칸 이동"), cbMove, tbMoveCustom);
            var r3 = Ui.Row(chkClear, chkSkip, chkJoin);
            var r4 = Ui.Row(btnAuto, btnTest, btnStop, Ui.Lbl("   한 명씩:"), cbHotkey, chkHotMove, btnHot);

            lbStatus = new Label
            {
                Dock = DockStyle.Top, AutoSize = false, Height = Ui.S(40), Font = Ui.FB(12f),
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Ui.S(12), 0, 0, 0), BackColor = Ui.Surface,
            };

            grid = new DataGridView
            {
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None, MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            };
            grid.Columns.Add("no", "번호"); grid.Columns.Add("name", "이름"); grid.Columns.Add("len", "글자수");
            grid.Columns.Add("bytes", "바이트"); grid.Columns.Add("text", "내용");
            grid.Columns[0].Width = Ui.S(58); grid.Columns[1].Width = Ui.S(84); grid.Columns[2].Width = Ui.S(70); grid.Columns[3].Width = Ui.S(74);
            grid.Columns[4].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.DefaultCellStyle.Font = Ui.F(9.5f);
            grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && !hotOn) CopyOne(e.RowIndex); };

            var bottom = Ui.Row(btnCopy, Ui.Lbl("  (행을 두 번 클릭하면 그 학생 문장만 복사)", 9f, false, Ui.Muted), btnClose);
            bottom.Dock = DockStyle.Bottom;

            Controls.Add(grid);
            Controls.Add(lbStatus);
            Controls.Add(r4); Controls.Add(r3); Controls.Add(r2); Controls.Add(r1);
            Controls.Add(help);
            Controls.Add(bottom);
        }

        void LoadSettings()
        {
            var st = data.Settings;
            int si = Array.IndexOf(SpeedMs, st.NeisDelayMs);
            if (si < 0) si = st.NeisDelayMs <= 250 ? 0 : st.NeisDelayMs <= 500 ? 1 : st.NeisDelayMs <= 850 ? 2 : 3;
            cbSpeed.SelectedIndex = si;
            int mi = Array.IndexOf(MoveSpecs, st.NeisMoveKeys);
            if (mi < 0) { mi = MoveSpecs.Length - 1; tbMoveCustom.Text = st.NeisMoveKeys; }
            cbMove.SelectedIndex = mi;
            tbMoveCustom.Visible = mi == MoveSpecs.Length - 1;
            chkClear.Checked = st.NeisClearFirst;
            chkSkip.Checked = st.NeisSkipEmpty;
            int hi = cbHotkey.Items.IndexOf(st.NeisHotkey);
            cbHotkey.SelectedIndex = hi >= 0 ? hi : 3;
            chkHotMove.Checked = st.NeisHotkeyMove;
        }

        void SaveSettings()
        {
            var st = data.Settings;
            st.NeisDelayMs = SpeedMs[Math.Max(0, cbSpeed.SelectedIndex)];
            st.NeisMoveKeys = MoveSpec();
            st.NeisClearFirst = chkClear.Checked;
            st.NeisSkipEmpty = chkSkip.Checked;
            st.NeisHotkey = (string)cbHotkey.SelectedItem ?? "F9";
            st.NeisHotkeyMove = chkHotMove.Checked;
            if (save != null) save();
        }

        string MoveSpec()
        {
            int mi = cbMove.SelectedIndex;
            if (mi < 0) return "{TAB}";
            return mi == MoveSpecs.Length - 1 ? tbMoveCustom.Text.Trim() : MoveSpecs[mi];
        }

        Item CurItem { get { return (Item)cbItem.SelectedItem; } }

        string TextFor(Student s)
        {
            var t = data.Get(CurItem.Key, s.Id);
            return TextTools.Clean(t, data.Settings.Replacements, chkJoin.Checked);
        }

        void RefreshGrid()
        {
            if (cbItem.SelectedItem == null) return;
            int a = (int)nFrom.Value, b = (int)nTo.Value;
            targets = data.SortedStudents().Where(s => s.No >= Math.Min(a, b) && s.No <= Math.Max(a, b)).ToList();
            int limit;
            if (!data.Settings.Limits.TryGetValue(CurItem.Area, out limit)) limit = 500;
            grid.Rows.Clear();
            foreach (var s in targets)
            {
                var t = TextFor(s);
                int n = TextTools.Chars(t);
                int i = grid.Rows.Add(s.No, s.Name, n, TextTools.NeisBytes(t), t.Length == 0 ? "(비어 있음)" : TextTools.Ellipsis(t, 120));
                var row = grid.Rows[i];
                if (t.Length == 0) row.DefaultCellStyle.ForeColor = Ui.Muted;
                else if (n > limit) row.Cells[2].Style.ForeColor = Ui.Warn;
            }
            MarkRow(hotOn ? hotIndex : -1);
        }

        void MarkRow(int idx)
        {
            for (int i = 0; i < grid.Rows.Count; i++)
                grid.Rows[i].DefaultCellStyle.BackColor = i == idx ? Color.FromArgb(255, 243, 191) : Ui.Surface;
            if (idx >= 0 && idx < grid.Rows.Count)
            {
                grid.ClearSelection();
                try { grid.FirstDisplayedScrollingRowIndex = Math.Max(0, idx - 3); } catch { }
            }
        }

        void SetStatus(string text, Color color)
        {
            lbStatus.Text = text;
            lbStatus.ForeColor = color;
        }

        void SetBusy(bool busy)
        {
            btnAuto.Enabled = !busy; btnTest.Enabled = !busy; btnHot.Enabled = !busy || hotOn;
            cbItem.Enabled = !busy; nFrom.Enabled = !busy; nTo.Enabled = !busy;
        }

        /* ---------------- 자동 ---------------- */

        public void Arm(int count)
        {
            if (running) return;
            if (hotOn) ToggleHotkey();
            if (targets.Count == 0) { SetStatus("옮길 학생이 없습니다. 번호 범위를 확인하세요.", Ui.Warn); return; }
            if (Native.ParseKeys(MoveSpec()).Count == 0)
            { SetStatus("'다음 칸 이동' 키가 올바르지 않습니다. 예: {TAB}, {TAB 2}, {ENTER}, {DOWN}", Ui.Warn); return; }
            SaveSettings();
            armCount = count;
            armed = true;
            DisposeWatcher();
            watcher = new Native.MouseWatcher();
            watcher.LeftUp += () => BeginInvoke(new Action(OnLeftUp));
            watcher.RightUp += () => BeginInvoke(new Action(() => StopAll("취소했습니다.")));
            TopMost = true;
            SetBusy(true);
            int n = count > 0 ? Math.Min(count, targets.Count) : targets.Count;
            SetStatus("▶ 이제 나이스에서 " + targets[0].No + "번 " + targets[0].Name + " 학생의 입력칸을 클릭하세요. (" + n + "명, 취소: 오른쪽 클릭/Esc)", Ui.Accent);
        }

        void OnLeftUp()
        {
            if (!armed || running) return;
            // 클릭이 처리되어 포커스가 옮겨질 시간을 잠깐 줌
            var t = new System.Windows.Forms.Timer { Interval = 180 };
            t.Tick += (s, e) =>
            {
                t.Stop(); t.Dispose();
                if (!armed || running) return;
                if (!AllowOwnTarget && Native.IsOwnWindow(Native.GetForegroundWindow())) return; // 이 창을 누른 것은 무시
                StartRun();
            };
            t.Start();
        }

        async void StartRun()
        {
            armed = false;
            running = true;
            var list = armCount > 0 ? targets.Take(armCount).ToList() : targets.ToList();
            var job = new NeisJob
            {
                Texts = list.Select(TextFor).ToList(),
                DelayMs = SpeedMs[Math.Max(0, cbSpeed.SelectedIndex)],
                Move = Native.ParseKeys(MoveSpec()),
                ClearFirst = chkClear.Checked,
                SkipEmpty = chkSkip.Checked,
                AllowOwnWindow = AllowOwnTarget,
            };
            cts = new CancellationTokenSource();
            int done = 0;
            try
            {
                done = await NeisSender.Run(job, cts.Token, i =>
                {
                    MarkRow(i);
                    SetStatus("옮기는 중… " + (i + 1) + " / " + list.Count + "  (" + list[i].No + "번 " + list[i].Name + ")   멈춤: Esc 또는 오른쪽 클릭", Ui.Caution);
                });
            }
            catch (Exception ex) { SetStatus("오류: " + ex.Message, Ui.Warn); }
            bool all = done == list.Count;
            running = false;
            DisposeWatcher();
            TopMost = false;
            SetBusy(false);
            MarkRow(-1);
            if (all)
                SetStatus("✔ " + done + "명을 옮겼습니다. 나이스 화면에서 내용을 확인하고 [저장]을 누르세요.", Ui.Good);
            else
                SetStatus("■ " + done + "명까지 옮기고 멈췄습니다." + (done < list.Count ? " 다음은 " + list[done].No + "번 " + list[done].Name + "입니다. 번호 범위를 바꿔 이어서 할 수 있습니다." : ""), Ui.Caution);
            if (!all && done < list.Count) { nFrom.Value = Math.Max(nFrom.Minimum, Math.Min(nFrom.Maximum, list[done].No)); }
            lastResult = done;
            if (RunFinished != null) RunFinished(done);
        }

        int lastResult = -1;
        public int LastResult { get { return lastResult; } }
        public event Action<int> RunFinished;

        void StopAll(string msg)
        {
            if (cts != null) cts.Cancel();
            if (armed)
            {
                armed = false;
                DisposeWatcher();
                TopMost = false;
                SetBusy(false);
                SetStatus(msg, Ui.Muted);
            }
        }

        void DisposeWatcher()
        {
            if (watcher != null) { watcher.Dispose(); watcher = null; }
        }

        /* ---------------- 한 명씩(단축키) ---------------- */

        public void ToggleHotkey()
        {
            if (hotOn)
            {
                Native.UnregisterHotKey(Handle, HOT_NEXT);
                Native.UnregisterHotKey(Handle, HOT_BACK);
                hotOn = false;
                btnHot.Text = "단축키 켜기";
                cbHotkey.Enabled = true;
                SetBusy(false);
                MarkRow(-1);
                SetStatus("단축키를 껐습니다.", Ui.Muted);
                return;
            }
            if (targets.Count == 0) { SetStatus("옮길 학생이 없습니다.", Ui.Warn); return; }
            SaveSettings();
            string key = (string)cbHotkey.SelectedItem ?? "F9";
            uint vk = Native.VkFromName(key);
            bool ok1 = Native.RegisterHotKey(Handle, HOT_NEXT, 0, vk);
            bool ok2 = Native.RegisterHotKey(Handle, HOT_BACK, 0x4 /*MOD_SHIFT*/, vk);
            if (!ok1)
            {
                if (ok2) Native.UnregisterHotKey(Handle, HOT_BACK);
                SetStatus(key + " 키를 다른 프로그램이 쓰고 있습니다. 다른 단축키를 고르세요.", Ui.Warn);
                return;
            }
            hotOn = true;
            if (hotIndex >= targets.Count) hotIndex = 0;
            btnHot.Text = "단축키 끄기";
            cbHotkey.Enabled = false;
            SetBusy(true);
            ShowHotNext();
        }

        void ShowHotNext()
        {
            MarkRow(hotIndex);
            string key = (string)cbHotkey.SelectedItem;
            if (hotIndex >= targets.Count) { SetStatus("✔ 마지막 학생까지 넣었습니다. 나이스에서 [저장]을 누르세요.", Ui.Good); return; }
            var s = targets[hotIndex];
            SetStatus("⌨ 나이스 입력칸에서 " + key + " → " + s.No + "번 " + s.Name + " 문장이 들어갑니다. (" + (hotIndex + 1) + "/" + targets.Count + ")", Ui.Accent);
        }

        void OnHotkey(int id)
        {
            if (!hotOn) return;
            if (id == HOT_BACK)
            {
                hotIndex = Math.Max(0, hotIndex - 1);
                ShowHotNext();
                return;
            }
            if (hotIndex >= targets.Count) { System.Media.SystemSounds.Beep.Play(); return; }
            if (Native.IsOwnWindow(Native.GetForegroundWindow()) && !AllowOwnTarget)
            {
                SetStatus("나이스 입력칸을 먼저 클릭한 뒤 단축키를 누르세요.", Ui.Warn);
                return;
            }
            string saved = NeisSender.GetClipboardText();
            var t = TextFor(targets[hotIndex]);
            if (t.Length > 0 || !chkSkip.Checked)
            {
                NeisSender.PasteOne(t, chkClear.Checked);
                Thread.Sleep(Math.Max(120, SpeedMs[Math.Max(0, cbSpeed.SelectedIndex)] / 2));
            }
            if (chkHotMove.Checked) Native.PressAll(Native.ParseKeys(MoveSpec()), 40);
            hotIndex++;
            ShowHotNext();
            var restore = new System.Windows.Forms.Timer { Interval = 400 };
            restore.Tick += (s, e) => { restore.Stop(); restore.Dispose(); if (saved != null) NeisSender.SetClipboard(saved); };
            restore.Start();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) OnHotkey(m.WParam.ToInt32());
            base.WndProc(ref m);
        }

        /* ---------------- 복사 ---------------- */

        void CopyAll()
        {
            var sb = new StringBuilder();
            sb.Append("번호\t이름\t내용\r\n");
            foreach (var s in targets) sb.Append(s.No).Append('\t').Append(s.Name).Append('\t').Append(TextFor(s).Replace("\t", " ")).Append("\r\n");
            NeisSender.SetClipboard(sb.ToString());
            SetStatus(targets.Count + "명 분량을 복사했습니다. 엑셀에 붙여 넣을 수 있습니다.", Ui.Good);
        }

        void CopyOne(int row)
        {
            if (row < 0 || row >= targets.Count) return;
            var t = TextFor(targets[row]);
            NeisSender.SetClipboard(t);
            SetStatus(targets[row].No + "번 " + targets[row].Name + " 문장을 복사했습니다. (Ctrl+V로 붙여넣기)", Ui.Good);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && (armed || running)) { StopAll("취소했습니다."); e.Handled = true; }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (running) { if (cts != null) cts.Cancel(); }
            if (hotOn) ToggleHotkey();
            DisposeWatcher();
            try { SaveSettings(); } catch { }
            base.OnFormClosing(e);
        }
    }
}
