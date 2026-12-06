// AI 다듬기: 프로그램은 AI를 쓰지 않음
// ① 모든 학생의 교과·창체·행발을 정리한 엑셀 파일과, 그 파일을 고쳐 달라는 프롬프트를 만듦
// ② 선생님이 개인 AI(챗GPT, Claude, Gemini 등)에 파일과 프롬프트를 주고 받은 엑셀 파일을 다시 읽어 넣음
// - 학생 이름은 빼고 번호만. 문장 속 이름은 ○○으로 가림(선택)
// - 학생끼리 겹치는 문장은 프로그램이 미리 찾아 파일에 적어 둠
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Saenggibu
{
    public class AiOptions
    {
        public bool Subjects = true;    // 교과 세특
        public int Term;                // 교과: 0 두 학기 모두, 1, 2
        public bool Activities = true;  // 창체(자율·자치, 동아리, 진로)
        public bool Behavior = true;    // 행발(행동특성 및 종합의견)
        public bool Dedup = true;       // 학생끼리 겹치는 문장 바꾸기
        public bool Negative = true;    // 부정 표현 다듬기
        public bool Spelling = true;    // 맞춤법·띄어쓰기
        public bool Mask = true;        // 문장 속 이름을 ○○으로
        public bool Names;              // 이름 열 넣기 (AI에 보낼 때는 끄기)
        public int Length;              // 0 지금과 비슷하게, 1 최대 글자수에 가깝게, 2 조금 줄이기
        public string Extra = "";

        /// 파일 내용이 달라지는 설정 (바뀌면 파일을 다시 저장해야 함)
        public string FileKey { get { return Subjects + "/" + Term + "/" + Activities + "/" + Behavior + "/" + Mask + "/" + Names; } }
    }

    public static class AiPrompt
    {
        public const string MaskText = "○○";
        public const string SheetMain = "학생기록", SheetDup = "겹치는 문장", SheetGuide = "안내";
        public const string ColEdit = "고친 내용", ColOrig = "원래 내용", ColCode = "항목 코드", ColDup = "겹치는 학생";

        /* ======================= 파일에 넣을 내용 ======================= */

        public class Row
        {
            public Item Item;
            public Student S;
            public string Text;          // 파일에 넣는 글(이름 가림)
            public int Limit;
            public List<int> DupWith = new List<int>();
            public bool First;           // 이 항목의 첫 줄
        }

        public class Dup { public Item Item; public string Sentence; public List<int> Nos; }

        public class Export
        {
            public List<Row> Rows = new List<Row>();
            public List<Dup> Dups = new List<Dup>();
            public int Students;
            public List<Item> Items = new List<Item>();
            public int ItemCount { get { return Rows.Select(r => r.Item.Key).Distinct().Count(); } }
        }

        public static string Group(Item it) { return it.Area == "교과" ? "교과" : it.Area == "종합" ? "행발" : "창체"; }

        public static string ShortLabel(Item it)
        {
            switch (it.Area)
            {
                case "교과": return it.Subject + " " + it.Term + "학기";
                case "종합": return "행동특성 및 종합의견";
                default: return it.Area + "활동";
            }
        }

        /// 파일에 적는 항목 코드: '|'는 표 구분선과 헷갈리므로 '/'로
        public static string Code(Item it) { return it.Key.Replace('|', '/'); }

        public static int LimitOf(AppData data, Item it)
        {
            int n;
            return data.Settings.Limits.TryGetValue(it.Area, out n) && n > 0 ? n : 500;
        }

        public static List<Item> Scope(AppData data, AiOptions o)
        {
            return Items.Build(data).Where(it =>
                it.Area == "교과" ? o.Subjects && (o.Term == 0 || o.Term == it.Term)
                : it.Area == "종합" ? o.Behavior
                : o.Activities).ToList();
        }

        /// 문장 속 학생 이름(성 포함, 이름만)을 ○○으로
        public static string Mask(string text, string name)
        {
            name = (name ?? "").Trim();
            if (name.Length < 2 || string.IsNullOrEmpty(text)) return text ?? "";
            text = text.Replace(name, MaskText);
            if (name.Length >= 3) text = text.Replace(name.Substring(1), MaskText);
            return text;
        }

        /// 두 명 이상에게 똑같이 들어 있는 문장과 그 학생 번호 (번호, 글)
        public static List<KeyValuePair<string, List<int>>> Duplicates(IEnumerable<KeyValuePair<int, string>> texts)
        {
            var use = new Dictionary<string, List<int>>();
            foreach (var d in texts)
                foreach (var sen in TextTools.Sentences(d.Value ?? "").Select(x => x.Trim()).Distinct())
                {
                    if (sen.Length < 8) continue;   // '성실함.' 같은 아주 짧은 문장은 빼고
                    List<int> l;
                    if (!use.TryGetValue(sen, out l)) { l = new List<int>(); use[sen] = l; }
                    if (!l.Contains(d.Key)) l.Add(d.Key);
                }
            return use.Where(x => x.Value.Count >= 2).OrderByDescending(x => x.Value.Count).ThenBy(x => x.Value[0]).ToList();
        }

        public static Export Collect(AppData data, AiOptions o)
        {
            var ex = new Export();
            var students = data.SortedStudents();
            var used = new HashSet<string>();
            foreach (var it in Scope(data, o))
            {
                var rows = new List<Row>();
                foreach (var s in students)
                {
                    var t = (data.Get(it.Key, s.Id) ?? "").Trim();
                    if (t.Length == 0) continue;
                    rows.Add(new Row { Item = it, S = s, Text = o.Mask ? Mask(t, s.Name) : t, Limit = LimitOf(data, it) });
                    used.Add(s.Id);
                }
                if (rows.Count == 0) continue;
                rows[0].First = true;
                ex.Items.Add(it);
                foreach (var kv in Duplicates(rows.Select(r => new KeyValuePair<int, string>(r.S.No, r.Text))))
                {
                    ex.Dups.Add(new Dup { Item = it, Sentence = kv.Key, Nos = kv.Value });
                    foreach (var r in rows)
                        if (kv.Value.Contains(r.S.No))
                            foreach (var no in kv.Value) if (no != r.S.No && !r.DupWith.Contains(no)) r.DupWith.Add(no);
                }
                foreach (var r in rows) r.DupWith.Sort();
                ex.Rows.AddRange(rows);
            }
            ex.Students = used.Count;
            return ex;
        }

        public static string DefaultFileName(AppData data)
        {
            return "생기부_AI다듬기_" + data.Info.Grade + "학년" + data.Info.ClassNo + "반_" + DateTime.Now.ToString("MMdd") + ".xlsx";
        }

        static string ScopeText(AiOptions o)
        {
            var l = new List<string>();
            if (o.Subjects) l.Add("교과학습발달상황 세부능력 및 특기사항" + (o.Term == 0 ? "(1·2학기)" : "(" + o.Term + "학기)"));
            if (o.Activities) l.Add("창의적 체험활동 특기사항(자율·자치, 동아리, 진로)");
            if (o.Behavior) l.Add("행동특성 및 종합의견");
            return string.Join(", ", l);
        }

        /* ======================= 엑셀 파일 ======================= */

        class Cols
        {
            public List<string> Names = new List<string>();
            public List<double> Widths = new List<double>();
            public int Add(string name, double w) { Names.Add(name); Widths.Add(w); return Names.Count - 1; }
        }

        public static void SaveWorkbook(AppData data, AiOptions o, Export ex, string path, string prompt)
        {
            var w = new XlsxWriter { Title = "생기부 AI 다듬기", Creator = "우리반 생기부 도우미" };
            const string Ink = "191F28", Sub = "4E5968", Muted = "8B95A1", Line = "E5E8EB", GroupLine = "B0B8C1";

            int fBody = w.Font(false, 10, Ink), fBold = w.Font(true, 10, Ink), fMuted = w.Font(false, 9, Muted), fSub = w.Font(false, 10, Sub);
            int fEditHead = w.Font(true, 10, "8A4B00"), fDup = w.Font(false, 9.5, "8A4B00"), fTitle = w.Font(true, 16, "1B64DA"), fSection = w.Font(true, 11, Ink);
            int fCode = w.Font(false, 9, Muted), fMono = w.Font(false, 9.5, Sub);
            int hFill = w.Fill("F2F4F6"), editHeadFill = w.Fill("FFE7B3"), editFill = w.Fill("FFFBF0"), dupFill = w.Fill("FFF4E0"), softFill = w.Fill("F7F8FA"), accentSoft = w.Fill("E8F3FF");
            int bLine = w.Border(Line), bGroup = w.Border(Line, GroupLine), bHead = w.Border("D1D6DB");

            int sHead = w.Style(fBold, hFill, bHead, "center", "center", true);
            int sHeadEdit = w.Style(fEditHead, editHeadFill, bHead, "center", "center", true);
            // [첫 줄 여부] 묶음 첫 줄은 위 선을 진하게, 구분·항목을 진한 글씨로
            Func<bool, int, int, string, bool, int> st = (first, font, fill, h, wrap) => w.Style(font, fill, first ? bGroup : bLine, h, "top", wrap);

            var c = new Cols();
            int cGroup = c.Add("구분", 7), cItem = c.Add("항목", 18), cNo = c.Add("번호", 6);
            int cName = o.Names ? c.Add("이름", 9) : -1;
            int cLimit = c.Add("최대 글자수", 8), cOrig = c.Add(ColOrig, 54), cOrigLen = c.Add("원래 글자수", 8);
            int cEdit = c.Add(ColEdit, 54), cEditLen = c.Add("고친 글자수", 8), cDup = c.Add(ColDup, 14), cCode = c.Add(ColCode, 15);
            string L = XlsxWriter.Col(cLimit), E = XlsxWriter.Col(cEdit), EL = XlsxWriter.Col(cEditLen), OL = XlsxWriter.Col(cOrigLen);

            // ── 학생기록
            var main = new XSheet { Name = SheetMain, FreezeRows = 1, FreezeCols = cNo + 1, AutoFilter = true, RepeatHeader = true, Landscape = true, TabColor = "3182F6", ActiveCell = E + "2" };
            main.Widths.AddRange(c.Widths);
            main.Add(33, c.Names.Select((n, i) => XlsxWriter.T(n, i == cEdit ? sHeadEdit : sHead)).ToArray());
            for (int i = 0; i < ex.Rows.Count; i++)
            {
                var r = ex.Rows[i];
                bool f = r.First;
                int rn = i + 2;
                var cells = new XCell[c.Names.Count];
                cells[cGroup] = XlsxWriter.T(Group(r.Item), st(f, f ? fBold : fMuted, 0, "center", false));
                cells[cItem] = XlsxWriter.T(ShortLabel(r.Item), st(f, f ? fBold : fMuted, 0, "left", true));
                cells[cNo] = XlsxWriter.N(r.S.No, st(f, fBold, 0, "center", false));
                if (cName >= 0) cells[cName] = XlsxWriter.T(r.S.Name, st(f, fBody, 0, "center", false));
                cells[cLimit] = XlsxWriter.N(r.Limit, st(f, fSub, 0, "center", false));
                cells[cOrig] = XlsxWriter.T(r.Text, st(f, fBody, 0, "left", true));
                cells[cOrigLen] = XlsxWriter.N(TextTools.Chars(r.Text), st(f, fSub, 0, "center", false));
                cells[cEdit] = XlsxWriter.T("", st(f, fBody, editFill, "left", true));
                cells[cEditLen] = XlsxWriter.F("IF(" + E + rn + "=\"\",\"\",LEN(" + E + rn + "))", st(f, fSub, editFill, "center", false));
                cells[cDup] = r.DupWith.Count > 0 ? XlsxWriter.T(string.Join(", ", r.DupWith) + "번", st(f, fDup, dupFill, "center", true)) : XlsxWriter.T("", st(f, fBody, 0, "center", false));
                cells[cCode] = XlsxWriter.T(Code(r.Item), st(f, fCode, 0, "left", false));
                double h = Math.Max(XlsxWriter.FitHeight(r.Text, c.Widths[cOrig]), XlsxWriter.FitHeight(string.Join(", ", r.DupWith) + "번", c.Widths[cDup]));
                // 고친 내용이 조금 길어져도 보이도록 여유
                main.Add(h > 0 ? h + 10 : 33, cells);
            }
            int last = ex.Rows.Count + 1;
            if (ex.Rows.Count > 0)
            {
                int over = w.Dxf("E42939", "FFEEEE", true);
                int overText = w.Dxf("E42939", null, true);
                main.Conditions.Add(new[] { EL + "2:" + EL + last, "AND(ISNUMBER(" + EL + "2)," + EL + "2>" + L + "2)", over.ToString() });
                main.Conditions.Add(new[] { OL + "2:" + OL + last, OL + "2>" + L + "2", overText.ToString() });
            }

            // ── 겹치는 문장
            var dup = new XSheet { Name = SheetDup, FreezeRows = 1, AutoFilter = ex.Dups.Count > 0, RepeatHeader = true, Landscape = true, TabColor = "E07A00" };
            dup.Widths.AddRange(new double[] { 7, 18, 20, 8, 80 });
            dup.Add(28, new[] { "구분", "항목", "학생 번호", "학생 수", "겹치는 문장" }.Select(n => XlsxWriter.T(n, sHead)).ToArray());
            if (ex.Dups.Count == 0)
                dup.Add(24, XlsxWriter.T("", 0), XlsxWriter.T("", 0), XlsxWriter.T("", 0), XlsxWriter.T("", 0), XlsxWriter.T("학생끼리 똑같이 들어 있는 문장이 없습니다.", w.Style(fSub, 0, 0)));
            string prevItem = null;
            foreach (var d in ex.Dups)
            {
                bool f = d.Item.Key != prevItem;
                prevItem = d.Item.Key;
                double h = Math.Max(XlsxWriter.FitHeight(d.Sentence, 80), XlsxWriter.FitHeight(string.Join(", ", d.Nos) + "번", 20));
                dup.Add(h > 0 ? h : 22,
                    XlsxWriter.T(Group(d.Item), st(f, f ? fBold : fMuted, 0, "center", false)),
                    XlsxWriter.T(ShortLabel(d.Item), st(f, f ? fBold : fMuted, 0, "left", true)),
                    XlsxWriter.T(string.Join(", ", d.Nos) + "번", st(f, fDup, dupFill, "center", true)),
                    XlsxWriter.N(d.Nos.Count, st(f, fSub, 0, "center", false)),
                    XlsxWriter.T(d.Sentence, st(f, fBody, 0, "left", true)));
            }

            // ── 안내
            var g = new XSheet { Name = SheetGuide, TabColor = "8B95A1", ActiveCell = "A1" };
            g.Widths.AddRange(new double[] { 2, 16, 96 });
            int sTitle = w.Style(fTitle, 0, 0, "left", "center");
            int sSubT = w.Style(fSub, 0, 0, "left", "center");
            int sSection = w.Style(fSection, 0, 0, "left", "bottom");
            int sLabel = w.Style(fBold, softFill, bLine, "left", "top", true, 1);
            int sText = w.Style(fBody, 0, bLine, "left", "top", true, 1);
            int sEditLabel = w.Style(fEditHead, editHeadFill, bLine, "left", "top", true, 1);
            int sNote = w.Style(fBody, accentSoft, bLine, "left", "top", true, 1);
            int sPrompt = w.Style(fMono, softFill, 0, "left", "top", true, 1);
            int sPromptSide = w.Style(fBold, softFill, 0, "left", "top", true, 1);
            Action<double> gap = hh => g.Add(hh, XlsxWriter.T("", 0));
            Action<string, string, int, int> kv = (k, v, ks, vs) =>
            {
                double hh = XlsxWriter.FitHeight(v, 96, 15, 8);
                g.Add(hh > 0 ? hh : 24, XlsxWriter.T("", 0), XlsxWriter.T(k, ks), XlsxWriter.T(v, vs));
            };
            Action<string> section = t => { gap(10); g.Add(26, XlsxWriter.T("", 0), XlsxWriter.T(t, sSection)); };

            var info = data.Info;
            g.Add(36, XlsxWriter.T("", 0), XlsxWriter.T("생기부 AI 다듬기 파일", sTitle));
            g.Add(20, XlsxWriter.T("", 0), XlsxWriter.T(((info.School ?? "").Trim().Length > 0 ? info.School.Trim() + " · " : "") + info.Year + "학년도 " + info.Grade + "학년 " + info.ClassNo + "반 · "
                + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " 우리반 생기부 도우미에서 만듦", sSubT));
            section("담은 내용");
            kv("범위", ScopeText(o), sLabel, sText);
            kv("분량", "학생 " + ex.Students + "명 · 항목 " + ex.ItemCount + "개 · " + ex.Rows.Count + "줄 (내용을 쓴 칸만 넣었습니다)", sLabel, sText);
            kv("겹치는 문장", ex.Dups.Count == 0 ? "없음" : ex.Dups.Count + "개 — '" + SheetDup + "' 시트와 '" + ColDup + "' 열에 적어 두었습니다.", sLabel, sText);
            kv("개인정보", (o.Names ? "이름 열을 넣었습니다. AI에 보낼 때는 이름 열을 빼고 다시 만드는 것이 안전합니다." : "학생 이름은 넣지 않고 번호만 적었습니다.")
                + (o.Mask ? " 문장 속 이름은 " + MaskText + "으로 가렸습니다." : "") + " 그래도 문장 내용은 AI 서비스로 전송되니 학교의 개인정보·AI 사용 지침을 확인해 주세요.", sLabel, sNote);

            section("쓰는 법");
            kv("1", "프로그램의 AI 다듬기 화면에서 [프롬프트 복사]를 누릅니다.", sLabel, sText);
            kv("2", "내 AI(챗GPT, Claude, Gemini 등) 대화창에 이 엑셀 파일을 올리고, 복사한 프롬프트를 붙여넣어 보냅니다.", sLabel, sText);
            kv("3", "AI가 '" + ColEdit + "' 열을 채워 돌려준 엑셀 파일을 내려받습니다.", sLabel, sText);
            kv("4", "프로그램의 AI 다듬기 화면에서 [AI가 고친 파일 열기]로 넣고, 미리 보며 고를 줄만 [적용]합니다. 적용 전에 자동으로 백업합니다.", sLabel, sText);
            kv("5", "AI가 고친 문장은 꼭 학생별로 읽어 보고 사실과 다른 내용이 없는지 확인해 주세요.", sLabel, sText);

            section("'" + SheetMain + "' 시트의 열");
            kv("구분 · 항목", "교과 / 창체 / 행발과 그 안의 항목(예: 국어 1학기, 동아리활동). 같은 항목끼리 모여 있고 번호 순입니다.", sLabel, sText);
            kv("번호", "학생 번호. 프로그램이 다시 읽을 때 학생을 찾는 값이므로 바꾸지 마세요.", sLabel, sText);
            if (o.Names) kv("이름", "학생 이름. AI에 보낼 때는 빼는 것이 좋습니다.", sLabel, sText);
            kv("최대 글자수", "그 항목에 쓸 수 있는 최대 글자수(공백 포함). 나이스는 한글 1자를 3바이트로 셉니다.", sLabel, sText);
            kv(ColOrig, "지금 프로그램에 쓰여 있는 글(초안).", sLabel, sText);
            kv(ColEdit, "AI가 다듬은 글을 쓰는 칸. 비어 있는 줄은 프로그램이 건너뜁니다.", sEditLabel, sText);
            kv("글자수", "원래·고친 글의 글자수. 최대 글자수를 넘으면 빨간색으로 보입니다.", sLabel, sText);
            kv(ColDup, "같은 항목에서 똑같은 문장이 들어 있는 다른 학생 번호.", sLabel, sText);
            kv(ColCode, "프로그램이 항목을 찾는 값이므로 바꾸지 마세요.", sLabel, sText);

            if (!string.IsNullOrEmpty(prompt))
            {
                section("AI에게 줄 프롬프트 (이 파일을 만들 때의 설정)");
                // 한 칸에 몰면 엑셀 줄 높이 상한을 넘으므로 줄마다 나눔
                bool firstLine = true;
                foreach (var pl in prompt.TrimEnd().Replace("\r\n", "\n").Split('\n'))
                {
                    double hh = XlsxWriter.FitHeight(pl, 96);
                    g.Add(pl.Length == 0 ? 8 : hh > 0 ? hh : 17, XlsxWriter.T("", 0), XlsxWriter.T(firstLine ? "프롬프트" : "", firstLine ? sLabel : sPromptSide), XlsxWriter.T(pl, sPrompt));
                    firstLine = false;
                }
            }

            w.Sheets.Add(main);
            w.Sheets.Add(dup);
            w.Sheets.Add(g);
            w.Active = 0;
            w.Save(path);
        }

        /* ======================= 프롬프트 ======================= */

        public static string Build(AppData data, AiOptions o, Export ex, string fileName)
        {
            var sb = new StringBuilder();
            string file = string.IsNullOrEmpty(fileName) ? "함께 보낸 엑셀 파일" : "함께 보낸 엑셀 파일(" + fileName + ")";
            sb.AppendLine("당신은 초등학교 선생님이 학교생활기록부 문장을 다듬도록 돕는 도우미입니다.");
            sb.AppendLine(file + "에는 " + data.Info.Grade + "학년 학생 " + ex.Students + "명의 " + ScopeText(o) + " 초안이 " + ex.Rows.Count + "줄 들어 있습니다.");
            sb.AppendLine("학생 이름은 빼고 번호만 적었습니다." + (o.Mask ? " 문장 안의 이름은 " + MaskText + "으로 가렸습니다." : ""));
            sb.AppendLine();
            sb.AppendLine("[파일 구조]");
            sb.AppendLine("- '" + SheetMain + "' 시트: 한 줄이 학생 한 명의 한 항목입니다. 같은 항목끼리 모여 있고 번호 순입니다.");
            sb.AppendLine("  · 구분, 항목, 번호, " + ColCode + ": 어느 학생의 어느 항목인지 나타냅니다.");
            sb.AppendLine("  · 최대 글자수: 그 줄에 쓸 수 있는 최대 글자수(공백 포함)입니다.");
            sb.AppendLine("  · " + ColOrig + ": 선생님이 쓴 초안입니다.");
            sb.AppendLine("  · " + ColEdit + ": 비어 있습니다. 다듬은 문장을 여기에 써 주세요.");
            sb.AppendLine("  · " + ColDup + ": 같은 항목에서 똑같은 문장이 들어 있는 다른 학생 번호입니다.");
            sb.AppendLine("- '" + SheetDup + "' 시트: 같은 항목에서 여러 학생에게 똑같이 들어 있는 문장 목록입니다." + (ex.Dups.Count > 0 ? " (" + ex.Dups.Count + "개)" : " (지금은 없음)"));
            sb.AppendLine("- '" + SheetGuide + "' 시트: 선생님용 설명입니다.");
            sb.AppendLine();
            sb.AppendLine("[할 일]");
            sb.AppendLine("'" + SheetMain + "' 시트의 모든 줄에 대해 '" + ColOrig + "'을 아래 규칙에 맞게 다듬어, 같은 줄의 '" + ColEdit + "' 칸에 써 주세요.");
            sb.AppendLine();
            sb.AppendLine("[다듬는 규칙]");
            int n = 1;
            sb.AppendLine(n++ + ". 초안에 적힌 활동·장점·성장 내용은 그대로 살리고, 초안에 없는 사실은 지어내지 마세요.");
            if (o.Dedup)
            {
                sb.AppendLine(n++ + ". 같은 항목 안에서 학생끼리 같거나 거의 같은 문장이 없도록, 학생마다 표현·문장 구조·낱말을 다르게 바꿔 주세요. '" + ColDup + "' 칸과 '" + SheetDup + "' 시트에 적힌 문장을 먼저 고치고, 다 고친 뒤 항목별로 모든 학생의 문장을 서로 비교해 비슷한 문장이 되풀이되지 않는지 다시 확인해 주세요.");
                sb.AppendLine(n++ + ". 한 학생의 여러 항목끼리도 같은 문장을 되풀이하지 마세요.");
            }
            string len = o.Length == 1 ? "최대 글자수의 85~100%가 되도록 초안의 내용을 조금 더 구체적으로 풀어 주세요(없는 사실은 더하지 말고)."
                : o.Length == 2 ? "지금보다 조금 짧고 간결하게 줄여 주세요."
                : "지금 글자수와 비슷한 길이를 유지해 주세요.";
            sb.AppendLine(n++ + ". 줄마다 '최대 글자수'(공백 포함)를 넘지 마세요. 나이스는 한글 1자를 3바이트로 셉니다. " + len);
            sb.AppendLine(n++ + ". 문장은 '~함.', '~임.', '~음.'처럼 명사형으로 끝내고, '학생은', '이 학생은' 같은 주어나 학생 이름은 쓰지 마세요.");
            if (o.Negative) sb.AppendLine(n++ + ". 부정적으로 읽힐 수 있는 표현은 성장 가능성과 노력 중심의 표현으로 바꿔 주세요.");
            if (o.Spelling) sb.AppendLine(n++ + ". 맞춤법과 띄어쓰기를 바로잡아 주세요.");
            sb.AppendLine(n++ + ". 나이스에 넣을 글이므로 따옴표, 괄호 안 영어, 특수문자(★ ※ ~ 등)는 쓰지 마세요.");
            sb.AppendLine(n++ + ". 학교생활기록부 기재요령에서 금지하는 내용(교외 수상, 사교육, 부모의 직업, 자격증 등)은 넣지 마세요.");
            var extra = (o.Extra ?? "").Trim();
            if (extra.Length > 0) sb.AppendLine(n++ + ". " + Regex.Replace(extra, @"\s*[\r\n]+\s*", " "));
            sb.AppendLine();
            sb.AppendLine("[돌려줄 파일] 선생님이 이 파일을 프로그램에 다시 넣습니다. 꼭 지켜 주세요.");
            n = 1;
            sb.AppendLine(n++ + ". 받은 파일과 같은 구조의 엑셀 파일(.xlsx)로 만들어 내려받을 수 있게 해 주세요. 시트 이름, 열 이름과 순서, 줄 순서를 바꾸지 마세요.");
            sb.AppendLine(n++ + ". '" + ColEdit + "' 열만 채우고 구분·항목·번호·" + ColCode + "·" + ColOrig + "은 그대로 두세요. 줄을 더하거나 지우지 마세요.");
            sb.AppendLine(n++ + ". 줄이 많아도 줄이거나 생략하지 말고 " + ex.Rows.Count + "줄을 모두 채워 주세요. 한 번에 어렵다면 나눠서 처리한 뒤 하나의 파일로 합쳐 주세요.");
            sb.AppendLine(n++ + ". 한 칸에는 그 학생의 문장만, 줄바꿈 없이 이어서 써 주세요.");
            sb.AppendLine(n++ + ". 파일 이름은 원래 이름 끝에 '_고침'을 붙여 주세요.");
            sb.AppendLine(n++ + ". 파일을 만들 수 없는 환경이라면, 설명 없이 '" + ColCode + " | 번호 | " + ColEdit + "' 세 열짜리 표 하나로만 답해 주세요.");
            return sb.ToString();
        }

        /* ======================= 돌려받은 파일 읽기 ======================= */

        public class Change
        {
            public Item Item;
            public Student S;
            public string Old, New;
            public bool Use = true;
        }

        public class ImportResult
        {
            public List<Change> Changes = new List<Change>();
            public string Sheet;
            public int Rows;        // 읽은 줄
            public int Same;        // 원래와 같음
            public int Blank;       // 고친 내용이 비어 있음
            public int InPlace;     // 원래 내용 칸을 고쳐 둔 것을 씀
            public int Unknown;     // 항목이나 번호를 찾지 못함
            public int Repeated;    // 같은 학생·항목이 또 나옴 (처음 것을 씀)
            public int Missing;     // 파일에 있는 항목인데 빠진 학생
            public string Error;
        }

        static string HeadNorm(string s) { return Regex.Replace((s ?? "").ToLowerInvariant(), @"[\s_\-·.()\[\]]", ""); }
        static string LabelNorm(string s) { return Regex.Replace(s ?? "", @"[\s·()\[\]\-/|,]", ""); }
        static string Flat(string s) { return Regex.Replace(s ?? "", @"\s+", " ").Trim(); }

        class Header { public int Row = -1, No = -1, Edit = -1, Orig = -1, Code = -1, Item = -1, Group = -1; }

        static Header FindHeader(List<string[]> rows)
        {
            for (int r = 0; r < rows.Count && r < 15; r++)
            {
                var h = new Header { Row = r };
                for (int c = 0; c < rows[r].Length; c++)
                {
                    var n = HeadNorm(rows[r][c]);
                    if (n.Length == 0) continue;
                    bool len = n.Contains("글자") || n.Contains("바이트");
                    if (h.No < 0 && (n == "번호" || n == "no" || n == "학생번호")) h.No = c;
                    else if (h.Code < 0 && n.Contains("코드")) h.Code = c;
                    else if (h.Edit < 0 && !len && (n.Contains("고친") || n.Contains("수정") || n.Contains("다듬은") || n.Contains("새문장") || n.Contains("새내용"))) h.Edit = c;
                    else if (h.Orig < 0 && !len && (n.Contains("원래") || n.Contains("초안") || n == "내용" || n == "문장")) h.Orig = c;
                    else if (h.Item < 0 && n == "항목") h.Item = c;
                    else if (h.Group < 0 && (n == "구분" || n == "영역")) h.Group = c;
                }
                if (h.No >= 0 && (h.Edit >= 0 || h.Orig >= 0)) return h;
            }
            return null;
        }

        static string Cell(string[] row, int c) { return c >= 0 && c < row.Length ? (row[c] ?? "").Trim() : ""; }

        /// 시트들에서 '번호'와 '고친 내용' 머리글이 있는 표를 찾아 바뀐 내용을 모음
        public static ImportResult Import(AppData data, List<KeyValuePair<string, List<string[]>>> sheets, bool clean)
        {
            var res = new ImportResult();
            KeyValuePair<string, List<string[]>> pick = default(KeyValuePair<string, List<string[]>>);
            Header h = null;
            foreach (var sh in sheets.OrderBy(s => s.Key == SheetMain ? 0 : 1))
            {
                var hh = FindHeader(sh.Value);
                if (hh == null) continue;
                if (h == null || (h.Edit < 0 && hh.Edit >= 0)) { h = hh; pick = sh; }
                if (h.Edit >= 0) break;
            }
            if (h == null) { res.Error = "'번호'와 '" + ColEdit + "' 열이 있는 표를 찾지 못했습니다."; return res; }
            res.Sheet = pick.Key;

            var items = Items.Build(data);
            var byKey = items.ToDictionary(i => i.Key);
            var byLabel = new Dictionary<string, Item>();
            foreach (var it in items)
                foreach (var l in new[] { ShortLabel(it), it.Label, Group(it) + ShortLabel(it) })
                    byLabel[LabelNorm(l)] = it;
            var byNo = data.SortedStudents().GroupBy(s => s.No).ToDictionary(g => g.Key, g => g.First());
            var seen = new HashSet<string>();
            var seenItems = new HashSet<string>();

            var rows = pick.Value;
            for (int r = h.Row + 1; r < rows.Count; r++)
            {
                var row = rows[r];
                if (row.All(x => string.IsNullOrWhiteSpace(x))) continue;
                string edit = Cell(row, h.Edit), orig = Cell(row, h.Orig);
                if (edit.Length == 0 && orig.Length == 0) continue;
                res.Rows++;

                Item it = null;
                var code = Cell(row, h.Code).Replace('/', '|');
                if (code.Length > 0) byKey.TryGetValue(code, out it);
                if (it == null)
                {
                    var lab = LabelNorm(Cell(row, h.Item));
                    if (lab.Length > 0 && !byLabel.TryGetValue(lab, out it)) byLabel.TryGetValue(LabelNorm(Cell(row, h.Group)) + lab, out it);
                }
                double d;
                var noText = Cell(row, h.No).Replace("번", "").Trim();
                Student s = null;
                if (double.TryParse(noText, NumberStyles.Float, CultureInfo.InvariantCulture, out d) && d == Math.Floor(d) && d >= 1 && d <= 999)
                    byNo.TryGetValue((int)d, out s);
                if (it == null || s == null) { res.Unknown++; continue; }
                if (!seen.Add(it.Key + "#" + s.Id)) { res.Repeated++; continue; }
                seenItems.Add(it.Key);

                var cur = data.Get(it.Key, s.Id) ?? "";
                string text = edit;
                if (text.Length == 0)
                {
                    // AI가 '원래 내용' 칸을 바로 고쳐 둔 경우
                    if (orig.Length > 0 && Flat(orig) != Flat(cur) && Flat(orig) != Flat(Mask(cur, s.Name))) { text = orig; res.InPlace++; }
                    else { res.Blank++; continue; }
                }
                text = clean ? TextTools.Clean(text, data.Settings.Replacements, true) : text.Trim();
                if (Flat(text) == Flat(cur)) { res.Same++; continue; }
                res.Changes.Add(new Change { Item = it, S = s, Old = cur, New = text });
            }
            foreach (var key in seenItems)
                foreach (var s in data.Students)
                    if ((data.Get(key, s.Id) ?? "").Trim().Length > 0 && !seen.Contains(key + "#" + s.Id)) res.Missing++;
            var order = items.Select((it, i) => new { it.Key, i }).ToDictionary(x => x.Key, x => x.i);
            res.Changes = res.Changes.OrderBy(x => order[x.Item.Key]).ThenBy(x => x.S.No).ToList();
            return res;
        }

        /// 적용하면 생길 결과에서 항목별로 아직 겹치는 문장 수
        public static int DupsAfter(AppData data, IEnumerable<Change> changes)
        {
            var map = changes.Where(c => c.Use).ToDictionary(c => c.Item.Key + "#" + c.S.Id, c => c.New);
            int n = 0;
            foreach (var key in changes.Select(c => c.Item.Key).Distinct())
            {
                var texts = data.Students.Select(s =>
                {
                    string t;
                    if (!map.TryGetValue(key + "#" + s.Id, out t)) t = data.Get(key, s.Id) ?? "";
                    return new KeyValuePair<int, string>(s.No, t);
                }).Where(x => x.Value.Trim().Length > 0);
                n += Duplicates(texts).Count;
            }
            return n;
        }

        /* ======================= 파일·붙여넣기 ======================= */

        public static List<KeyValuePair<string, List<string[]>>> ReadSheets(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".xlsx" || ext == ".xlsm") return XlsxReader.Read(path);
            if (ext == ".xls") throw new Exception("옛 엑셀 형식(.xls)은 읽지 못합니다. 엑셀에서 '다른 이름으로 저장' → .xlsx 로 저장해 주세요.");
            var text = ReadTextAuto(File.ReadAllBytes(path));
            var rows = ext == ".csv" ? ParseCsv(text) : ParseTable(text);
            return new List<KeyValuePair<string, List<string[]>>> { new KeyValuePair<string, List<string[]>>(Path.GetFileName(path), rows) };
        }

        /// 붙여넣은 표: 탭으로 나눈 표(엑셀·웹에서 복사)나 마크다운 표
        public static List<string[]> ParseTable(string text)
        {
            var rows = new List<string[]>();
            foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("```")) continue;
                string[] cells = l.Contains('\t') ? l.Split('\t') : l.Contains('|') ? l.Trim().Trim('|').Split('|') : new[] { l };
                cells = cells.Select(c => c.Trim()).ToArray();
                if (cells.All(c => Regex.IsMatch(c, @"^[:\-\s]*$"))) continue;   // 표 구분선
                rows.Add(cells);
            }
            return rows;
        }

        /// UTF-8이 아니면 한글 Windows 기본(CP949)으로
        public static string ReadTextAuto(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException)
            {
                try { return Encoding.GetEncoding(949).GetString(bytes); } catch { return Encoding.Default.GetString(bytes); }
            }
        }

        public static List<string[]> ParseCsv(string text)
        {
            var rows = new List<string[]>();
            var cur = new List<string>();
            var cell = new StringBuilder();
            bool q = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (q)
                {
                    if (c == '"') { if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; } else q = false; }
                    else cell.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { cur.Add(cell.ToString()); cell.Clear(); }
                else if (c == '\n' || c == '\r')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    cur.Add(cell.ToString()); cell.Clear();
                    rows.Add(cur.ToArray()); cur.Clear();
                }
                else cell.Append(c);
            }
            if (cell.Length > 0 || cur.Count > 0) { cur.Add(cell.ToString()); rows.Add(cur.ToArray()); }
            return rows;
        }
    }
}
