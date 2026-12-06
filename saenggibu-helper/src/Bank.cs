// 예시문 읽기
// 파일 형식 (UTF-8 텍스트):
//   [종합]  [자율·자치]  [동아리]  [진로]  [교과:국어:34]   ← 영역 (교과는 과목:학년군, 학년군은 12/34/56)
//   [교과:국어:3-1]   ← 교과서 단원별 예시문 (학년-학기). ## 다음에 단원 이름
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
                    cat = "";
                    continue;
                }
                if (t.StartsWith("##")) { cat = t.Substring(2).Trim(); continue; }
                var f = t.Split('|').Select(x => x.Trim()).ToArray();
                if (f.Length < 2 || area.Length == 0) { errors.Add(name + " " + (i + 1) + "줄: 형식 오류"); continue; }
                var item = new BankItem { Area = area, Subject = subject, Band = band, Category = cat, Topic = f[0] };
                for (int k = 1; k < f.Length && k <= 3; k++) item.S.Add(f[k]);
                into.Add(item);
            }
        }

        /// 항목에 맞는 예시문 (기본 + 내 문장)
        /// 교과는 학년군 예시문과 이번 학년·학기 단원 예시문 (단원이 먼저)
        public static IEnumerable<BankItem> For(Item item, AppData data)
        {
            string band = Items_Band(data);
            string term = data.Info.Grade + "-" + item.Term;
            return Items.Concat(data.MyBank).Where(b =>
                b.Area == item.Area &&
                (item.Area != "교과" || (b.Subject == item.Subject && (string.IsNullOrEmpty(b.Band) || b.Band == band || b.Band == term))))
                .OrderBy(b => IsUnit(b) ? 0 : 1);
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
