// 설정: 글자수, 과목, 특수문자 바꾸기, 글꼴
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Saenggibu
{
    public class SettingsForm : Form
    {
        readonly AppData data;
        readonly Dictionary<string, NumericUpDown> limits = new Dictionary<string, NumericUpDown>();
        TextBox tbSubjects, tbReps;
        NumericUpDown nFont;
        CheckBox chkNeg;

        public SettingsForm(AppData data)
        {
            this.data = data;
            Ui.Form(this, "설정", 720, 600);
            MinimizeBox = false;

            var left = new FlowLayoutPanel { Dock = DockStyle.Left, Width = Ui.S(300), FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(Ui.S(10)), AutoScroll = true };
            left.Controls.Add(Ui.Lbl("항목별 최대 글자수", 11f, true));
            left.Controls.Add(Ui.Lbl("해마다 학교생활기록부 기재요령을 확인해\r\n맞게 고쳐 주세요.", 9f, false, Ui.Muted));
            foreach (var a in Items.Areas)
            {
                var n = new NumericUpDown { Minimum = 50, Maximum = 3000, Increment = 50, Width = Ui.S(80) };
                int v; n.Value = data.Settings.Limits.TryGetValue(a, out v) ? Math.Max(50, Math.Min(3000, v)) : 500;
                limits[a] = n;
                var row = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
                var l = Ui.Lbl(a == "교과" ? "교과(과목별)" : a == "종합" ? "행동특성 및 종합의견" : "창체 · " + a); l.Width = Ui.S(150); l.AutoSize = false;
                row.Controls.Add(l); row.Controls.Add(n); row.Controls.Add(Ui.Lbl("자"));
                left.Controls.Add(row);
            }
            left.Controls.Add(Ui.Lbl(" ", 6f));
            left.Controls.Add(Ui.Lbl("글자 크기", 11f, true));
            nFont = new NumericUpDown { Minimum = 9, Maximum = 24, DecimalPlaces = 0, Value = (decimal)Math.Max(9, Math.Min(24, data.Settings.FontSize)), Width = Ui.S(70) };
            left.Controls.Add(nFont);
            left.Controls.Add(Ui.Lbl(" ", 6f));
            chkNeg = new CheckBox { Text = "부정적으로 읽힐 수 있는 표현 알려 주기", AutoSize = true, Checked = data.Settings.WarnNegative };
            left.Controls.Add(chkNeg);
            left.Controls.Add(Ui.Lbl(" ", 6f));
            left.Controls.Add(Ui.Btn("글자수·과목 기본값으로", (s, e) =>
            {
                foreach (var kv in Items.DefaultLimits) limits[kv.Key].Value = kv.Value;
                tbSubjects.Text = string.Join("\r\n", Items.DefaultSubjects(data.Info.Grade));
            }));

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(Ui.S(10)) };
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
            right.Controls.Add(Ui.Lbl("교과 과목 (한 줄에 하나, 순서대로)", 11f, true), 0, 0);
            tbSubjects = new TextBox { Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, Text = string.Join("\r\n", data.Settings.Subjects), Font = Ui.F(10.5f) };
            right.Controls.Add(tbSubjects, 0, 1);
            right.Controls.Add(Ui.Lbl("나이스 올리기 전 바꿀 문자 (바꿀것=>바뀔것, 한 줄에 하나)", 11f, true), 0, 2);
            tbReps = new TextBox
            {
                Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, Font = Ui.F(10.5f),
                Text = string.Join("\r\n", data.Settings.Replacements.Select(r => Show(r.From) + "=>" + Show(r.To))),
            };
            right.Controls.Add(tbReps, 0, 3);

            var ok = Ui.Btn("확인", (s, e) => OnOk(), true);
            var cancel = Ui.Btn("취소", (s, e) => { DialogResult = DialogResult.Cancel; });
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(Ui.S(6)) };
            bar.Controls.Add(ok); bar.Controls.Add(cancel);
            var note = Ui.Lbl("  탭은 \\t, 줄 안 띄는 공백은 \\u00A0 로 적습니다.", 9f, false, Ui.Muted);
            bar.Controls.Add(note);
            CancelButton = cancel;

            Controls.Add(right);
            Controls.Add(left);
            Controls.Add(bar);
        }

        static string Show(string s)
        {
            return (s ?? "").Replace("\t", "\\t").Replace("\u00A0", "\\u00A0");
        }

        static string Unshow(string s)
        {
            return (s ?? "").Replace("\\t", "\t").Replace("\\u00A0", "\u00A0");
        }

        void OnOk()
        {
            var subs = tbSubjects.Text.Replace("\r", "").Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();
            if (subs.Count == 0) { MessageBox.Show(this, "과목을 하나 이상 입력하세요.", "설정"); return; }
            var reps = new List<Replace>();
            foreach (var line in tbReps.Text.Replace("\r", "").Split('\n'))
            {
                if (line.Trim().Length == 0) continue;
                int p = line.IndexOf("=>", StringComparison.Ordinal);
                if (p <= 0) { MessageBox.Show(this, "바꿀 문자 형식이 틀렸습니다: " + line + "\r\n예) “=>\"", "설정"); return; }
                reps.Add(new Replace { From = Unshow(line.Substring(0, p)), To = Unshow(line.Substring(p + 2)) });
            }
            var removedSubs = data.Settings.Subjects.Except(subs).Where(sub => data.Comments.Any(kv => kv.Key.StartsWith("교과|" + sub + "|") && kv.Value.Count > 0)).ToList();
            if (removedSubs.Count > 0 && MessageBox.Show(this, "목록에서 뺀 과목에 작성된 내용이 있습니다: " + string.Join(", ", removedSubs) +
                "\r\n내용은 지우지 않고 보관합니다(과목을 다시 넣으면 보입니다). 계속할까요?", "설정", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            foreach (var kv in limits) data.Settings.Limits[kv.Key] = (int)kv.Value.Value;
            data.Settings.Subjects = subs;
            data.Settings.Replacements = reps;
            data.Settings.FontSize = (float)nFont.Value;
            data.Settings.WarnNegative = chkNeg.Checked;
            DialogResult = DialogResult.OK;
        }
    }
}
