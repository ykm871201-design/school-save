// 자체 시험: SaenggibuHelper.exe /selftest [/out=결과파일]
// 실제 자료는 건드리지 않습니다. 가짜 "나이스" 창을 띄워 자동 옮기기와 단축키 옮기기를 확인합니다.
// (시험 중 마우스 커서가 시험 창으로 움직여 한 번 클릭합니다)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Saenggibu
{
    static class SelfTest
    {
        static readonly StringBuilder log = new StringBuilder();
        static int fails;

        static void Check(string name, bool ok, string detail = "")
        {
            if (!ok) fails++;
            log.AppendLine((ok ? "[통과] " : "[실패] ") + name + (detail.Length > 0 ? "  " + detail : ""));
        }

        public static int Run(string[] args)
        {
            string outFile = Path.Combine(Path.GetTempPath(), "saenggibu_selftest.txt");
            foreach (var a in args) if (a.StartsWith("/out=", StringComparison.OrdinalIgnoreCase)) outFile = a.Substring(5).Trim('"');
            bool uiOnly = args.Any(a => a.Equals("/nouitest", StringComparison.OrdinalIgnoreCase));

            try { Units(); } catch (Exception ex) { Check("단위 시험 예외", false, ex.ToString()); }
            if (args.Any(a => a.Equals("/net", StringComparison.OrdinalIgnoreCase)))
            {
                // 인터넷으로 GitHub 최신 릴리즈 확인. 비공개 저장소라 '찾지 못함'이어도 접속(TLS)은 된 것으로 봄
                try
                {
                    var r = Updater.Fetch();
                    Check("GitHub 최신 릴리즈 확인", r.Ver != null && r.AssetUrl != null, r.Tag + " " + r.AssetName);
                }
                catch (Exception ex)
                {
                    bool reached = ex.Message.StartsWith("업데이트 정보를 찾지 못했습니다");
                    Check("GitHub 접속", reached, ex.Message.Replace("\r\n", " "));
                }
            }
            // 화면 캡처: /shots=폴더 (시험용 자료 폴더 /data= 를 줄 때만. 가짜 학생으로 화면만 그려 보고 저장하지 않음)
            string shots = null;
            foreach (var a in args) if (a.StartsWith("/shots=", StringComparison.OrdinalIgnoreCase)) shots = a.Substring(7).Trim('"');
            if (shots != null && Storage.DirOverride != null)
            {
                try { Shots(shots); } catch (Exception ex) { Check("화면 캡처 예외", false, ex.ToString()); }
            }
            if (!uiOnly)
            {
                try { Automation(); } catch (Exception ex) { Check("옮기기 시험 예외", false, ex.ToString()); }
            }
            log.AppendLine(fails == 0 ? "== 모두 통과 ==" : "== 실패 " + fails + "건 ==");
            File.WriteAllText(outFile, log.ToString(), new UTF8Encoding(true));
            return fails == 0 ? 0 : 1;
        }

        static void Units()
        {
            Check("나이스 바이트(한글3·영문1·줄바꿈2)", TextTools.NeisBytes("가a\r\n나") == 3 + 1 + 2 + 3);
            Check("글자수(줄바꿈 제외)", TextTools.Chars("가 a\r\n나") == 4);
            var reps = TextTools.DefaultReplacements();
            string c = TextTools.Clean("“책”을  읽음 .  끝..  그리고…", reps, true);
            Check("특수문자·공백 정리", c == "\"책\"을 읽음. 끝. 그리고...", c);
            Check("이어 붙이기", TextTools.Append("열심히 함", "잘함.") == "열심히 함. 잘함.");
            Check("특수문자 찾기", TextTools.OddChars("가★나·다").SequenceEqual(new[] { "★" }));
            var k = Native.ParseKeys("{TAB 2}{enter}{DOWN}");
            Check("이동 키 해석", k.Count == 4 && k[0] == Keys.Tab && k[1] == Keys.Tab && k[2] == Keys.Enter && k[3] == Keys.Down);
            var items = new List<BankItem>(); var errs = new List<string>();
            Bank.Parse(new[] { "[교과:국어:34]", "## 듣기·말하기", "발표 | 상 | 중 | 하", "# 주석", "[종합]", "성실 | 가 | 나 | 다" }, "t", items, errs);
            Check("예시문 형식 읽기", items.Count == 2 && items[0].Subject == "국어" && items[0].Band == "34" && items[0].Category == "듣기·말하기" && items[1].S.Count == 3 && errs.Count == 0);
            // 단원별 예시문: 학년-학기에 맞는 단원만, 단원이 먼저
            var ui = new List<BankItem>(); var ue = new List<string>();
            Bank.Parse(new[] { "[교과:국어:34]", "## 쓰기", "가 | 1 | 2 | 3", "[교과:국어:3-1]", "## 1. 단원", "나 | 1 | 2 | 3", "[교과:국어:3-2]", "## 1. 다른 학기", "다 | 1 | 2 | 3", "[교과:국어:4-1]", "## 1. 다른 학년", "라 | 1 | 2 | 3" }, "u", ui, ue);
            var keepItems = Bank.Items; Bank.Items = ui;
            var ud = new AppData(); ud.EnsureDefaults(); ud.Info.Grade = 3;
            var uf = Bank.For(new Item { Area = "교과", Subject = "국어", Term = 1, Key = "교과|국어|1" }, ud).ToList();
            Bank.Items = keepItems;
            Check("단원별 예시문 고르기", uf.Count == 2 && uf[0].Topic == "나" && Bank.IsUnit(uf[0]) && uf[1].Topic == "가" && !Bank.IsUnit(uf[1]), string.Join(",", uf.Select(b => b.Topic)));
            AutoFillTests();
            AiTests();

            var d = new AppData(); d.EnsureDefaults();
            var json = Storage.ToJson(d);
            var d2 = Storage.FromJson(json);
            Check("자료 저장 형식 왕복", d2.Settings.Limits["종합"] == 500 && d2.Settings.Subjects.Count == d.Settings.Subjects.Count);

            // 업데이트: 버전 비교와 GitHub 릴리즈 정보 읽기
            Check("버전 비교", Updater.ParseVersion("v1.10.0") > Updater.ParseVersion("1.9.2") && Updater.ParseVersion("1.2") == new Version(1, 2, 0) && Updater.ParseVersion("abc") == null);
            var rj = "{\"tag_name\":\"v9.1.0\",\"name\":\"새 버전\",\"body\":\"내용\",\"html_url\":\"https://x\",\"assets\":["
                   + "{\"name\":\"SaenggibuHelper_v9.1.0_portable.zip\",\"browser_download_url\":\"https://z\",\"size\":5},"
                   + "{\"name\":\"SaenggibuHelper_Setup_v9.1.0.exe\",\"browser_download_url\":\"https://s\",\"size\":139776,\"digest\":\"sha256:ABCD\"}]}";
            var rel = Updater.ParseRelease(rj);
            Check("릴리즈 정보 읽기", rel.Ver == new Version(9, 1, 0) && rel.AssetUrl == "https://s" && rel.AssetSize == 139776 && rel.Sha256 == "abcd" && Updater.IsNewer(rel, Program.Version) && !Updater.IsNewer(rel, "9.1.0"));

            // 동봉된 예시문 검사
            Bank.Load();
            Check("동봉 예시문 읽기 오류 없음", Bank.Errors.Count == 0, string.Join(" / ", Bank.Errors.Take(5)));
            Check("동봉 예시문 개수", Bank.Items.Count >= 2900, Bank.Items.Count + "개");
            int units = Bank.Items.Count(b => Bank.IsUnit(b));
            Check("단원별 예시문 개수", units >= 950, units + "개");
            int odd = 0, three = 0;
            var oddList = new List<string>();
            foreach (var b in Bank.Items)
            {
                if (b.S.Count == 3) three++;
                foreach (var s in b.S) { var o = TextTools.OddChars(s); if (o.Count > 0) { odd++; oddList.AddRange(o); } }
            }
            Check("예시문 특수문자 없음", odd == 0, string.Join(" ", oddList.Distinct().Take(10)));
            Check("예시문 상·중·하 3문장", three == Bank.Items.Count, three + "/" + Bank.Items.Count);
            foreach (var g in Bank.Items.GroupBy(b => b.Area + (b.Area == "교과" ? ":" + b.Subject + ":" + b.Band : "")).OrderBy(g => g.Key))
                log.AppendLine("      " + g.Key + " " + g.Count() + "개");
        }

        static void Snap(Form f, string file)
        {
            Application.DoEvents();
            using (var bmp = new Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
            try
            {
                // 화면에 실제로 보이는 그대로 (직접 그리는 컨트롤까지). 화면이 없는 환경이면 생략
                f.Activate(); f.Refresh(); Application.DoEvents();
                using (var bmp = new Bitmap(f.Width, f.Height))
                {
                    using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                    bmp.Save(Path.ChangeExtension(file, null) + "_screen.png", System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            catch (Exception ex) { log.AppendLine("      화면 복사 생략: " + ex.Message); }
        }

        static void Shots(string dir)
        {
            Directory.CreateDirectory(dir);
            var data = new AppData();
            data.Info.Grade = 3;
            data.EnsureDefaults();
            var rnd = new Random(7);
            var lv = data.LevelsOf("국어");
            for (int i = 1; i <= 24; i++)
            {
                var s = new Student { Id = "s" + i, No = i, Name = "학생" + i.ToString("00") };
                data.Students.Add(s);
                if (i <= 22) lv[s.Id] = i % 5 == 0 ? 0 : i % 4 == 0 ? 2 : rnd.Next(3);
            }
            var item = Items.Build(data).First(x => x.Key == "교과|국어|1");
            using (var f = new AutoFillForm(data, item))
            {
                f.NoSave = true;
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(0, 0);
                f.Show();
                string a = Path.Combine(dir, "autofill.png");
                Snap(f, a);
                var res = f.PlanOnly(1);
                Check("자동 배치 화면 캡처", File.Exists(a), res.Texts.Count + "명 배치");
                using (var p = f.PreviewForm(res, 0))
                {
                    p.StartPosition = FormStartPosition.Manual;
                    p.Location = new Point(0, 0);
                    p.Show();
                    string b = Path.Combine(dir, "autofill_preview.png");
                    Snap(p, b);
                    Check("미리보기 화면 캡처", File.Exists(b));
                    p.Close();
                }
                f.Close();
            }

            // 메인 화면: 가짜 문장을 몇 명에게 넣고 그려 봄 (NoSave라 파일에 저장하지 않음)
            string[] sample = {
                "'대화와 공감' 단원에서 친구의 고민을 듣고 상대의 마음을 헤아리는 말로 대답하는 역할극을 실감 나게 펼침. 공감하며 듣는 방법을 정리한 뒤 모둠 대화에서 꾸준히 사용함. 글을 요약하는 활동에서 중심 문장을 찾는 힘은 다소 부족하나, 핵심 낱말에 밑줄을 긋는 습관을 들이며 점차 나아지는 모습을 보임.",
                "시에 쓰인 비유 표현을 찾아 그 효과를 설명하고, 인물의 마음을 자신의 경험과 이어 깊이 있게 감상함. 모둠 토의에서 근거를 들어 자신의 생각을 분명하게 말함.",
            };
            for (int i = 0; i < 14; i++)
            {
                if (i == 8 || i == 12) continue;
                data.Set("교과|국어|1", data.Students[i].Id, sample[i == 0 ? 0 : 1] + (i == 5 ? " " + sample[0] + " " + sample[0] : ""));
            }
            using (var m = new MainForm(data))
            {
                m.NoSave = true;
                m.StartPosition = FormStartPosition.Manual;
                m.Location = new Point(0, 0);
                m.WindowState = FormWindowState.Normal;
                m.ClientSize = new Size(Ui.S(1280), Ui.S(780));
                m.ReloadAll("교과|국어|1");
                m.Show();
                m.LayoutForShot();
                Application.DoEvents();
                string c = Path.Combine(dir, "main.png");
                Snap(m, c);
                Check("메인 화면 캡처", File.Exists(c));
                m.Close();
            }

            // 다른 화면들: 수행평가는 주제 3개에 수준을 넣어 둠
            var asm = data.GetAssessment(item.Key, true);
            foreach (var bi in Bank.For(item, data).Take(3))
            {
                var tp = new AssessTopic { Id = "t" + asm.Topics.Count, Category = bi.Category, Topic = bi.Topic, S = bi.S.ToList() };
                for (int i = 0; i < 20; i++) tp.Levels[data.Students[i].Id] = (i + asm.Topics.Count) % 3;
                asm.Topics.Add(tp);
            }
            ShotForm(new AssessForm(data, item), dir, "assess");
            ShotForm(new NeisForm(data, item.Key, () => { }), dir, "neis");
            ShotForm(new CheckForm(data, item), dir, "check");
            ShotForm(new StudentsForm(data), dir, "students");
            ShotForm(new SettingsForm(data), dir, "settings");
            var ai = new AiForm(data, item) { NoSave = true };
            ai.Shown += (s, e) => ai.ShowResult(AiPrompt.ParseText(string.Join("\n", data.Students.Take(10).Select(st => st.No + "\t" + (st.No == 3 ? "모둠 토의에서 근거를 들어 생각을 말함." : "책을 읽고 인물의 마음을 자신의 경험과 이어 감상함. " + st.No + "번 학생만의 활동을 더함.")))));
            ShotForm(ai, dir, "ai");
        }

        static void ShotForm(Form f, string dir, string name)
        {
            try
            {
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(0, 0);
                f.Show();
                string file = Path.Combine(dir, name + ".png");
                Snap(f, file);
                Check(name + " 화면 캡처", File.Exists(file));
            }
            finally { f.Dispose(); }
        }

        static void AiTests()
        {
            Check("AI: 이름 가리기", AiPrompt.Mask("김서연은 친구를 돕고, 서연이는 웃음.", "김서연") == "○○은 친구를 돕고, ○○이는 웃음.");
            var md = AiPrompt.ParseText("다듬었습니다.\n\n| 번호 | 문장 |\n|---|---|\n| 1 | 친구의 말을 끝까지 듣고 공감함. |\n| 2번 | 모둠 활동에서 역할을 나누어 맡음. |\n");
            Check("AI 답 읽기: 마크다운 표", md.Rows.Count == 2 && md.Rows[2] == "모둠 활동에서 역할을 나누어 맡음." && md.Skipped == 0, md.Rows.Count + "/" + md.Skipped);
            var tsv = AiPrompt.ParseText("번호\t이름\t문장\n3\t홍길동\t발표할 때 근거를 들어 또렷하게 말함.\n4\t\t글의 짜임을 생각하며 요약함.");
            Check("AI 답 읽기: 탭 표(열 3개)", tsv.Rows.Count == 2 && tsv.Rows[3] == "발표할 때 근거를 들어 또렷하게 말함.");
            var lines = AiPrompt.ParseText("5번: 실험 결과를 표로 정리함.\n6. 관찰 일지를 꾸준히 씀.\n7 | 질문을 만들어 탐구함.\n이어진 줄처럼 번호가 없는 긴 줄입니다.");
            Check("AI 답 읽기: 번호 줄", lines.Rows.Count == 3 && lines.Rows[6] == "관찰 일지를 꾸준히 씀." && lines.Rows[7] == "질문을 만들어 탐구함." && lines.Skipped == 1, lines.Rows.Count + "/" + lines.Skipped);
            var csv = AiPrompt.FromCells(AiPrompt.ParseCsv("번호,문장\r\n8,\"쉼표, 따옴표\"\"도 읽음.\"\r\n9,끝 문장임."));
            Check("AI 답 읽기: CSV", csv.Rows.Count == 2 && csv.Rows[8] == "쉼표, 따옴표\"도 읽음.");
            Check("AI 답 읽기: CP949 글", AiPrompt.ReadTextAuto(System.Text.Encoding.GetEncoding(949).GetBytes("1,가나다")) == "1,가나다");

            // 엑셀 파일: 공유 문자열 + 바로 쓴 글 + 숫자
            string xl = Path.Combine(Path.GetTempPath(), "sh_ai_test.xlsx");
            using (var fs = File.Create(xl))
            using (var z = new System.IO.Compression.ZipArchive(fs, System.IO.Compression.ZipArchiveMode.Create))
            {
                Action<string, string> put = (name, body) => { using (var w = new StreamWriter(z.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(body); };
                put("xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"결과\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                put("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"x\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                put("xl/sharedStrings.xml", "<sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><si><t>번호</t></si><si><t>문장</t></si><si><r><t>스스로 </t></r><r><t>계획을 세움.</t></r></si></sst>");
                put("xl/worksheets/sheet1.xml", "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
                    + "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c></row>"
                    + "<row r=\"2\"><c r=\"A2\"><v>1</v></c><c r=\"B2\" t=\"s\"><v>2</v></c></row>"
                    + "<row r=\"3\"><c r=\"A3\"><v>2.0</v></c><c r=\"C3\" t=\"inlineStr\"><is><t>칸을 건너뛴 글도 읽음.</t></is></c></row>"
                    + "</sheetData></worksheet>");
            }
            var xr = AiPrompt.ReadFile(xl);
            try { File.Delete(xl); } catch { }
            Check("AI 답 읽기: 엑셀 파일", xr.Rows.Count == 2 && xr.Rows[1] == "스스로 계획을 세움." && xr.Rows[2] == "칸을 건너뛴 글도 읽음.", string.Join(" / ", xr.Rows.Values));

            // 프롬프트: 이름 없음, 겹치는 문장과 번호, 결과 형식
            var d = new AppData(); d.EnsureDefaults(); d.Info.Grade = 4;
            for (int i = 1; i <= 3; i++) d.Students.Add(new Student { Id = "a" + i, No = i, Name = "가나다" + i });
            d.Set("종합", "a1", "가나다1은 성실함. 친구를 배려하며 따뜻하게 말함.");
            d.Set("종합", "a2", "친구를 배려하며 따뜻하게 말함. 수학을 좋아함.");
            d.Set("종합", "a3", "");
            var item = Items.Build(d).First(x => x.Key == "종합");
            int n, dups;
            var pr = AiPrompt.Build(d, item, 500, new AiOptions(), out n, out dups);
            Check("AI 프롬프트: 이름 빼고 번호만", n == 2 && !pr.Contains("가나다") && pr.Contains("○○은 성실함.") && pr.Contains("\n2 | 친구를"), n + "명");
            Check("AI 프롬프트: 겹치는 문장 알림", dups == 1 && pr.Contains("1, 2번: 친구를 배려하며 따뜻하게 말함."));
            Check("AI 프롬프트: 결과 형식(표·엑셀)", pr.Contains("'번호'와 '문장' 두 열짜리 표") && pr.Contains(".xlsx") && pr.Contains("500자"));
        }

        static void AutoFillTests()
        {
            // 단원 4개 × 주제 6개, 문장은 모두 다르게
            var pool = new List<BankItem>();
            for (int u = 0; u < 4; u++)
                for (int k = 0; k < 6; k++)
                {
                    var b = new BankItem { Area = "교과", Subject = "국어", Band = "3-1", Category = "단원" + u, Topic = "주제" + u + k };
                    for (int lv = 0; lv < 3; lv++) b.S.Add("단원" + u + " 주제" + k + " 수준" + lv + "의 예시 문장으로 글자수를 채움.");
                    pool.Add(b);
                }
            int one = TextTools.Chars(pool[0].S[0]);
            var sids = new List<string>(); var levels = new Dictionary<string, int>(); var room = new Dictionary<string, int>();
            for (int i = 0; i < 24; i++) { string id = "s" + i; sids.Add(id); levels[id] = i % 3; room[id] = 500; }
            sids.Add("none");      // 수준 없는 학생은 건너뜀
            room["small"] = one + 5; sids.Add("small"); levels["small"] = 0;
            var res = AutoFill.Plan(sids, levels, pool, 200, room, 3, new Random(7));
            bool lenOk = true, levelOk = true, orderOk = true, distinct = true;
            var useCount = new Dictionary<string, int>();
            foreach (var kv in res.Texts)
            {
                int n = TextTools.Chars(kv.Value);
                if (n > room[kv.Key] || (kv.Key != "small" && (n < 200 - 10 || n > 200 + one + 1))) lenOk = false;
                if (!kv.Value.Contains("수준" + levels[kv.Key])) levelOk = false;
                foreach (var lv in new[] { 0, 1, 2 }) if (lv != levels[kv.Key] && kv.Value.Contains("수준" + lv)) levelOk = false;
                var p = res.Picks[kv.Key];
                for (int i = 1; i < p.Count; i++) if (p[i] <= p[i - 1]) orderOk = false;
                if (p.Distinct().Count() != p.Count) distinct = false;
                foreach (var i in p) { string key = i + "/" + levels[kv.Key]; int c; useCount.TryGetValue(key, out c); useCount[key] = c + 1; }
            }
            Check("자동 배치: 수준 있는 학생만", res.Texts.Count == 25 && !res.Texts.ContainsKey("none"), res.Texts.Count + "명");
            Check("자동 배치: 글자수 맞춤", lenOk);
            Check("자동 배치: 수준에 맞는 문장만", levelOk);
            Check("자동 배치: 단원 순서대로·중복 없이", orderOk && distinct);
            int maxUse = useCount.Values.Max();
            Check("자동 배치: 같은 문장은 3명까지", maxUse <= 3 && res.Relaxed == 0 && res.MaxUse == maxUse, "최대 " + maxUse + "명, 넘김 " + res.Relaxed);
            // 두 학생이 거의 같은 글이 되지 않음
            int worst = 0;
            var keys = res.Picks.Keys.ToList();
            for (int a = 0; a < keys.Count; a++)
                for (int b = a + 1; b < keys.Count; b++)
                    if (levels[keys[a]] == levels[keys[b]])
                        worst = Math.Max(worst, res.Picks[keys[a]].Intersect(res.Picks[keys[b]]).Count());
            Check("자동 배치: 두 학생이 겹치는 문장 3개 이하", worst <= 3, "최대 " + worst + "개");
            // 문장이 모자라면 최대 학생 수를 넘겨서라도 채우고 알려 줌
            var res2 = AutoFill.Plan(sids, levels, pool.Take(3).ToList(), 200, room, 1, new Random(3));
            Check("자동 배치: 문장이 모자랄 때 알림", res2.Relaxed > 0 && res2.Texts.Values.All(x => x.Length > 0));
        }

        /* ---------- 가짜 나이스 창으로 옮기기 시험 ---------- */

        class FakeNeis : Form
        {
            public TextBox[] Boxes = new TextBox[4];
            public FakeNeis()
            {
                Text = "가짜 나이스 입력 화면 (자체 시험)";
                TopMost = true;
                StartPosition = FormStartPosition.Manual;
                Location = new Point(Ui.S(60), Ui.S(60));
                ClientSize = new Size(Ui.S(520), Ui.S(360));
                Font = Ui.F(10f);
                for (int i = 0; i < 4; i++)
                {
                    var tb = new TextBox
                    {
                        Multiline = true, AcceptsTab = false, AcceptsReturn = false, Text = "OLD",
                        Location = new Point(Ui.S(20), Ui.S(20 + i * 80)), Size = new Size(Ui.S(480), Ui.S(64)), TabIndex = i,
                    };
                    tb.KeyDown += (s, e) => { if (e.Control && e.KeyCode == Keys.A) { ((TextBox)s).SelectAll(); e.SuppressKeyPress = true; } };
                    Boxes[i] = tb;
                    Controls.Add(tb);
                }
            }
            public Point Center(int i)
            {
                var b = Boxes[i];
                return b.PointToScreen(new Point(b.Width / 2, b.Height / 2));
            }
            public void Reset() { foreach (var b in Boxes) b.Text = "OLD"; }
        }

        static void Automation()
        {
            var data = new AppData();
            data.EnsureDefaults();
            data.Settings.NeisDelayMs = 200;
            data.Settings.NeisMoveKeys = "{TAB}";
            data.Settings.NeisClearFirst = true;
            data.Settings.NeisSkipEmpty = true;
            data.Settings.NeisHotkey = "F9";
            data.Settings.NeisHotkeyMove = true;
            string[] names = { "가나", "다라", "마바", "사아" };
            string[] texts = { "첫째 학생은 책을 즐겨 읽음.", "", "셋째 학생은 친구를 잘 도움.\r\n발표가 또렷함.", "넷째 학생은 \"과학\" 실험에 열중함." };
            for (int i = 0; i < 4; i++)
            {
                var s = new Student { Id = "s" + i, No = i + 1, Name = names[i] };
                data.Students.Add(s);
                data.Set("종합", s.Id, texts[i]);
            }
            string expect3 = "셋째 학생은 친구를 잘 도움. 발표가 또렷함.";

            var fake = new FakeNeis();
            var neis = new NeisForm(data, "종합", null) { AllowOwnTarget = true, StartPosition = FormStartPosition.Manual, Location = new Point(Ui.S(620), Ui.S(60)) };
            string clipBefore = "자체시험-클립보드-" + DateTime.Now.Ticks;
            NeisSender.SetClipboard(clipBefore);

            var steps = new Queue<KeyValuePair<int, Action>>();
            Action<int, Action> step = (ms, a) => steps.Enqueue(new KeyValuePair<int, Action>(ms, a));
            bool autoDone = false;
            neis.RunFinished += n => { autoDone = true; };

            // 1) 자동 모드: 시작 → 첫 칸 클릭 → 끝날 때까지 기다림
            step(600, () => neis.Arm(0));
            step(500, () => { var p = fake.Center(0); Native.Click(p.X, p.Y); });
            step(0, null); // 대기 표시
            // 2) 검사 + 단축키 모드
            Action checkAuto = () =>
            {
                Check("자동: 1번 칸", fake.Boxes[0].Text == texts[0], "[" + fake.Boxes[0].Text + "]");
                Check("자동: 빈 학생은 건너뜀(기존 내용 유지)", fake.Boxes[1].Text == "OLD", "[" + fake.Boxes[1].Text + "]");
                Check("자동: 3번 칸(줄바꿈 정리)", fake.Boxes[2].Text == expect3, "[" + fake.Boxes[2].Text + "]");
                Check("자동: 4번 칸", fake.Boxes[3].Text == texts[3], "[" + fake.Boxes[3].Text + "]");
                Check("자동: 처리 인원", neis.LastResult == 4, neis.LastResult.ToString());
            };

            var timer = new Timer { Interval = 100 };
            int phase = 0, wait = 800, guard = 0;
            var hot = new Queue<KeyValuePair<int, Action>>();
            hot.Enqueue(new KeyValuePair<int, Action>(400, () => { fake.Reset(); var p = fake.Center(0); Native.Click(p.X, p.Y); }));
            hot.Enqueue(new KeyValuePair<int, Action>(500, () => neis.ToggleHotkey()));
            hot.Enqueue(new KeyValuePair<int, Action>(400, () => { var p = fake.Center(0); Native.Click(p.X, p.Y); }));
            for (int i = 0; i < 3; i++) hot.Enqueue(new KeyValuePair<int, Action>(900, () => Native.Press(Keys.F9, false, false, false)));
            hot.Enqueue(new KeyValuePair<int, Action>(1200, () =>
            {
                Check("단축키: 1번 칸", fake.Boxes[0].Text == texts[0], "[" + fake.Boxes[0].Text + "]");
                Check("단축키: 빈 학생 건너뜀", fake.Boxes[1].Text == "OLD", "[" + fake.Boxes[1].Text + "]");
                Check("단축키: 3번 칸", fake.Boxes[2].Text == expect3, "[" + fake.Boxes[2].Text + "]");
                Check("단축키: 4번 칸은 아직 그대로", fake.Boxes[3].Text == "OLD", "[" + fake.Boxes[3].Text + "]");
                neis.ToggleHotkey();
            }));
            hot.Enqueue(new KeyValuePair<int, Action>(600, () =>
            {
                Check("클립보드 원래대로 복구", NeisSender.GetClipboardText() == clipBefore);
                Application.ExitThread();
            }));

            timer.Tick += (s, e) =>
            {
                guard += timer.Interval;
                if (guard > 60000) { Check("시험 시간 초과", false, "phase " + phase); Application.ExitThread(); return; }
                if (wait > 0) { wait -= timer.Interval; return; }
                if (phase == 0)
                {
                    if (steps.Count == 0) return;
                    var st = steps.Peek();
                    if (st.Value == null) { if (!autoDone) return; steps.Dequeue(); wait = 600; phase = 1; return; }
                    steps.Dequeue(); st.Value(); wait = st.Key;
                    if (steps.Count > 0) wait = steps.Peek().Key;
                }
                else if (phase == 1) { checkAuto(); phase = 2; }
                else if (hot.Count > 0)
                {
                    var st = hot.Dequeue(); st.Value(); wait = hot.Count > 0 ? hot.Peek().Key : 0;
                }
            };
            fake.Shown += (s, e) => { neis.Show(); timer.Start(); };
            Application.Run(fake);
            timer.Stop();
            try { neis.Close(); } catch { }
        }
    }
}
