// 예시문 읽기
// 파일 형식 (UTF-8 텍스트):
//   [종합]  [자율·자치]  [동아리]  [진로]  [교과:국어:34]   ← 영역 (교과는 과목:학년군, 학년군은 12/34/56)
//   [교과:국어:3-1]   ← 교과서 단원별 예시문 (학년-학기). ## 다음에 단원 이름
//   [교과:수학:3-2:평가] ← 학교 평가영역 예시문. 있으면 그 학년·학기에는 이것만 보여 줌
//   ## 분류이름
//   주제 | 상 문장 | 중 문장 | 하 문장
//   # 로 시작하는 줄은 설명
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Saenggibu
{
    public static class Bank
    {
        public static List<BankItem> Items = new List<BankItem>();
        public static List<string> Errors = new List<string>();

        public static string Folder
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "bank"); }
        }

        public static void Load()
        {
            Items = new List<BankItem>();
            Errors = new List<string>();
            if (!Directory.Exists(Folder)) { Errors.Add("예시문 폴더가 없습니다: " + Folder); return; }
            foreach (var f in Directory.GetFiles(Folder, "*.txt").OrderBy(x => x))
                Parse(File.ReadAllLines(f, Encoding.UTF8), Path.GetFileName(f), Items, Errors);
        }

        public static void Parse(string[] lines, string name, List<BankItem> into, List<string> errors)
        {
            string area = "", subject = "", band = "", cat = "";
            bool plan = false;
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.Length == 0 || (t.StartsWith("#") && !t.StartsWith("##"))) continue;
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    var parts = t.Substring(1, t.Length - 2).Split(':');
                    area = parts[0].Trim();
                    subject = parts.Length > 1 ? parts[1].Trim() : "";
                    band = parts.Length > 2 ? parts[2].Trim() : "";
                    plan = parts.Length > 3 && parts[3].Trim() == "평가";
                    cat = "";
                    continue;
                }
                if (t.StartsWith("##")) { cat = t.Substring(2).Trim(); continue; }
                var f = t.Split('|').Select(x => x.Trim()).ToArray();
                if (f.Length < 2 || area.Length == 0) { errors.Add(name + " " + (i + 1) + "줄: 형식 오류"); continue; }
                var item = new BankItem { Area = area, Subject = subject, Band = band, Category = cat, Topic = f[0], Plan = plan };
                for (int k = 1; k < f.Length && k <= 3; k++) item.S.Add(f[k]);
                into.Add(item);
            }
        }

        /// 항목에 맞는 예시문 (기본 + 내 문장)
        /// 교과는 학년군 예시문과 이번 학년·학기 단원 예시문 (단원이 먼저)
        /// 이번 학년·학기의 학교 평가영역 예시문이 있으면 그것과 내 문장만
        public static IEnumerable<BankItem> For(Item item, AppData data)
        {
            string band = Items_Band(data);
            string term = data.Info.Grade + "-" + item.Term;
            var list = Items.Concat(data.MyBank).Where(b =>
                b.Area == item.Area &&
                (item.Area != "교과" || (b.Subject == item.Subject && (string.IsNullOrEmpty(b.Band) || b.Band == band || b.Band == term)))).ToList();
            if (item.Area == "교과" && list.Any(b => b.Plan && b.Band == term))
                list = list.Where(b => b.Mine || (b.Plan && b.Band == term)).ToList();
            return list.OrderBy(b => IsUnit(b) ? 0 : 1);
        }

        /// 학교 평가영역 예시문으로 보여 주는지
        public static bool HasPlan(Item item, AppData data)
        {
            string term = data.Info.Grade + "-" + item.Term;
            return item.Area == "교과" && Items.Any(b => b.Plan && b.Subject == item.Subject && b.Band == term);
        }

        /// 교과서 단원별 예시문인지 (학년군 자리에 학년-학기)
        public static bool IsUnit(BankItem b)
        {
            return !b.Mine && !string.IsNullOrEmpty(b.Band) && b.Band.IndexOf('-') > 0;
        }

        static string Items_Band(AppData data) { return Saenggibu.Items.Band(data.Info.Grade); }

        public static readonly string[] LevelNames = { "상", "중", "하" };
    }
}
