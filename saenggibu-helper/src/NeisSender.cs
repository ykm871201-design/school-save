// 나이스 입력칸으로 학생별 문장을 차례로 붙여 넣는 엔진
// 사용자가 직접 로그인해서 열어 둔 화면에, 사용자가 클릭한 칸부터 붙여넣기 + 이동 키만 보냅니다.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Saenggibu
{
    public class NeisJob
    {
        public List<string> Texts = new List<string>();
        public int DelayMs = 400;
        public List<Keys> Move = new List<Keys> { Keys.Tab };
        public bool ClearFirst = true;
        public bool SkipEmpty = true;
        public bool AllowOwnWindow = false;   // 자체 시험용
    }

    public static class NeisSender
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        public static bool EscDown() { return (GetAsyncKeyState(0x1B) & 0x8000) != 0; }

        /// 클립보드에 글 넣기 (다른 프로그램이 잠깐 잡고 있으면 다시 시도)
        public static bool SetClipboard(string text)
        {
            for (int i = 0; i < 10; i++)
            {
                try
                {
                    if (string.IsNullOrEmpty(text)) Clipboard.Clear();
                    else Clipboard.SetDataObject(text, true, 5, 60);
                    return true;
                }
                catch (ExternalException) { Thread.Sleep(80); }
            }
            return false;
        }

        public static string GetClipboardText()
        {
            try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { return null; }
        }

        /// 한 학생 분량 붙여넣기 (이동 키는 따로)
        public static void PasteOne(string text, bool clearFirst)
        {
            Native.WaitModifiersReleased(1500);
            SetClipboard(text);
            Thread.Sleep(40);
            if (clearFirst) { Native.CtrlA(); Thread.Sleep(40); }
            Native.CtrlV();
        }

        /// 여러 학생 연속 붙여넣기. 반환: 끝까지 처리한 학생 수
        /// progress(i): i번째 학생 처리 시작. 취소: token 또는 Esc 키, 또는 포커스가 이 프로그램으로 돌아온 경우.
        public static async Task<int> Run(NeisJob job, CancellationToken token, Action<int> progress)
        {
            string saved = GetClipboardText();
            int done = 0;
            Exception error = null;
            try
            {
                Native.WaitModifiersReleased(1500);
                for (int i = 0; i < job.Texts.Count; i++)
                {
                    if (Stopped(job, token)) break;
                    if (progress != null) progress(i);
                    string t = job.Texts[i] ?? "";
                    if (t.Length > 0 || !job.SkipEmpty)
                    {
                        SetClipboard(t);
                        await Task.Delay(Math.Max(30, job.DelayMs / 6));
                        if (Stopped(job, token)) break;
                        if (job.ClearFirst) { Native.CtrlA(); await Task.Delay(Math.Max(30, job.DelayMs / 6)); }
                        if (t.Length > 0) Native.CtrlV();
                        else if (job.ClearFirst) Native.Press(Keys.Delete, false, false, false);
                        await Task.Delay(job.DelayMs);
                    }
                    done = i + 1;
                    if (i == job.Texts.Count - 1) break;    // 마지막 학생 뒤에서는 이동하지 않음
                    if (Stopped(job, token)) break;
                    Native.PressAll(job.Move, Math.Max(30, job.DelayMs / 4));
                    await Task.Delay(job.DelayMs);
                }
            }
            catch (Exception ex) { error = ex; }
            await Task.Delay(150);
            if (saved != null) SetClipboard(saved);
            if (error != null) throw error;
            return done;
        }

        static bool Stopped(NeisJob job, CancellationToken token)
        {
            if (token.IsCancellationRequested || EscDown()) return true;
            if (!job.AllowOwnWindow && Native.IsOwnWindow(Native.GetForegroundWindow())) return true;
            return false;
        }
    }
}
