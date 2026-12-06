// AI 다듬기: 개인 AI(챗GPT, Claude, Gemini 등)에게 줄 프롬프트 만들기와 AI 답 읽기
// - 학생 이름은 보내지 않고 번호만 보냄. 문장 안의 이름은 ○○으로 가림(선택)
// - AI 답은 '번호 | 문장' 표(마크다운 표, 탭으로 나눈 표, '3번: 문장' 줄) 또는 엑셀(.xlsx)·CSV 파일로 받음
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Saenggibu
{
    public class AiOptions
    {
        public bool Dedup = true;       // 학생끼리 겹치는 문장 바꾸기
        public bool Negative = true;    // 부정 표현 다듬기
        public bool Spelling = true;    // 맞춤법·띄어쓰기
        public bool Mask = true;        // 문장 속 이름을 ○○으로
        public int Length;              // 0 지금과 비슷하게, 1 최대 글자수에 가깝게, 2 조금 줄이기
        public string Extra = "";
    }

    public static class AiPrompt
    {
        public const string MaskText = "○○";

        public class Draft { public Student S; public string Text; }

        /// 프롬프트에 넣을 학생: 이 항목에 내용이 있는 학생만, 번호 순
        public static List<Draft> Drafts(AppData data, Item item, bool mask)
        {
            var list = new List<Draft>();
            foreach (var s in data.SortedStudents())
            {
                var t = (data.Get(item.Key, s.Id) ?? "").Trim();
                if (t.Length == 0) continue;
                t = Regex.Replace(t, @"\s*[\r\n]+\s*", " ");
                list.Add(new Draft { S = s, Text = mask ? Mask(t, s.Name) : t });
            }
            return list;
        }

        /// 문장 속 학생 이름(성 포함, 이름만)을 ○○으로
        public static string Mask(string text, string name)
        {
            name = (name ?? "").Trim();
            if (name.Length < 2) return text;
            text = text.Replace(name, MaskText);
            if (name.Length >= 3) text = text.Replace(name.Substring(1), MaskText);
            return text;
        }

        /// 두 명 이상에게 똑같이 들어 있는 문장과 그 학생 번호
        public static List<KeyValuePair<string, List<int>>> Duplicates(IEnumerable<Draft> drafts)
        {
            var use = new Dictionary<string, List<int>>();
            foreach (var d in drafts)
                foreach (var sen in TextTools.Sentences(d.Text).Distinct())
                {
                    if (sen.Length < 8) continue;   // '성실함.' 같은 아주 짧은 문장은 빼고
                    List<int> l;
                    if (!use.TryGetValue(sen, out l)) { l = new List<int>(); use[sen] = l; }
                    l.Add(d.S.No);
                }
            return use.Where(x => x.Value.Count >= 2).OrderByDescending(x => x.Value.Count).ThenBy(x => x.Value[0]).ToList();
        }

        static string AreaName(Item item)
        {
            switch (item.Area)
            {
                case "교과": return "교과학습발달상황의 세부능력 및 특기사항(" + item.Subject + ")";
                case "종합": return "행동특성 및 종합의견";
                default: return "창의적 체험활동 " + item.Area + "활동 특기사항";
            }
        }

        public static string Build(AppData data, Item item, int limit, AiOptions o, out int students, out int dups)
        {
            var drafts = Drafts(data, item, o.Mask);
            var dupList = Duplicates(drafts);
            students = drafts.Count;
            dups = dupList.Count;
            var sb = new StringBuilder();
            sb.AppendLine("당신은 초등학교 선생님이 학교생활기록부 문장을 다듬도록 돕는 도우미입니다.");
            sb.AppendLine("아래는 " + data.Info.Grade + "학년 학생들의 '" + AreaName(item) + "' 초안입니다." + (item.Area == "교과" && item.Term > 0 ? " (" + item.Term + "학기)" : ""));
            sb.AppendLine("학생 이름은 빼고 번호만 적었습니다." + (o.Mask ? " 문장 안의 이름은 " + MaskText + "으로 가렸습니다." : ""));
            sb.AppendLine();
            sb.AppendLine("[다듬는 규칙]");
            int n = 1;
            sb.AppendLine(n++ + ". 학생마다 초안에 적힌 활동·장점·성장 내용은 그대로 살리고, 초안에 없는 사실은 지어내지 마세요.");
            if (o.Dedup)
                sb.AppendLine(n++ + ". 여러 학생에게 같거나 거의 같은 문장이 있으면, 학생마다 표현·문장 구조·낱말을 다르게 바꿔 학생끼리 내용이 겹치지 않게 해 주세요." + (dups > 0 ? " 특히 아래 [학생끼리 겹치는 문장]을 먼저 고쳐 주세요." : ""));
            string len = o.Length == 1 ? "최대 글자수에 가깝게(" + (int)(limit * 0.85) + "~" + limit + "자) 내용을 조금 더 구체적으로 늘려 주세요."
                : o.Length == 2 ? "지금보다 조금 짧고 간결하게 줄여 주세요."
                : "지금 글자수와 비슷한 길이를 유지해 주세요.";
            sb.AppendLine(n++ + ". 한 학생당 공백을 포함해 " + limit + "자를 넘지 않게 해 주세요(나이스 기준 한글 1자 3바이트, 최대 " + (limit * 3) + "바이트). " + len);
            sb.AppendLine(n++ + ". 문장은 '~함.', '~임.', '~음.'처럼 명사형으로 끝내고, '학생은', '이 학생은' 같은 주어나 학생 이름은 쓰지 마세요.");
            if (o.Negative) sb.AppendLine(n++ + ". 부정적으로 읽힐 수 있는 표현은 성장 가능성과 노력 중심의 표현으로 바꿔 주세요.");
            if (o.Spelling) sb.AppendLine(n++ + ". 맞춤법과 띄어쓰기를 바로잡아 주세요.");
            sb.AppendLine(n++ + ". 나이스에 넣을 글이므로 따옴표, 괄호 안 영어, 특수문자(★ ※ ~ 등), 줄바꿈은 쓰지 마세요.");
            sb.AppendLine(n++ + ". 학교생활기록부 기재요령에서 금지하는 내용(교외 수상, 사교육, 부모의 직업, 자격증 등)은 넣지 마세요.");
            var extra = (o.Extra ?? "").Trim();
            if (extra.Length > 0) sb.AppendLine(n++ + ". " + Regex.Replace(extra, @"\s*[\r\n]+\s*", " "));
            sb.AppendLine();
            sb.AppendLine("[결과 형식] 선생님이 프로그램에 다시 넣을 수 있도록 꼭 지켜 주세요.");
            sb.AppendLine("1. 머리말이나 설명 없이 '번호'와 '문장' 두 열짜리 표 하나만 답해 주세요.");
            sb.AppendLine("2. 첫 줄은 머리글(번호 | 문장)이고, 그 아래에 한 학생을 한 줄로 적어 주세요. 문장 중간에서 줄을 바꾸지 마세요.");
            sb.AppendLine("3. 번호는 아래 초안의 번호를 그대로 쓰고, 초안의 학생 " + students + "명을 빠짐없이 같은 순서로 넣어 주세요.");
            sb.AppendLine("4. 파일을 만들 수 있다면 같은 표를 엑셀 파일(.xlsx, A열 번호, B열 문장, 첫 줄은 머리글)로도 만들어 내려받을 수 있게 해 주세요.");
            if (dups > 0)
            {
                sb.AppendLine();
                sb.AppendLine("[학생끼리 겹치는 문장] 아래 문장은 여러 학생에게 똑같이 들어 있습니다. 학생마다 다르게 바꿔 주세요.");
                foreach (var kv in dupList.Take(30))
                    sb.AppendLine("- " + string.Join(", ", kv.Value) + "번: " + kv.Key);
                if (dupList.Count > 30) sb.AppendLine("- 그 밖에 " + (dupList.Count - 30) + "개");
            }
            sb.AppendLine();
            sb.AppendLine("[초안] (번호 | 문장)");
            sb.AppendLine("번호 | 문장");
            foreach (var d in drafts) sb.AppendLine(d.S.No + " | " + d.Text);
            return sb.ToString();
        }

        /* ======================= AI 답 읽기 ======================= */

        public class Parsed
        {
            public Dictionary<int, string> Rows = new Dictionary<int, string>();
            public int Skipped;        // 번호를 읽지 못한 내용 줄
            public int Repeated;       // 같은 번호가 또 나온 줄 (처음 것을 씀)
        }

        static readonly Regex NumLine = new Regex(@"^\s*(\d{1,3})\s*(?:번)?\s*[.:,)\]\-–]?\s+(.+)$");

        /// 붙여넣은 글: 마크다운 표, 탭으로 나눈 표, '3번: 문장' 줄을 모두 읽음
        public static Parsed ParseText(string text)
        {
            var rows = new List<string[]>();
            foreach (var raw in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("```")) continue;
                if (l.Contains('\t')) rows.Add(l.Split('\t'));
                else if (l.Contains('|')) rows.Add(l.Trim('|').Split('|'));
                else
                {
                    var m = NumLine.Match(l);
                    rows.Add(m.Success ? new[] { m.Groups[1].Value, m.Groups[2].Value } : new[] { l });
                }
            }
            return FromCells(rows);
        }

        /// 표의 각 줄: 첫 칸이 번호, 가장 긴 칸이 문장. 머리글·구분선은 건너뜀
        public static Parsed FromCells(IEnumerable<string[]> rows)
        {
            var p = new Parsed();
            foreach (var r in rows)
            {
                var cells = r.Select(c => (c ?? "").Trim().Trim('"').Trim()).ToList();
                while (cells.Count > 0 && cells[0].Length == 0) cells.RemoveAt(0);
                if (cells.Count == 0) continue;
                var first = cells[0].Replace("번", "").Trim();
                double d;
                if (!double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || d < 1 || d > 999 || d != Math.Floor(d))
                {
                    // 머리글(번호, 문장)이나 표 구분선(---)은 조용히 건너뜀
                    bool header = cells.Any(c => c == "번호" || c == "문장" || c == "No" || c.ToLowerInvariant() == "no.");
                    bool sep = cells.All(c => Regex.IsMatch(c, @"^[:\-\s]*$"));
                    if (!header && !sep && cells.Count > 0 && cells.Sum(c => c.Length) >= 10) p.Skipped++;
                    continue;
                }
                string text = cells.Skip(1).OrderByDescending(c => c.Length).FirstOrDefault() ?? "";
                if (text.Length == 0) { p.Skipped++; continue; }
                int no = (int)d;
                if (p.Rows.ContainsKey(no)) { p.Repeated++; continue; }
                p.Rows[no] = text;
            }
            return p;
        }

        /// 엑셀(.xlsx)·CSV·탭 나눈 글·텍스트 파일 읽기
        public static Parsed ReadFile(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".xlsx" || ext == ".xlsm") return FromCells(ReadXlsx(path));
            if (ext == ".xls") throw new Exception("옛 엑셀 형식(.xls)은 읽지 못합니다. 엑셀에서 '다른 이름으로 저장' → .xlsx 로 저장해 주세요.");
            var text = ReadTextAuto(File.ReadAllBytes(path));
            if (ext == ".csv") return FromCells(ParseCsv(text));
            return ParseText(text);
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

        /// .xlsx 첫 번째 시트의 모든 줄 (엑셀 없이 직접 읽음)
        public static List<string[]> ReadXlsx(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var shared = new List<string>();
                var ss = zip.GetEntry("xl/sharedStrings.xml");
                if (ss != null)
                    foreach (XmlNode si in Load(ss).SelectNodes("//*[local-name()='si']"))
                        shared.Add(TextOf(si));

                var sheet = FirstSheet(zip);
                if (sheet == null) throw new Exception("엑셀 파일에서 시트를 찾지 못했습니다.");
                var rows = new List<string[]>();
                foreach (XmlNode row in Load(sheet).SelectNodes("//*[local-name()='sheetData']/*[local-name()='row']"))
                {
                    var cells = new List<string>();
                    int next = 0;
                    foreach (XmlNode c in row.SelectNodes("*[local-name()='c']"))
                    {
                        int col = next;
                        var r = c.Attributes["r"];
                        if (r != null) col = ColIndex(r.Value);
                        while (cells.Count < col) cells.Add("");
                        var t = c.Attributes["t"] != null ? c.Attributes["t"].Value : "";
                        var v = c.SelectSingleNode("*[local-name()='v']");
                        string val;
                        if (t == "s") { int k; val = v != null && int.TryParse(v.InnerText, out k) && k >= 0 && k < shared.Count ? shared[k] : ""; }
                        else if (t == "inlineStr") { var isn = c.SelectSingleNode("*[local-name()='is']"); val = isn != null ? TextOf(isn) : ""; }
                        else val = v != null ? v.InnerText : "";
                        if (cells.Count == col) cells.Add(val); else cells[col] = val;
                        next = col + 1;
                    }
                    rows.Add(cells.ToArray());
                }
                return rows;
            }
        }

        static XmlDocument Load(ZipArchiveEntry e)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var s = e.Open()) doc.Load(s);
            return doc;
        }

        static string TextOf(XmlNode n)
        {
            // 서식이 섞인 글(r/t)도 이어 붙임. 발음(rPh)은 뺌
            var sb = new StringBuilder();
            foreach (XmlNode t in n.SelectNodes(".//*[local-name()='t'][not(ancestor::*[local-name()='rPh'])]")) sb.Append(t.InnerText);
            return sb.ToString();
        }

        static int ColIndex(string cellRef)
        {
            int col = 0;
            foreach (char ch in cellRef)
            {
                if (ch >= 'A' && ch <= 'Z') col = col * 26 + (ch - 'A' + 1);
                else if (ch >= 'a' && ch <= 'z') col = col * 26 + (ch - 'a' + 1);
                else break;
            }
            return Math.Max(0, col - 1);
        }

        static ZipArchiveEntry FirstSheet(ZipArchive zip)
        {
            try
            {
                var wb = zip.GetEntry("xl/workbook.xml");
                var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
                if (wb != null && rels != null)
                {
                    var first = Load(wb).SelectSingleNode("//*[local-name()='sheets']/*[local-name()='sheet']");
                    string rid = null;
                    if (first != null)
                        foreach (XmlAttribute a in first.Attributes) if (a.LocalName == "id") rid = a.Value;
                    if (rid != null)
                        foreach (XmlNode rel in Load(rels).SelectNodes("//*[local-name()='Relationship']"))
                            if (rel.Attributes["Id"] != null && rel.Attributes["Id"].Value == rid)
                            {
                                var target = rel.Attributes["Target"].Value.TrimStart('/');
                                var e = zip.GetEntry(target.StartsWith("xl/") ? target : "xl/" + target);
                                if (e != null) return e;
                            }
                }
            }
            catch { }
            return zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/") && e.FullName.EndsWith(".xml"))
                .OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName).FirstOrDefault();
        }
    }
}
