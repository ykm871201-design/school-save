// 글자수·나이스 바이트 계산, 문장 정리, 점검
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Saenggibu
{
    public static class TextTools
    {
        /// 글자수 (줄바꿈 제외, 공백 포함)
        public static int Chars(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int n = 0;
            foreach (char c in s) if (c != '\r' && c != '\n') n++;
            return n;
        }

        /// 나이스 기준 바이트: 한글 등 3바이트, 영문·숫자·공백 1바이트, 줄바꿈 2바이트
        public static int NeisBytes(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int n = 0;
            foreach (char c in s)
            {
                if (c == '\r') continue;
                if (c == '\n') n += 2;
                else if (c < 0x80) n += 1;
                else n += 3;
            }
            return n;
        }

        public static List<Replace> DefaultReplacements()
        {
            return new List<Replace>
            {
                new Replace { From = "“", To = "\"" }, new Replace { From = "”", To = "\"" },
                new Replace { From = "‘", To = "'" }, new Replace { From = "’", To = "'" },
                new Replace { From = "…", To = "..." }, new Replace { From = "ㆍ", To = "·" },
                new Replace { From = "\t", To = " " }, new Replace { From = " ", To = " " },
                new Replace { From = "～", To = "~" }, new Replace { From = "－", To = "-" },
            };
        }

        /// 특수문자 치환 + 공백 정리 (나이스에 올리기 전에 쓰는 정리)
        public static string Clean(string s, List<Replace> reps, bool joinLines)
        {
            if (string.IsNullOrEmpty(s)) return "";
            foreach (var r in reps)
                if (!string.IsNullOrEmpty(r.From)) s = s.Replace(r.From, r.To ?? "");
            s = s.Replace("\r\n", "\n");
            if (joinLines) s = Regex.Replace(s, @"\s*\n\s*", " ");
            s = Regex.Replace(s, @"[ ]{2,}", " ");
            s = Regex.Replace(s, @" +([.,])", "$1");
            s = Regex.Replace(s, @"(?<!\.)\.\.(?!\.)", ".");
            return s.Trim().Replace("\n", "\r\n");
        }

        /// 문장 이어 붙이기: 앞 문장이 마침표로 끝나지 않으면 붙여 주고 한 칸 띄움
        public static string Append(string text, string sentence)
        {
            sentence = (sentence ?? "").Trim();
            if (sentence.Length == 0) return text;
            text = (text ?? "").TrimEnd();
            if (text.Length == 0) return sentence;
            char last = text[text.Length - 1];
            if (".!?。".IndexOf(last) < 0) text += ".";
            return text + " " + sentence;
        }

        public static readonly string[] NegativeWords =
        {
            "못함", "못하", "부족", "미흡", "산만", "싫어", "게으", "불성실", "문제아", "거짓말", "무관심",
            "떨어짐", "부진", "소극적", "이기적", "고집이 셈", "말썽", "방해", "다툼", "따돌", "욕설", "지각이 잦"
        };

        public static readonly string AllowedPattern = @"[^ -~가-힣ㄱ-ㆎ·\r\n]";

        /// 나이스에서 문제가 될 수 있는 문자 (한글·영문·숫자·기본 기호·가운뎃점 외)
        public static List<string> OddChars(string s)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (Match m in Regex.Matches(s, AllowedPattern))
                if (!list.Contains(m.Value)) list.Add(m.Value);
            return list;
        }

        public static List<string> FindNegative(string s)
        {
            var l = new List<string>();
            if (string.IsNullOrEmpty(s)) return l;
            foreach (var w in NegativeWords) if (s.Contains(w)) l.Add(w);
            return l;
        }

        /// 문장 단위로 쪼개기 (중복 점검용)
        public static IEnumerable<string> Sentences(string s)
        {
            if (string.IsNullOrEmpty(s)) yield break;
            foreach (var part in Regex.Split(s, @"(?<=[.!?])\s+"))
            {
                var t = part.Trim();
                if (t.Length >= 12) yield return t;
            }
        }

        public static string Ellipsis(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length <= n ? s : s.Substring(0, n) + "…";
        }
    }
}
