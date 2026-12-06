// 학생 명부와 학급 정보
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Saenggibu
{
    public class StudentsForm : Form
    {
        readonly AppData data;
        DataGridView grid;
        NumericUpDown nYear, nGrade, nClass;
        TextBox tbSchool, tbTeacher;

        public StudentsForm(AppData data)
        {
            this.data = data;
            Ui.Form(this, "학생 명부 · 학급 정보", 560, 640);
            MinimizeBox = false;

            nYear = new NumericUpDown { Minimum = 2000, Maximum = 2100, Value = Math.Max(2000, Math.Min(2100, data.Info.Year)), Width = Ui.S(72) };
            nGrade = new NumericUpDown { Minimum = 1, Maximum = 6, Value = Math.Max(1, Math.Min(6, data.Info.Grade)), Width = Ui.S(48) };
            nClass = new NumericUpDown { Minimum = 1, Maximum = 30, Value = Math.Max(1, Math.Min(30, data.Info.ClassNo)), Width = Ui.S(48) };
            tbSchool = new TextBox { Text = data.Info.School, Width = Ui.S(150) };
            tbTeacher = new TextBox { Text = data.Info.Teacher, Width = Ui.S(90) };
            var r1 = Ui.Row(nYear, Ui.Lbl("학년도"), nGrade, Ui.Lbl("학년"), nClass, Ui.Lbl("반"));
            var r2 = Ui.Row(Ui.Lbl("학교"), tbSchool, Ui.Lbl("담임"), tbTeacher);

            grid = new DataGridView
            {
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                Dock = DockStyle.Fill, AllowUserToAddRows = true, AllowUserToDeleteRows = true, RowHeadersWidth = Ui.S(28),
                BackgroundColor = Ui.Surface, BorderStyle = BorderStyle.None, SelectionMode = DataGridViewSelectionMode.CellSelect,
            };
            Ui.Table(grid);
            grid.RowTemplate.Height = Ui.S(34);
            grid.Columns.Add("no", "번호"); grid.Columns.Add("name", "이름");
            grid.Columns[0].Width = Ui.S(70); grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.DefaultCellStyle.Font = Ui.F(11f);
            foreach (var s in data.SortedStudents())
            {
                int i = grid.Rows.Add(s.No, s.Name);
                grid.Rows[i].Tag = s.Id;
            }
            grid.KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.V) { PasteFromClipboard(); e.Handled = true; } };

            var hint = Ui.Lbl("엑셀이나 나이스 명렬표에서 '번호, 이름' 두 열(또는 이름 한 열)을 복사한 뒤 [붙여넣기]를 누르세요.\r\n줄을 지우려면 왼쪽 칸을 눌러 줄을 고른 뒤 Delete 키.", 9f, false, Ui.Muted);
            hint.Dock = DockStyle.Top; hint.Padding = new Padding(Ui.S(6), 0, 0, Ui.S(4));
            var tools = Ui.Row(
                Ui.Btn("붙여넣기 (Ctrl+V)", (s, e) => PasteFromClipboard()),
                Ui.Btn("번호 1부터 다시 매기기", (s, e) => Renumber()),
                Ui.Btn("모두 지우기", (s, e) => { if (MessageBox.Show(this, "명단을 모두 지울까요? (확인을 눌러야 실제로 반영됩니다)", "명부", MessageBoxButtons.YesNo) == DialogResult.Yes) grid.Rows.Clear(); }));

            var ok = Ui.Btn("확인", (s, e) => OnOk(), true);
            var cancel = Ui.Btn("취소", (s, e) => { DialogResult = DialogResult.Cancel; });
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(Ui.S(6)) };
            bar.Controls.Add(ok); bar.Controls.Add(cancel);
            CancelButton = cancel;

            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8), 0, Ui.S(8), 0) };
            wrap.Controls.Add(grid);
            Controls.Add(wrap);
            Controls.Add(tools);
            Controls.Add(hint);
            Controls.Add(r2);
            Controls.Add(r1);
            Controls.Add(bar);
        }

        void PasteFromClipboard()
        {
            string t = NeisSender.GetClipboardText();
            if (string.IsNullOrWhiteSpace(t)) { MessageBox.Show(this, "클립보드에 글이 없습니다.", "붙여넣기"); return; }
            var rows = new List<KeyValuePair<int, string>>();
            int auto = grid.Rows.Cast<DataGridViewRow>().Where(r => !r.IsNewRow).Select(r => ToInt(r.Cells[0].Value)).DefaultIfEmpty(0).Max();
            foreach (var raw in t.Replace("\r", "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                var cols = Regex.Split(line, @"\t|,|\s{2,}").Select(c => c.Trim()).Where(c => c.Length > 0).ToArray();
                if (cols.Length == 0) continue;
                int no; string name;
                if (cols.Length >= 2 && int.TryParse(cols[0], out no)) name = cols[1];
                else
                {
                    var m = Regex.Match(line, @"^(\d+)\s*[.)번]?\s+(.+)$");
                    if (m.Success) { no = int.Parse(m.Groups[1].Value); name = m.Groups[2].Value.Trim(); }
                    else { no = ++auto; name = cols[0]; }
                }
                if (name == "이름" || name == "성명") continue;     // 머리글
                rows.Add(new KeyValuePair<int, string>(no, name));
                auto = Math.Max(auto, no);
            }
            if (rows.Count == 0) { MessageBox.Show(this, "이름을 찾지 못했습니다.", "붙여넣기"); return; }
            bool replace = grid.Rows.Count > 1 &&
                MessageBox.Show(this, rows.Count + "명을 찾았습니다.\r\n\r\n[예] 기존 명단에 같은 번호가 있으면 이름을 바꾸고, 없으면 추가\r\n[아니요] 취소", "붙여넣기", MessageBoxButtons.YesNo) != DialogResult.Yes;
            if (replace) return;
            foreach (var kv in rows)
            {
                var exist = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(r => !r.IsNewRow && ToInt(r.Cells[0].Value) == kv.Key);
                if (exist != null) exist.Cells[1].Value = kv.Value;
                else grid.Rows.Add(kv.Key, kv.Value);
            }
            grid.Sort(new RowComparer());
        }

        class RowComparer : System.Collections.IComparer
        {
            public int Compare(object a, object b)
            {
                return ToInt(((DataGridViewRow)a).Cells[0].Value).CompareTo(ToInt(((DataGridViewRow)b).Cells[0].Value));
            }
        }

        static int ToInt(object v)
        {
            int n;
            return v != null && int.TryParse(v.ToString().Trim(), out n) ? n : 0;
        }

        void Renumber()
        {
            int n = 1;
            foreach (DataGridViewRow r in grid.Rows) if (!r.IsNewRow) r.Cells[0].Value = n++;
        }

        void OnOk()
        {
            grid.EndEdit();
            var list = new List<Student>();
            var seenNo = new HashSet<int>();
            foreach (DataGridViewRow r in grid.Rows)
            {
                if (r.IsNewRow) continue;
                string name = (Convert.ToString(r.Cells[1].Value) ?? "").Trim();
                if (name.Length == 0) continue;
                int no = ToInt(r.Cells[0].Value);
                if (no <= 0) { MessageBox.Show(this, name + " 학생의 번호를 입력하세요.", "명부"); return; }
                if (!seenNo.Add(no)) { MessageBox.Show(this, no + "번이 두 번 있습니다.", "명부"); return; }
                list.Add(new Student { Id = r.Tag as string ?? Guid.NewGuid().ToString("N").Substring(0, 12), No = no, Name = name });
            }
            // 지워진 학생의 작성 내용
            var removed = data.Students.Where(s => !list.Any(x => x.Id == s.Id)).ToList();
            int lost = removed.Sum(s => data.Comments.Values.Count(d => d.ContainsKey(s.Id)));
            if (lost > 0 && MessageBox.Show(this, "명단에서 빠진 학생 " + removed.Count + "명의 작성 내용 " + lost + "개가 함께 지워집니다.\r\n(지우기 전 백업을 만듭니다.) 계속할까요?", "명부", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            if (lost > 0) Storage.Backup("before_roster");
            foreach (var s in removed)
            {
                foreach (var d in data.Comments.Values) d.Remove(s.Id);
                foreach (var a in data.Assessments.Values) foreach (var tp in a.Topics) tp.Levels.Remove(s.Id);
            }

            int oldGrade = data.Info.Grade;
            data.Students = list;
            data.Info.Year = (int)nYear.Value;
            data.Info.Grade = (int)nGrade.Value;
            data.Info.ClassNo = (int)nClass.Value;
            data.Info.School = tbSchool.Text.Trim();
            data.Info.Teacher = tbTeacher.Text.Trim();
            // 학년이 바뀌었고 과목 목록이 예전 학년 기본값 그대로면 새 학년 과목으로
            if (oldGrade != data.Info.Grade && data.Settings.Subjects.SequenceEqual(Items.DefaultSubjects(oldGrade)))
                data.Settings.Subjects = Items.DefaultSubjects(data.Info.Grade);
            DialogResult = DialogResult.OK;
        }
    }
}
