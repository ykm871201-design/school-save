// 시작점
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Saenggibu
{
    static class Program
    {
        public const string AppName = "우리반 생기부 도우미";
        public const string Version = "1.7.1";

        [STAThread]
        static int Main(string[] args)
        {
            try { Native.SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Ui.Init();

            foreach (var a in args)
                if (a.StartsWith("/data=", StringComparison.OrdinalIgnoreCase)) Storage.DirOverride = a.Substring(6).Trim('"');

            if (args.Any(a => a.Equals("/selftest", StringComparison.OrdinalIgnoreCase)))
                return SelfTest.Run(args);

            bool created;
            using (var mutex = new Mutex(true, "SaenggibuHelper_" + (Storage.DirOverride ?? "main").GetHashCode(), out created))
            {
                if (!created)
                {
                    MessageBox.Show(AppName + "가 이미 실행 중입니다.\r\n작업 표시줄에서 창을 찾아 주세요.", AppName);
                    return 0;
                }

                AppData data;
                bool isNew;
                try { data = Storage.Load(out isNew); }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message + "\r\n\r\n자료 폴더: " + Storage.Dir, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                try { Storage.DailyBackup(); } catch { }
                Bank.Load();

                MainForm main = null;
                Application.ThreadException += (s, e) =>
                {
                    try { if (main != null) main.SaveNow(); } catch { }
                    MessageBox.Show("예상하지 못한 오류가 났습니다. 작성한 내용은 저장했습니다.\r\n\r\n" + e.Exception.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                };

                main = new MainForm(data);
                main.Shown += (s, e) =>
                {
                    if (Bank.Errors.Count > 0)
                        MessageBox.Show(main, "예시문 파일 일부를 읽지 못했습니다.\r\n" + string.Join("\r\n", Bank.Errors.Take(8)), AppName);
                    if (args.Any(a => a.Equals("/updated", StringComparison.OrdinalIgnoreCase)))
                        MessageBox.Show(main, AppName + " " + Version + "(으)로 업데이트했습니다.\r\n작성한 자료는 그대로 있습니다.", AppName);
                    if (isNew)
                    {
                        MessageBox.Show(main, "처음 실행하셨습니다.\r\n먼저 [학생 명부]에서 학년·반과 학생 이름을 입력해 주세요.\r\n\r\n작성한 내용은 이 컴퓨터에만 저장됩니다:\r\n" + Storage.Dir, AppName);
                        main.BeginInvoke(new Action(() => main.OpenStudentsPublic()));
                    }
                };
                // 화면 확인용: /open=neis|assess|autofill|ai|students|check|settings
                string open = args.Where(a => a.StartsWith("/open=", StringComparison.OrdinalIgnoreCase)).Select(a => a.Substring(6)).FirstOrDefault();
                if (open != null) main.Shown += (s, e) => main.BeginInvoke(new Action(() => main.OpenByName(open)));
                Application.Run(main);
            }
            return 0;
        }
    }
}
