// 점검: 빈칸, 글자수 초과, 특수문자, 부정 표현, 학생 간 같은 문장
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Saenggibu
{
    public class CheckForm : Form
    {
        readonly AppData data;
        readonly List<Item> items;
        ComboBox cbScope;
        CheckBox chkEmpty, chkOver, chkOdd, chkNeg, chkDup;
        ListView list;
        Label lbSum;
        public bool Changed;
        public string GoKey, GoStudent;

        class Hit { public Item Item; public Student S; public string Kind; public string Detail; }

        public CheckForm(AppData data, Item current)
        {
            this.data = data;
            items = Items.Build(data);
            Ui.Form(this, "점검", 960, 620);
            MinimumSize = new Size(Ui.S(700), Ui.S(420));

            cbScope = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(270), MaxDropDownItems = 30 };
            cbScope.Items.Add("모든 항목");
            foreach (var it in items) cbScope.Items.Add(it);
            int i = current == null ? -1 : items.FindIndex(x => x.Key == current.Key);
            cbScope.SelectedIndex = i >= 0 ? i + 1 : 0;
            cbScope.SelectedIndexChanged += (s, e) => Run();

            chkEmpty = Chk("빈칸", true); chkOver = Chk("글자수 초과", true); chkOdd = Chk("특수문자", true);
            chkNeg = Chk("부정 표현", true); chkDup = Chk("같은 문장(3명 이상)", true);

            list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, Font = Ui.F(10f), BorderStyle = BorderStyle.None };
            list.Columns.Add("항목", Ui.S(200)); list.Columns.Add("번호", Ui.S(46)); list.Columns.Add("이름", Ui.S(76));
            list.Columns.Add("문제", Ui.S(110)); list.Columns.Add("내용", Ui.S(480));
            list.DoubleClick += (s, e) =>
            {
                if (list.SelectedItems.Count == 0) return;
                var h = (Hit)list.SelectedItems[0].Tag;
                GoKey = h.Item.Key; GoStudent = h.S == null ? null : h.S.Id;
                Close();
            };

            lbSum = Ui.Lbl("", 10f, true);
            var top = Ui.Row(Ui.Lbl("범위"), cbScope, chkEmpty, chkOver, chkOdd, chkNeg, chkDup);
            var bottom = Ui.Row(
                Ui.Btn("특수문자·띄어쓰기 일괄 정리", (s, e) => CleanAll(), true),
                lbSum,
                Ui.Lbl("  줄을 두 번 클릭하면 그 학생으로 갑니다.", 9f, false, Ui.Muted),
                Ui.Btn("닫기", (s, e) => Close()));
            bottom.Dock = DockStyle.Bottom;

            var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(8), 0, Ui.S(8), 0) };
            wrap.Controls.Add(list);
            Controls.Add(wrap);
            Controls.Add(top);
            Controls.Add(bottom);
            Run();
        }

        CheckBox Chk(string t, bool on)
        {
            var c = new CheckBox { Text = t, Checked = on, AutoSize = true, Margin = new Padding(Ui.S(6), Ui.S(7), Ui.S(3), 0) };
            c.CheckedChanged += (s, e) => Run();
            return c;
        }

        IEnumerable<Item> Scope()
        {
            var it = cbScope.SelectedItem as Item;
            return it == null ? items : new List<Item> { it };
        }

        void Run()
        {
            var hits = new List<Hit>();
            var students = data.SortedStudents();
            foreach (var it in Scope())
            {
                int limit;
                if (!data.Settings.Limits.TryGetValue(it.Area, out limit)) limit = 500;
                var sentenceUse = new Dictionary<string, List<Student>>();
                bool anyFilled = students.Any(s => data.Get(it.Key, s.Id).Trim().Length > 0);
                foreach (var s in students)
                {
                    var t = data.Get(it.Key, s.Id);
                    if (t.Trim().Length == 0)
                    {
                        // 전혀 손대지 않은 항목은 빈칸 목록에서 제외(모든 항목 범위일 때)
                        if (chkEmpty.Checked && (anyFilled || cbScope.SelectedIndex > 0)) hits.Add(new Hit { Item = it, S = s, Kind = "빈칸", Detail = "" });
                        continue;
                    }
                    int n = TextTools.Chars(t);
                    if (chkOver.Checked && n > limit) hits.Add(new Hit { Item = it, S = s, Kind = "글자수 초과", Detail = n + "/" + limit + "자 · " + TextTools.Ellipsis(t, 60) });
                    var odd = TextTools.OddChars(t);
                    if (chkOdd.Checked && odd.Count > 0) hits.Add(new Hit { Item = it, S = s, Kind = "특수문자", Detail = string.Join(" ", odd) });
                    var neg = TextTools.FindNegative(t);
                    if (chkNeg.Checked && neg.Count > 0) hits.Add(new Hit { Item = it, S = s, Kind = "부정 표현", Detail = string.Join(", ", neg) });
                    foreach (var sen in TextTools.Sentences(t).Distinct())
                    {
                        List<Student> l;
                        if (!sentenceUse.TryGetValue(sen, out l)) { l = new List<Student>(); sentenceUse[sen] = l; }
                        l.Add(s);
                    }
                }
                if (chkDup.Checked)
                    foreach (var kv in sentenceUse.Where(x => x.Value.Count >= 3).OrderByDescending(x => x.Value.Count))
                        hits.Add(new Hit
                        {
                            Item = it, S = kv.Value[0], Kind = "같은 문장 " + kv.Value.Count + "명",
                            Detail = string.Join(",", kv.Value.Select(x => x.No.ToString())) + "번 · " + TextTools.Ellipsis(kv.Key, 70),
                        });
            }
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var h in hits)
            {
                var lv = new ListViewItem(new[] { h.Item.Label, h.S == null ? "" : h.S.No.ToString(), h.S == null ? "" : h.S.Name, h.Kind, h.Detail }) { Tag = h };
                lv.ForeColor = h.Kind == "빈칸" ? Ui.Muted : h.Kind.StartsWith("같은") ? Ui.Caution : Ui.Warn;
                list.Items.Add(lv);
            }
            list.EndUpdate();
            lbSum.Text = hits.Count == 0 ? "  문제 없음 ✔" : "  " + hits.Count + "건";
            lbSum.ForeColor = hits.Count == 0 ? Ui.Good : Ui.Ink;
        }

        void CleanAll()
        {
            int changed = 0;
            var todo = new List<KeyValuePair<string, KeyValuePair<string, string>>>();
            foreach (var it in Scope())
            {
                Dictionary<string, string> d;
                if (!data.Comments.TryGetValue(it.Key, out d)) continue;
                foreach (var kv in d)
                {
                    var c = TextTools.Clean(kv.Value, data.Settings.Replacements, true);
                    if (c != kv.Value) todo.Add(new KeyValuePair<string, KeyValuePair<string, string>>(it.Key, new KeyValuePair<string, string>(kv.Key, c)));
                }
            }
            if (todo.Count == 0) { MessageBox.Show(this, "정리할 내용이 없습니다.", "정리"); return; }
            if (MessageBox.Show(this, todo.Count + "개 문장의 특수문자·띄어쓰기·줄바꿈을 정리합니다. (먼저 백업합니다) 계속할까요?", "정리", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            try { Storage.Save(data); Storage.Backup("before_clean"); } catch { }
            foreach (var t in todo) { data.Set(t.Key, t.Value.Key, t.Value.Value); changed++; }
            Changed = true;
            Run();
            MessageBox.Show(this, changed + "개를 정리했습니다.", "정리");
        }
    }
}
