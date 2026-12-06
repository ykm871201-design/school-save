// 엑셀(.xlsx) 쓰기·읽기: 외부 라이브러리 없이 ZIP + XML로 직접 만듦
// - 쓰기: 글꼴·채우기·테두리·맞춤, 열 너비, 줄 높이, 틀 고정, 자동 필터, 조건부 서식, 수식, 인쇄 제목
// - 읽기: 모든 시트(공유 문자열, 바로 쓴 글, 서식 섞인 글, 수식의 저장된 값)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;

namespace Saenggibu
{
    public class XCell
    {
        public string Text;
        public double? Num;
        public string Formula;
        public int Style;
    }

    public class XSheet
    {
        public string Name;
        public List<double> Widths = new List<double>();
        public List<List<XCell>> Rows = new List<List<XCell>>();
        public List<double> Heights = new List<double>();   // 0이면 엑셀이 정함
        public int FreezeRows, FreezeCols;
        public bool AutoFilter, RepeatHeader, Landscape;
        public string TabColor;      // "3182F6"
        public string ActiveCell = "A1";
        public List<string[]> Conditions = new List<string[]>();   // { 범위, 수식, dxf 번호 }

        public List<XCell> Add(double height, params XCell[] cells)
        {
            var r = cells.ToList();
            Rows.Add(r);
            Heights.Add(height);
            return r;
        }

        public int ColCount { get { return Rows.Count == 0 ? Widths.Count : Math.Max(Widths.Count, Rows.Max(r => r.Count)); } }
    }

    public class XlsxWriter
    {
        public List<XSheet> Sheets = new List<XSheet>();
        public string Title = "", Creator = "";
        public int Active;      // 열었을 때 보이는 시트
        public const string FontName = "맑은 고딕";

        readonly List<string> fonts = new List<string>(), fills = new List<string>(), borders = new List<string>(), xfs = new List<string>(), dxfs = new List<string>();

        public XlsxWriter()
        {
            Font(false, 10, "191F28");
            fills.Add("<fill><patternFill patternType=\"none\"/></fill>");
            fills.Add("<fill><patternFill patternType=\"gray125\"/></fill>");
            borders.Add("<border><left/><right/><top/><bottom/><diagonal/></border>");
            xfs.Add("<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>");
        }

        static int Reg(List<string> list, string xml)
        {
            int i = list.IndexOf(xml);
            if (i >= 0) return i;
            list.Add(xml);
            return list.Count - 1;
        }

        static string Rgb(string hex) { return "FF" + hex.TrimStart('#').ToUpperInvariant(); }

        public int Font(bool bold, double size, string color)
        {
            return Reg(fonts, "<font>" + (bold ? "<b/>" : "") + "<sz val=\"" + Num(size) + "\"/><color rgb=\"" + Rgb(color) + "\"/><name val=\"" + FontName + "\"/><family val=\"3\"/><charset val=\"129\"/></font>");
        }

        public int Fill(string color)
        {
            if (string.IsNullOrEmpty(color)) return 0;
            return Reg(fills, "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"" + Rgb(color) + "\"/><bgColor indexed=\"64\"/></patternFill></fill>");
        }

        /// 얇은 테두리. top을 주면 위 선만 다른 색·굵기(묶음 구분선)
        public int Border(string color, string top = null, string topStyle = "thin")
        {
            if (string.IsNullOrEmpty(color)) return 0;
            string side = "style=\"thin\"><color rgb=\"" + Rgb(color) + "\"/>";
            string t = top == null ? "<top " + side + "</top>" : "<top style=\"" + topStyle + "\"><color rgb=\"" + Rgb(top) + "\"/></top>";
            return Reg(borders, "<border><left " + side + "</left><right " + side + "</right>" + t + "<bottom " + side + "</bottom><diagonal/></border>");
        }

        /// 셀 서식: h = left/center/right, v = top/center
        public int Style(int font, int fill, int border, string h = "left", string v = "top", bool wrap = false, int indent = 0)
        {
            return Reg(xfs, "<xf numFmtId=\"0\" fontId=\"" + font + "\" fillId=\"" + fill + "\" borderId=\"" + border + "\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\">"
                + "<alignment horizontal=\"" + h + "\" vertical=\"" + v + "\"" + (wrap ? " wrapText=\"1\"" : "") + (indent > 0 ? " indent=\"" + indent + "\"" : "") + "/></xf>");
        }

        /// 조건부 서식용 (글자색, 바탕색)
        public int Dxf(string color, string fill, bool bold)
        {
            return Reg(dxfs, "<dxf><font>" + (bold ? "<b/>" : "") + "<color rgb=\"" + Rgb(color) + "\"/></font>"
                + (fill == null ? "" : "<fill><patternFill patternType=\"solid\"><bgColor rgb=\"" + Rgb(fill) + "\"/></patternFill></fill>") + "</dxf>");
        }

        public static XCell T(string text, int style) { return new XCell { Text = text ?? "", Style = style }; }
        public static XCell N(double n, int style) { return new XCell { Num = n, Style = style }; }
        public static XCell F(string formula, int style) { return new XCell { Formula = formula, Style = style }; }

        public static string Col(int i)
        {
            string s = "";
            for (i++; i > 0; i = (i - 1) / 26) s = (char)('A' + (i - 1) % 26) + s;
            return s;
        }

        static string Num(double d) { return d.ToString("0.##", CultureInfo.InvariantCulture); }

        /// 줄 높이(pt) 어림: 열 너비(글자 수 단위)에 한글은 약 1.8칸
        public static double FitHeight(string text, double width, double line = 15, double pad = 5)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            double room = Math.Max(4, width - 1.6);
            int lines = 0;
            foreach (var para in text.Replace("\r\n", "\n").Split('\n'))
            {
                double u = 0;
                foreach (char c in para) u += c < 0x80 ? (c == ' ' ? 0.6 : 1.0) : c >= 0x2000 && c < 0x2400 ? 1.0 : 1.82;
                lines += Math.Max(1, (int)Math.Ceiling(u / room));
            }
            return lines <= 1 ? 0 : Math.Ceiling(lines * line + pad);
        }

        static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    case '\r': break;
                    default:
                        if (c == '\n' || c == '\t' || (c >= 0x20 && c != 0xFFFE && c != 0xFFFF)) sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        static string SheetRef(string name) { return "'" + name.Replace("'", "''") + "'"; }

        public void Save(string path)
        {
            var shared = new List<string>();
            var sharedIdx = new Dictionary<string, int>();
            var sheetXml = Sheets.Select(s => SheetXml(s, shared, sharedIdx)).ToList();

            var tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Action<string, string> put = (name, body) =>
                {
                    using (var w = new StreamWriter(zip.CreateEntry(name, CompressionLevel.Optimal).Open(), new UTF8Encoding(false)))
                        w.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\r\n" + body);
                };
                const string M = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
                const string P = "http://schemas.openxmlformats.org/package/2006/relationships";

                var ct = new StringBuilder("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
                ct.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>");
                ct.Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>");
                ct.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
                for (int i = 0; i < Sheets.Count; i++)
                    ct.Append("<Override PartName=\"/xl/worksheets/sheet" + (i + 1) + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                ct.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
                ct.Append("<Override PartName=\"/xl/sharedStrings.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sharedStrings+xml\"/>");
                ct.Append("<Override PartName=\"/docProps/core.xml\" ContentType=\"application/vnd.openxmlformats-package.core-properties+xml\"/>");
                ct.Append("<Override PartName=\"/docProps/app.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.extended-properties+xml\"/>");
                ct.Append("</Types>");
                put("[Content_Types].xml", ct.ToString());

                put("_rels/.rels", "<Relationships xmlns=\"" + P + "\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
                    + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/package/2006/relationships/metadata/core-properties\" Target=\"docProps/core.xml\"/>"
                    + "<Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/extended-properties\" Target=\"docProps/app.xml\"/>"
                    + "</Relationships>");

                string now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                put("docProps/core.xml", "<cp:coreProperties xmlns:cp=\"http://schemas.openxmlformats.org/package/2006/metadata/core-properties\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:dcterms=\"http://purl.org/dc/terms/\" xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\">"
                    + "<dc:title>" + Esc(Title) + "</dc:title><dc:creator>" + Esc(Creator) + "</dc:creator>"
                    + "<dcterms:created xsi:type=\"dcterms:W3CDTF\">" + now + "</dcterms:created><dcterms:modified xsi:type=\"dcterms:W3CDTF\">" + now + "</dcterms:modified>"
                    + "</cp:coreProperties>");
                put("docProps/app.xml", "<Properties xmlns=\"http://schemas.openxmlformats.org/officeDocument/2006/extended-properties\"><Application>" + Esc(Creator) + "</Application></Properties>");

                int active = Math.Max(0, Math.Min(Active, Sheets.Count - 1));
                var wb = new StringBuilder("<workbook xmlns=\"" + M + "\" xmlns:r=\"" + R + "\">");
                wb.Append("<bookViews><workbookView xWindow=\"0\" yWindow=\"0\" windowWidth=\"28800\" windowHeight=\"15000\" activeTab=\"" + active + "\"/></bookViews><sheets>");
                for (int i = 0; i < Sheets.Count; i++)
                    wb.Append("<sheet name=\"" + Esc(Sheets[i].Name) + "\" sheetId=\"" + (i + 1) + "\" r:id=\"rId" + (i + 1) + "\"/>");
                wb.Append("</sheets>");
                var names = new StringBuilder();
                for (int i = 0; i < Sheets.Count; i++)
                {
                    var s = Sheets[i];
                    if (s.AutoFilter && s.Rows.Count > 0)
                        names.Append("<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"" + i + "\" hidden=\"1\">" + Esc(SheetRef(s.Name)) + "!$A$1:$" + Col(s.ColCount - 1) + "$" + s.Rows.Count + "</definedName>");
                }
                for (int i = 0; i < Sheets.Count; i++)
                    if (Sheets[i].RepeatHeader)
                        names.Append("<definedName name=\"_xlnm.Print_Titles\" localSheetId=\"" + i + "\">" + Esc(SheetRef(Sheets[i].Name)) + "!$1:$1</definedName>");
                if (names.Length > 0) wb.Append("<definedNames>" + names + "</definedNames>");
                wb.Append("<calcPr calcId=\"191029\" fullCalcOnLoad=\"1\"/></workbook>");
                put("xl/workbook.xml", wb.ToString());

                var rels = new StringBuilder("<Relationships xmlns=\"" + P + "\">");
                for (int i = 0; i < Sheets.Count; i++)
                    rels.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>");
                int n = Sheets.Count;
                rels.Append("<Relationship Id=\"rId" + (n + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
                rels.Append("<Relationship Id=\"rId" + (n + 2) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/sharedStrings\" Target=\"sharedStrings.xml\"/>");
                rels.Append("</Relationships>");
                put("xl/_rels/workbook.xml.rels", rels.ToString());

                var st = new StringBuilder("<styleSheet xmlns=\"" + M + "\">");
                st.Append("<fonts count=\"" + fonts.Count + "\">" + string.Concat(fonts) + "</fonts>");
                st.Append("<fills count=\"" + fills.Count + "\">" + string.Concat(fills) + "</fills>");
                st.Append("<borders count=\"" + borders.Count + "\">" + string.Concat(borders) + "</borders>");
                st.Append("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
                st.Append("<cellXfs count=\"" + xfs.Count + "\">" + string.Concat(xfs) + "</cellXfs>");
                st.Append("<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>");
                st.Append("<dxfs count=\"" + dxfs.Count + "\">" + string.Concat(dxfs) + "</dxfs>");
                st.Append("</styleSheet>");
                put("xl/styles.xml", st.ToString());

                for (int i = 0; i < Sheets.Count; i++) put("xl/worksheets/sheet" + (i + 1) + ".xml", sheetXml[i]);

                var ss = new StringBuilder("<sst xmlns=\"" + M + "\" count=\"" + shared.Count + "\" uniqueCount=\"" + shared.Count + "\">");
                foreach (var s in shared)
                    ss.Append("<si><t" + (s.Length > 0 && (char.IsWhiteSpace(s[0]) || char.IsWhiteSpace(s[s.Length - 1]) || s.Contains("\n")) ? " xml:space=\"preserve\"" : "") + ">" + Esc(s) + "</t></si>");
                ss.Append("</sst>");
                put("xl/sharedStrings.xml", ss.ToString());
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        string SheetXml(XSheet s, List<string> shared, Dictionary<string, int> sharedIdx)
        {
            int cols = Math.Max(1, s.ColCount);
            string last = Col(cols - 1) + Math.Max(1, s.Rows.Count);
            var x = new StringBuilder("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">");
            x.Append("<sheetPr>" + (s.TabColor != null ? "<tabColor rgb=\"" + Rgb(s.TabColor) + "\"/>" : "") + "<pageSetUpPr fitToPage=\"1\"/></sheetPr>");
            x.Append("<dimension ref=\"A1:" + last + "\"/>");
            bool selected = Sheets.IndexOf(s) == Active;
            x.Append("<sheetViews><sheetView workbookViewId=\"0\"" + (selected ? " tabSelected=\"1\"" : "") + " zoomScale=\"100\">");
            if (s.FreezeRows > 0 || s.FreezeCols > 0)
            {
                string tl = Col(s.FreezeCols) + (s.FreezeRows + 1);
                string pane = s.FreezeRows > 0 && s.FreezeCols > 0 ? "bottomRight" : s.FreezeRows > 0 ? "bottomLeft" : "topRight";
                x.Append("<pane" + (s.FreezeCols > 0 ? " xSplit=\"" + s.FreezeCols + "\"" : "") + (s.FreezeRows > 0 ? " ySplit=\"" + s.FreezeRows + "\"" : "")
                    + " topLeftCell=\"" + tl + "\" activePane=\"" + pane + "\" state=\"frozen\"/>");
                x.Append("<selection pane=\"" + pane + "\" activeCell=\"" + s.ActiveCell + "\" sqref=\"" + s.ActiveCell + "\"/>");
            }
            else x.Append("<selection activeCell=\"" + s.ActiveCell + "\" sqref=\"" + s.ActiveCell + "\"/>");
            x.Append("</sheetView></sheetViews>");
            x.Append("<sheetFormatPr defaultRowHeight=\"16.5\"/>");
            if (s.Widths.Count > 0)
            {
                x.Append("<cols>");
                for (int i = 0; i < s.Widths.Count; i++)
                    x.Append("<col min=\"" + (i + 1) + "\" max=\"" + (i + 1) + "\" width=\"" + Num(s.Widths[i]) + "\" customWidth=\"1\"/>");
                x.Append("</cols>");
            }
            x.Append("<sheetData>");
            for (int r = 0; r < s.Rows.Count; r++)
            {
                double h = Math.Min(409, r < s.Heights.Count ? s.Heights[r] : 0);   // 엑셀 줄 높이 상한 409pt
                x.Append("<row r=\"" + (r + 1) + "\"" + (h > 0 ? " ht=\"" + Num(h) + "\" customHeight=\"1\"" : "") + ">");
                var row = s.Rows[r];
                for (int c = 0; c < row.Count; c++)
                {
                    var cell = row[c];
                    if (cell == null) continue;
                    string a = " r=\"" + Col(c) + (r + 1) + "\"" + (cell.Style > 0 ? " s=\"" + cell.Style + "\"" : "");
                    if (cell.Formula != null) x.Append("<c" + a + "><f>" + Esc(cell.Formula) + "</f></c>");
                    else if (cell.Num.HasValue) x.Append("<c" + a + "><v>" + cell.Num.Value.ToString("R", CultureInfo.InvariantCulture) + "</v></c>");
                    else if (string.IsNullOrEmpty(cell.Text)) x.Append("<c" + a + "/>");
                    else
                    {
                        int k;
                        if (!sharedIdx.TryGetValue(cell.Text, out k)) { k = shared.Count; shared.Add(cell.Text); sharedIdx[cell.Text] = k; }
                        x.Append("<c" + a + " t=\"s\"><v>" + k + "</v></c>");
                    }
                }
                x.Append("</row>");
            }
            x.Append("</sheetData>");
            if (s.AutoFilter && s.Rows.Count > 0) x.Append("<autoFilter ref=\"A1:" + last + "\"/>");
            int prio = 1;
            foreach (var cf in s.Conditions)
                x.Append("<conditionalFormatting sqref=\"" + cf[0] + "\"><cfRule type=\"expression\" dxfId=\"" + cf[2] + "\" priority=\"" + (prio++) + "\"><formula>" + Esc(cf[1]) + "</formula></cfRule></conditionalFormatting>");
            x.Append("<pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/>");
            x.Append("<pageSetup paperSize=\"9\" orientation=\"" + (s.Landscape ? "landscape" : "portrait") + "\" fitToWidth=\"1\" fitToHeight=\"0\"/>");
            x.Append("</worksheet>");
            return x.ToString();
        }
    }

    public static class XlsxReader
    {
        /// 모든 시트를 순서대로: (시트 이름, 줄 목록)
        public static List<KeyValuePair<string, List<string[]>>> Read(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                var shared = new List<string>();
                var ss = zip.GetEntry("xl/sharedStrings.xml");
                if (ss != null)
                    foreach (XmlNode si in Load(ss).SelectNodes("//*[local-name()='si']"))
                        shared.Add(TextOf(si));

                var result = new List<KeyValuePair<string, List<string[]>>>();
                foreach (var sh in SheetEntries(zip))
                    result.Add(new KeyValuePair<string, List<string[]>>(sh.Key, ReadSheet(sh.Value, shared)));
                if (result.Count == 0) throw new Exception("엑셀 파일에서 시트를 찾지 못했습니다.");
                return result;
            }
        }

        static List<string[]> ReadSheet(ZipArchiveEntry sheet, List<string> shared)
        {
            var rows = new List<string[]>();
            int expect = 1;
            foreach (XmlNode row in Load(sheet).SelectNodes("//*[local-name()='sheetData']/*[local-name()='row']"))
            {
                // 빈 줄을 건너뛴 파일도 줄 번호를 맞춤
                int rn;
                var ra = row.Attributes["r"];
                if (ra != null && int.TryParse(ra.Value, out rn))
                {
                    while (expect < rn && rows.Count < 100000) { rows.Add(new string[0]); expect++; }
                }
                expect++;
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

        /// 통합 문서에 적힌 순서대로 시트 (이름, 파일)
        static List<KeyValuePair<string, ZipArchiveEntry>> SheetEntries(ZipArchive zip)
        {
            var list = new List<KeyValuePair<string, ZipArchiveEntry>>();
            try
            {
                var wb = zip.GetEntry("xl/workbook.xml");
                var rels = zip.GetEntry("xl/_rels/workbook.xml.rels");
                if (wb != null && rels != null)
                {
                    var targets = new Dictionary<string, string>();
                    foreach (XmlNode rel in Load(rels).SelectNodes("//*[local-name()='Relationship']"))
                        if (rel.Attributes["Id"] != null && rel.Attributes["Target"] != null)
                            targets[rel.Attributes["Id"].Value] = rel.Attributes["Target"].Value;
                    foreach (XmlNode sh in Load(wb).SelectNodes("//*[local-name()='sheets']/*[local-name()='sheet']"))
                    {
                        string rid = null, name = sh.Attributes["name"] != null ? sh.Attributes["name"].Value : "";
                        foreach (XmlAttribute a in sh.Attributes) if (a.LocalName == "id") rid = a.Value;
                        string target;
                        if (rid == null || !targets.TryGetValue(rid, out target)) continue;
                        target = target.TrimStart('/');
                        var e = zip.GetEntry(target.StartsWith("xl/") ? target : "xl/" + target);
                        if (e != null) list.Add(new KeyValuePair<string, ZipArchiveEntry>(name, e));
                    }
                }
            }
            catch { list.Clear(); }
            if (list.Count == 0)
                foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith("xl/worksheets/") && e.FullName.EndsWith(".xml"))
                    .OrderBy(e => e.FullName.Length).ThenBy(e => e.FullName))
                    list.Add(new KeyValuePair<string, ZipArchiveEntry>(Path.GetFileNameWithoutExtension(e.FullName), e));
            return list;
        }
    }
}
