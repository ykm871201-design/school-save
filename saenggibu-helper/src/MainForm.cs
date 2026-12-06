// 메인 화면: 학생 목록 | 문장 편집 | 예시문
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Saenggibu
{
    public class MainForm : Form
    {
        public AppData Data;
        List<Item> items = new List<Item>();
        List<Student> students = new List<Student>();
        int cur = -1;                 // 현재 학생 인덱스
        bool loading;

        ComboBox cbItem;
        Label lbClass, lbStudent, lbCount, lbWarn, lbSave;
        ListView lvStudents;
        TextBox editor;
        // 예시문
        ComboBox cbCat;
        TextBox tbSearch;
        RadioButton rbAll, rbL0, rbL1, rbL2;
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

        void BuildUi()
        {
            // 위쪽 도구줄
            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
                BackColor = Ui.Dark, Padding = new Padding(Ui.S(8), Ui.S(6), Ui.S(8), Ui.S(6)),
            };
            var title = Ui.Lbl("우리반 생기부 도우미", 12f, true, Color.White);
            title.Margin = new Padding(Ui.S(2), Ui.S(7), Ui.S(14), 0);
            lbClass = Ui.Lbl("", 9.5f, false, Color.FromArgb(190, 214, 204));
            lbClass.Margin = new Padding(0, Ui.S(10), Ui.S(14), 0);
            var lbItem = Ui.Lbl("항목", 10f, true, Color.White);
            lbItem.Margin = new Padding(Ui.S(4), Ui.S(9), Ui.S(4), 0);
            cbItem = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(270), Font = Ui.F(11f), Margin = new Padding(Ui.S(2), Ui.S(5), Ui.S(10), Ui.S(3)), MaxDropDownItems = 30 };
            cbItem.SelectedIndexChanged += (s, e) => { if (!loading) { Commit(); OnItemChanged(); } };

            top.Controls.Add(title);
            top.Controls.Add(lbClass);
            top.Controls.Add(lbItem);
            top.Controls.Add(cbItem);
            top.Controls.Add(Ui.Btn("학생 명부", (s, e) => OpenStudents()));
            top.Controls.Add(Ui.Btn("교과 자동 배치", (s, e) => OpenAutoFill()));
            top.Controls.Add(Ui.Btn("수행평가로 작성", (s, e) => OpenAssess()));
            top.Controls.Add(Ui.Btn("나이스로 옮기기", (s, e) => OpenNeis(), true));
            top.Controls.Add(Ui.Btn("점검", (s, e) => OpenCheck()));
            top.Controls.Add(Ui.Btn("설정", (s, e) => OpenSettings()));
            var bBackup = Ui.Btn("백업·불러오기 ▾", null);
            bBackup.Click += (s, e) => BackupMenu().Show(bBackup, new Point(0, bBackup.Height));
            top.Controls.Add(bBackup);
            top.Controls.Add(Ui.Btn("업데이트 확인", (s, e) => OpenUpdate()));

            // 왼쪽: 학생 목록
            lvStudents = new ListView
            {
                Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
                Font = Ui.F(10.5f), BorderStyle = BorderStyle.None,
            };
            lvStudents.Columns.Add("번호", Ui.S(46), HorizontalAlignment.Right);
            lvStudents.Columns.Add("이름", Ui.S(84));
            lvStudents.Columns.Add("글자", Ui.S(66), HorizontalAlignment.Right);
            lvStudents.SelectedIndexChanged += (s, e) =>
            {
                if (loading || lvStudents.SelectedIndices.Count == 0) return;
                int i = lvStudents.SelectedIndices[0];
                if (i != cur) { Commit(); ShowStudent(i); }
            };
            var leftPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(6)) };
            var leftHead = Ui.Lbl("학생 (빈칸 회색 · 초과 빨강)", 9f, false, Ui.Muted); leftHead.Dock = DockStyle.Top;
            leftPanel.Controls.Add(lvStudents);
            leftPanel.Controls.Add(leftHead);

            // 가운데: 편집
            lbStudent = Ui.Lbl("", 15f, true, Ui.Ink); lbStudent.Dock = DockStyle.Top; lbStudent.Padding = new Padding(0, 0, 0, Ui.S(4));
            editor = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, AcceptsTab = false,
                Font = Ui.F(Data.Settings.FontSize), BorderStyle = BorderStyle.FixedSingle, HideSelection = false,
            };
            editor.TextChanged += (s, e) => { if (loading) return; dirty = true; UpdateCount(); saveTimer.Stop(); saveTimer.Start(); lbSave.Text = "입력 중…"; };

            lbCount = Ui.Lbl("", 11f, true); lbCount.Margin = new Padding(Ui.S(3), Ui.S(8), Ui.S(10), 0);
            lbSave = Ui.Lbl("", 9f, false, Ui.Muted); lbSave.Margin = new Padding(Ui.S(3), Ui.S(10), Ui.S(3), 0);
            var countRow = Ui.Row(lbCount, lbSave);
            countRow.Dock = DockStyle.Bottom;
            lbWarn = new Label { Dock = DockStyle.Bottom, AutoSize = false, Height = Ui.S(42), ForeColor = Ui.Warn, Font = Ui.F(9.5f) };
            var navRow = Ui.Row(
                Ui.Btn("◀ 이전 (F2)", (s, e) => Go(-1)),
                Ui.Btn("다음 (F3) ▶", (s, e) => Go(1)),
                Ui.Btn("특수문자·띄어쓰기 정리", (s, e) => CleanCurrent()),
                Ui.Btn("복사", (s, e) => { Commit(); NeisSender.SetClipboard(editor.Text); lbSave.Text = "복사했습니다."; }),
                Ui.Btn("모두 지우기", (s, e) => { if (editor.TextLength > 0 && Confirm("이 학생의 내용을 모두 지울까요?")) { editor.SelectAll(); editor.Paste(""); } }),
                Ui.Btn("내 문장으로 저장", (s, e) => SaveMine()));
            navRow.Dock = DockStyle.Bottom;

            var mid = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(10), Ui.S(8), Ui.S(10), Ui.S(6)), BackColor = Ui.Surface };
            mid.Controls.Add(editor);
            mid.Controls.Add(lbStudent);
            mid.Controls.Add(lbWarn);
            mid.Controls.Add(countRow);
            mid.Controls.Add(navRow);

            // 오른쪽: 예시문
            cbCat = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(170), MaxDropDownItems = 30 };
            cbCat.SelectedIndexChanged += (s, e) => { if (!loading) FillBank(); };
            tbSearch = new TextBox { Width = Ui.S(150) };
            tbSearch.TextChanged += (s, e) => FillBank();
            rbAll = Rb("전체", true); rbL0 = Rb("상", false); rbL1 = Rb("중", false); rbL2 = Rb("하", false);
            var r1 = Ui.Row(Ui.Lbl("분류"), cbCat, Ui.Lbl("찾기"), tbSearch);
            var r2 = Ui.Row(Ui.Lbl("수준"), rbAll, rbL0, rbL1, rbL2);
            lbBankInfo = Ui.Lbl("두 번 클릭(또는 Enter)하면 문장 끝에 붙습니다.", 9f, false, Ui.Muted);
            lbBankInfo.Dock = DockStyle.Bottom;

            bank = new DataGridView
            {
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
                RowHeadersVisible = false, ColumnHeadersVisible = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false,
                BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, GridColor = Ui.Line,
            };
            bank.Columns.Add("topic", "주제");
            bank.Columns.Add("lv", "수준");
            bank.Columns.Add("text", "문장");
            bank.Columns[0].Width = Ui.S(92);
            bank.Columns[1].Width = Ui.S(42);
            bank.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            bank.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            bank.DefaultCellStyle.Font = Ui.F(9.5f);
            bank.DefaultCellStyle.SelectionBackColor = Ui.AccentSoft;
            bank.DefaultCellStyle.SelectionForeColor = Ui.Ink;
            bank.Columns[0].DefaultCellStyle.ForeColor = Ui.Muted;
            bank.Columns[1].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            bank.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) InsertBank(e.RowIndex); };
            bank.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && bank.CurrentRow != null) { InsertBank(bank.CurrentRow.Index); e.Handled = true; }
            };
            var cm = new ContextMenuStrip();
            cm.Items.Add("문장 끝에 넣기", null, (s, e) => { if (bank.CurrentRow != null) InsertBank(bank.CurrentRow.Index); });
            cm.Items.Add("복사", null, (s, e) => { if (bank.CurrentRow != null) NeisSender.SetClipboard(bankRows[bank.CurrentRow.Index].Text); });
            cm.Items.Add("내 문장 삭제", null, (s, e) => DeleteMine());
            bank.ContextMenuStrip = cm;
            bank.CellMouseDown += (s, e) => { if (e.Button == MouseButtons.Right && e.RowIndex >= 0) bank.CurrentCell = bank.Rows[e.RowIndex].Cells[2]; };

            var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(6)) };
            var bankTitle = Ui.Lbl("예시문", 11f, true); bankTitle.Dock = DockStyle.Top;
            right.Controls.Add(bank);
            right.Controls.Add(r2);
            right.Controls.Add(r1);
            right.Controls.Add(bankTitle);
            right.Controls.Add(lbBankInfo);

            var split2 = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2, BackColor = Ui.Line, SplitterWidth = Ui.S(5) };
            split2.Panel1.Controls.Add(mid);
            split2.Panel2.Controls.Add(right);
            split2.Panel2.BackColor = Ui.Bg;
            var split1 = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, BackColor = Ui.Line, SplitterWidth = Ui.S(5) };
            split1.Panel1.Controls.Add(leftPanel);
            split1.Panel1.BackColor = Ui.Bg;
            split1.Panel2.Controls.Add(split2);

            Controls.Add(split1);
            Controls.Add(top);

            Shown += (s, e) =>
            {
                try
                {
                    split1.SplitterDistance = Ui.S(228);
                    split2.SplitterDistance = Math.Max(Ui.S(300), split2.Width - Ui.S(470));
                }
                catch { }
                editor.Focus();
            };
        }

        RadioButton Rb(string text, bool on)
        {
            var r = new RadioButton { Text = text, AutoSize = true, Checked = on, Margin = new Padding(Ui.S(3), Ui.S(6), Ui.S(3), 0) };
            r.CheckedChanged += (s, e) => { if (r.Checked) FillBank(); };
            return r;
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
            foreach (var s in students)
            {
                var lv = new ListViewItem(new[] { s.No.ToString(), s.Name, "" });
                lv.UseItemStyleForSubItems = false;
                lvStudents.Items.Add(lv);
                PaintStudent(lvStudents.Items.Count - 1);
            }
            lvStudents.EndUpdate();
            loading = false;
        }

        void PaintStudent(int i)
        {
            if (i < 0 || i >= students.Count || CurItem == null) return;
            var lv = lvStudents.Items[i];
            var text = Data.Get(CurItem.Key, students[i].Id);
            int n = TextTools.Chars(text);
            lv.SubItems[2].Text = n == 0 ? "—" : n.ToString();
            var c = n == 0 ? Ui.Muted : n > Limit(CurItem) ? Ui.Warn : Ui.Ink;
            lv.SubItems[0].ForeColor = c; lv.SubItems[1].ForeColor = c; lv.SubItems[2].ForeColor = c;
        }

        void ShowStudent(int i)
        {
            loading = true;
            cur = i;
            var s = CurStudent;
            if (s == null)
            {
                lbStudent.Text = Data.Students.Count == 0 ? "먼저 [학생 명부]에서 학생을 입력하세요." : "";
                editor.Text = ""; editor.Enabled = false;
            }
            else
            {
                lbStudent.Text = s.No + "번  " + s.Name + "   ·  " + CurItem.Label;
                editor.Enabled = true;
                editor.Text = Data.Get(CurItem.Key, s.Id);
                editor.SelectionStart = editor.TextLength;
                editor.ClearUndo();
                if (lvStudents.SelectedIndices.Count == 0 || lvStudents.SelectedIndices[0] != i)
                {
                    lvStudents.SelectedIndices.Clear();
                    lvStudents.Items[i].Selected = true;
                }
                lvStudents.Items[i].EnsureVisible();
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
            lbCount.Text = n + " / " + lim + "자   ·   " + b + " / " + (lim * 3) + " 바이트";
            lbCount.ForeColor = n > lim || b > lim * 3 ? Ui.Warn : n > lim * 0.9 ? Ui.Caution : Ui.Ink;
            var warns = new List<string>();
            if (n > lim) warns.Add("글자수 " + (n - lim) + "자 초과");
            var odd = TextTools.OddChars(t);
            if (odd.Count > 0) warns.Add("나이스에서 문제 될 수 있는 문자: " + string.Join(" ", odd.Take(10)) + "  → [특수문자·띄어쓰기 정리]");
            if (Data.Settings.WarnNegative)
            {
                var neg = TextTools.FindNegative(t);
                if (neg.Count > 0) warns.Add("부정적으로 읽힐 수 있는 표현: " + string.Join(", ", neg));
            }
            lbWarn.Text = string.Join("\r\n", warns);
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
                Storage.Save(Data);
                lbSave.Text = "저장됨 " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception ex)
            {
                lbSave.Text = "저장 실패!";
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
            int lvFilter = rbL0.Checked ? 0 : rbL1.Checked ? 1 : rbL2.Checked ? 2 : -1;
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
                if (r.Recommend) row.DefaultCellStyle.BackColor = Color.FromArgb(255, 249, 219);
                if (used.Length > 0 && used.Contains(r.Text)) row.Cells[2].Style.ForeColor = Ui.Muted;
            }
            bank.ResumeLayout();
            int total = Bank.For(CurItem, Data).Count();
            lbBankInfo.Text = bankRows.Count + "문장 표시 (주제 " + total + "개)  ·  두 번 클릭 또는 Enter로 넣기 · 이미 넣은 문장은 흐리게";
            if (total == 0 && CurItem.Area == "교과")
                lbBankInfo.Text = "이 과목·학년군의 예시문이 아직 없습니다. 직접 쓰고 [내 문장으로 저장]을 쓰세요.";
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
}
