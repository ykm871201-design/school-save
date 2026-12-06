// 우리반 생기부 도우미 - 데이터 모델
using System;
using System.Collections.Generic;
using System.Linq;

namespace Saenggibu
{
    public class Student
    {
        public string Id;
        public int No;
        public string Name;
    }

    public class ClassInfo
    {
        public int Year = DateTime.Now.Month >= 3 ? DateTime.Now.Year : DateTime.Now.Year - 1;
        public int Grade = 3;
        public int ClassNo = 1;
        public string School = "";
        public string Teacher = "";
    }

    public class Replace
    {
        public string From;
        public string To;
    }

    public class Settings
    {
        // 항목별 최대 글자수 (학교생활기록부 기재요령에 맞게 수정)
        public Dictionary<string, int> Limits = new Dictionary<string, int>();
        public List<string> Subjects = new List<string>();
        public List<Replace> Replacements = new List<Replace>();
        public float FontSize = 12f;
        public bool WarnNegative = true;
        // 나이스 옮기기
        public int NeisDelayMs = 400;
        public string NeisMoveKeys = "{TAB}";
        public bool NeisClearFirst = true;
        public bool NeisSkipEmpty = true;
        public string NeisHotkey = "F9";
        public bool NeisHotkeyMove = false;
    }

    public class AssessTopic
    {
        public string Id;
        public string Category;
        public string Topic;
        public List<string> S = new List<string>();          // 상, 중, 하 문장
        public Dictionary<string, int> Levels = new Dictionary<string, int>(); // 학생Id -> 0상 1중 2하
    }

    public class Assessment
    {
        public List<AssessTopic> Topics = new List<AssessTopic>();
    }

    /// 교과 자동 배치 설정 (항목별로 기억)
    public class AutoFillSetting
    {
        public List<string> Cats = new List<string>();   // 고른 단원·영역
        public int Target = 200;                          // 한 학생당 글자수
        public int MaxShare = 3;                          // 같은 문장을 쓸 수 있는 최대 학생 수
    }

    public class BankItem
    {
        public string Area;      // 교과 / 자율·자치 / 동아리 / 진로 / 종합
        public string Subject;   // 교과일 때 과목명
        public string Band;      // 12 / 34 / 56 / "" (전학년) / 3-1 (학년-학기 단원)
        public string Category;
        public string Topic;
        public List<string> S = new List<string>();
        public bool Mine;
        public bool Plan;        // 학교 평가영역 예시문 ([교과:과목:3-2:평가])
    }

    public class AppData
    {
        public int Version = 1;
        public ClassInfo Info = new ClassInfo();
        public Settings Settings = new Settings();
        public List<Student> Students = new List<Student>();
        // 항목 키 -> 학생Id -> 문장
        public Dictionary<string, Dictionary<string, string>> Comments = new Dictionary<string, Dictionary<string, string>>();
        public Dictionary<string, Assessment> Assessments = new Dictionary<string, Assessment>();
        public List<BankItem> MyBank = new List<BankItem>();
        // 과목 -> 학생Id -> 수준(0상 1중 2하): 교과 자동 배치에 씀
        public Dictionary<string, Dictionary<string, int>> SubjectLevels = new Dictionary<string, Dictionary<string, int>>();
        // 항목 키 -> 자동 배치 설정
        public Dictionary<string, AutoFillSetting> AutoFills = new Dictionary<string, AutoFillSetting>();

        public Dictionary<string, int> LevelsOf(string subject)
        {
            Dictionary<string, int> d;
            if (!SubjectLevels.TryGetValue(subject, out d)) { d = new Dictionary<string, int>(); SubjectLevels[subject] = d; }
            return d;
        }

        public List<Student> SortedStudents()
        {
            return Students.OrderBy(s => s.No).ThenBy(s => s.Name).ToList();
        }

        public string Get(string itemKey, string sid)
        {
            Dictionary<string, string> d;
            string v;
            if (Comments.TryGetValue(itemKey, out d) && d.TryGetValue(sid, out v)) return v ?? "";
            return "";
        }

        public void Set(string itemKey, string sid, string text)
        {
            Dictionary<string, string> d;
            if (!Comments.TryGetValue(itemKey, out d)) { d = new Dictionary<string, string>(); Comments[itemKey] = d; }
            if (string.IsNullOrEmpty(text)) d.Remove(sid); else d[sid] = text;
        }

        public Assessment GetAssessment(string itemKey, bool create)
        {
            Assessment a;
            if (!Assessments.TryGetValue(itemKey, out a) && create) { a = new Assessment(); Assessments[itemKey] = a; }
            return a;
        }

        public void EnsureDefaults()
        {
            if (Info == null) Info = new ClassInfo();
            if (Settings == null) Settings = new Settings();
            if (Students == null) Students = new List<Student>();
            if (Comments == null) Comments = new Dictionary<string, Dictionary<string, string>>();
            if (Assessments == null) Assessments = new Dictionary<string, Assessment>();
            if (MyBank == null) MyBank = new List<BankItem>();
            if (SubjectLevels == null) SubjectLevels = new Dictionary<string, Dictionary<string, int>>();
            if (AutoFills == null) AutoFills = new Dictionary<string, AutoFillSetting>();
            var s = Settings;
            if (s.Limits == null) s.Limits = new Dictionary<string, int>();
            foreach (var kv in Items.DefaultLimits) if (!s.Limits.ContainsKey(kv.Key)) s.Limits[kv.Key] = kv.Value;
            if (s.Subjects == null || s.Subjects.Count == 0) s.Subjects = Items.DefaultSubjects(Info.Grade);
            if (s.Replacements == null || s.Replacements.Count == 0) s.Replacements = TextTools.DefaultReplacements();
            if (s.NeisDelayMs < 50) s.NeisDelayMs = 400;
            if (string.IsNullOrEmpty(s.NeisMoveKeys)) s.NeisMoveKeys = "{TAB}";
            if (string.IsNullOrEmpty(s.NeisHotkey)) s.NeisHotkey = "F9";
            if (s.FontSize < 8) s.FontSize = 12f;
        }
    }

    /// 작성 항목(교과·창체·종합)
    public class Item
    {
        public string Key;      // 교과|국어|1  /  창체|자율·자치  /  종합
        public string Area;     // 교과 / 자율·자치 / 동아리 / 진로 / 종합
        public string Subject;
        public int Term;
        public string Label;
        public override string ToString() { return Label; }
    }

    public static class Items
    {
        public static readonly string[] Areas = { "교과", "자율·자치", "동아리", "진로", "종합" };

        public static readonly Dictionary<string, int> DefaultLimits = new Dictionary<string, int>
        {
            { "교과", 500 }, { "자율·자치", 500 }, { "동아리", 500 }, { "진로", 700 }, { "종합", 500 }
        };

        public static List<string> DefaultSubjects(int grade)
        {
            if (grade <= 2) return new List<string> { "국어", "수학", "바른 생활", "슬기로운 생활", "즐거운 생활" };
            var l = new List<string> { "국어", "사회", "도덕", "수학", "과학" };
            if (grade >= 5) l.Add("실과");
            l.AddRange(new[] { "체육", "음악", "미술", "영어" });
            return l;
        }

        public static string Band(int grade)
        {
            return grade <= 2 ? "12" : grade <= 4 ? "34" : "56";
        }

        public static List<Item> Build(AppData data)
        {
            var list = new List<Item>();
            foreach (int term in new[] { 1, 2 })
                foreach (var sub in data.Settings.Subjects)
                    list.Add(new Item { Key = "교과|" + sub + "|" + term, Area = "교과", Subject = sub, Term = term, Label = "교과 · " + sub + " · " + term + "학기" });
            list.Add(new Item { Key = "창체|자율·자치", Area = "자율·자치", Label = "창체 · 자율·자치활동" });
            list.Add(new Item { Key = "창체|동아리", Area = "동아리", Label = "창체 · 동아리활동" });
            list.Add(new Item { Key = "창체|진로", Area = "진로", Label = "창체 · 진로활동" });
            list.Add(new Item { Key = "종합", Area = "종합", Label = "행동특성 및 종합의견" });
            return list;
        }
    }
}
