// 우리반 생기부 도우미 설치 / 제거 프로그램
// 관리자 권한 없이 현재 사용자 폴더(%LOCALAPPDATA%\Programs)에 설치합니다.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SaenggibuSetup
{
    static class Setup
    {
        const string AppName = "우리반 생기부 도우미";
        const string AppId = "SaenggibuHelper";
        const string Version = "1.7.2";
        const string ExeName = "SaenggibuHelper.exe";
        const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppId;

        static string DefaultDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppId); }
        }
        static string StartMenuLnk
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"); }
        }
        static string DesktopLnk
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"); }
        }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool uninstall = args.Any(a => a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase)) ||
                             Path.GetFileName(Application.ExecutablePath).Equals("uninstall.exe", StringComparison.OrdinalIgnoreCase);
            bool silent = args.Any(a => a.Equals("/silent", StringComparison.OrdinalIgnoreCase));
            string dirArg = args.Where(a => a.StartsWith("/dir=", StringComparison.OrdinalIgnoreCase)).Select(a => a.Substring(5).Trim('"')).FirstOrDefault();
            try
            {
                if (uninstall) return Uninstall(silent);
                if (args.Any(a => a.Equals("/update", StringComparison.OrdinalIgnoreCase)))
                {
                    string w = args.Where(a => a.StartsWith("/wait=", StringComparison.OrdinalIgnoreCase)).Select(a => a.Substring(6)).FirstOrDefault();
                    int pid; int.TryParse(w ?? "", out pid);
                    bool portable = args.Any(a => a.Equals("/portable", StringComparison.OrdinalIgnoreCase)) && dirArg != null;
                    return Update(dirArg ?? InstalledDir() ?? DefaultDir, pid, portable);
                }
                if (silent) { Install(dirArg ?? DefaultDir, true, null); return 0; }
                Application.Run(new InstallForm());
                return 0;
            }
            catch (Exception ex)
            {
                if (!silent) MessageBox.Show(ex.Message, AppName + " 설치", MessageBoxButtons.OK, MessageBoxIcon.Error);
                else Log("오류: " + ex);
                return 1;
            }
        }

        /// 기존 설치 폴더 (앱 제거 목록에 적힌 곳)
        static string InstalledDir()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(UninstKey))
                    return k == null ? null : k.GetValue("InstallLocation") as string;
            }
            catch { return null; }
        }

        /// 프로그램 안의 [업데이트 확인]에서 부름: 프로그램이 닫히기를 기다렸다가 덮어 설치하고 다시 실행
        /// portable: 설치 없이 쓰는 폴더라 파일만 덮어씀(바로 가기·제거 목록은 만들지 않음)
        static int Update(string dir, int pid, bool portable)
        {
            Log("업데이트 시작: " + Version + " / " + dir + (portable ? " (설치 없이 쓰는 폴더)" : ""));
            if (pid > 0)
            {
                try { Process.GetProcessById(pid).WaitForExit(60000); } catch { }
            }
            for (int i = 0; i < 20 && AppRunning(dir); i++) System.Threading.Thread.Sleep(500);
            try
            {
                if (portable)
                {
                    if (AppRunning(dir)) throw new InvalidOperationException("프로그램이 실행 중입니다. 먼저 " + AppName + "를 닫아 주세요.");
                    Extract(dir);
                }
                // 바탕화면 바로 가기는 원래 있던 경우에만 다시 만듦
                else Install(dir, File.Exists(DesktopLnk), null);
            }
            catch (Exception ex)
            {
                Log("업데이트 실패: " + ex);
                MessageBox.Show("업데이트하지 못했습니다.\r\n" + ex.Message + "\r\n\r\n릴리즈 화면에서 설치 파일을 내려받아 직접 실행해 주세요.",
                    AppName + " 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            Log("업데이트 완료");
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir, ExeName), "/updated") { UseShellExecute = true, WorkingDirectory = dir }); } catch { }
            return 0;
        }

        static bool AppRunning(string dir)
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ExeName)))
            {
                try { if (p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) return true; }
                catch { return true; }
            }
            return false;
        }

        /// 설치 파일 안의 프로그램 파일을 폴더에 풀어 덮어씀
        static void Extract(string dir)
        {
            Directory.CreateDirectory(dir);
            using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (res == null) throw new InvalidOperationException("설치 파일이 손상되었습니다(payload 없음).");
                using (var zip = new ZipArchive(res, ZipArchiveMode.Read))
                {
                    foreach (var e in zip.Entries)
                    {
                        string target = Path.GetFullPath(Path.Combine(dir, e.FullName));
                        if (!target.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                        if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) { Directory.CreateDirectory(target); continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        e.ExtractToFile(target, true);
                    }
                }
            }
        }

        public static void Install(string dir, bool desktop, Action<string> status)
        {
            if (status == null) status = s => { };
            if (AppRunning(dir)) throw new InvalidOperationException("프로그램이 실행 중입니다. 먼저 " + AppName + "를 닫아 주세요.");
            Directory.CreateDirectory(dir);

            status("파일 복사 중…");
            Extract(dir);
            string self = Application.ExecutablePath;
            string uninst = Path.Combine(dir, "uninstall.exe");
            if (!self.Equals(uninst, StringComparison.OrdinalIgnoreCase)) File.Copy(self, uninst, true);

            status("바로 가기 만드는 중…");
            string exe = Path.Combine(dir, ExeName);
            // 바로 가기는 못 만들어도 설치는 계속함 (폴더가 없거나 막힌 컴퓨터 대비)
            TryShortcut(StartMenuLnk, exe, dir);
            if (desktop) TryShortcut(DesktopLnk, exe, dir);
            else { try { if (File.Exists(DesktopLnk)) File.Delete(DesktopLnk); } catch { } }

            status("등록 중…");
            using (var k = Registry.CurrentUser.CreateSubKey(UninstKey))
            {
                k.SetValue("DisplayName", AppName);
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", "개인용");
                k.SetValue("InstallLocation", dir);
                k.SetValue("DisplayIcon", exe);
                k.SetValue("UninstallString", "\"" + uninst + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + uninst + "\" /uninstall /silent");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                long size = new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024;
                k.SetValue("EstimatedSize", (int)size, RegistryValueKind.DWord);
                k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            }
            status("설치를 마쳤습니다.");
        }

        /// 조용한 설치·제거에서 생긴 일을 %TEMP%\SaenggibuHelper_setup.log 에 남김
        public static string LogFile
        {
            get { return Path.Combine(Path.GetTempPath(), "SaenggibuHelper_setup.log"); }
        }

        static void Log(string msg)
        {
            try { File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + msg + "\r\n", System.Text.Encoding.UTF8); } catch { }
        }

        static void TryShortcut(string lnk, string target, string workDir)
        {
            try
            {
                string folder = Path.GetDirectoryName(lnk);
                if (string.IsNullOrEmpty(folder) || !Path.IsPathRooted(lnk)) { Log("바로 가기 건너뜀(폴더 없음): " + lnk); return; }
                Directory.CreateDirectory(folder);
                Shortcut(lnk, target, workDir);
            }
            catch (Exception ex) { Log("바로 가기 만들기 실패: " + lnk + " / " + ex.Message); }
        }

        static void Shortcut(string lnk, string target, string workDir)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(t);
            try
            {
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "교과·창체·종합의견 작성과 나이스 옮기기" });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { target + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
        }

        static int Uninstall(bool silent)
        {
            string dir = null;
            using (var k = Registry.CurrentUser.OpenSubKey(UninstKey))
                if (k != null) dir = k.GetValue("InstallLocation") as string;
            if (string.IsNullOrEmpty(dir)) dir = Path.GetDirectoryName(Application.ExecutablePath);
            string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppId);

            if (!silent && MessageBox.Show(AppName + "를 제거할까요?\r\n\r\n작성한 자료와 백업은 지우지 않고 남겨 둡니다:\r\n" + data,
                AppName + " 제거", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 1;
            if (AppRunning(dir))
            {
                if (!silent) MessageBox.Show("프로그램이 실행 중입니다. 닫은 뒤 다시 제거해 주세요.", AppName);
                else Log("제거 중단: 프로그램이 실행 중임");
                return 1;
            }
            try { if (File.Exists(StartMenuLnk)) File.Delete(StartMenuLnk); } catch { }
            try { if (File.Exists(DesktopLnk)) File.Delete(DesktopLnk); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstKey, false); } catch { }

            // 실행 중인 uninstall.exe 자신은 잠시 뒤 지움
            string safeDir = Path.GetFullPath(dir).TrimEnd('\\');
            if (safeDir.EndsWith("\\" + AppId, StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(safeDir, ExeName)))
            {
                foreach (var f in Directory.GetFiles(safeDir, "*", SearchOption.AllDirectories))
                    if (!f.Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) { try { File.Delete(f); } catch { } }
                Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rmdir /s /q \"" + safeDir + "\"")
                { CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, UseShellExecute = false });
            }
            if (!silent) MessageBox.Show(AppName + "를 제거했습니다.\r\n작성한 자료는 다음 폴더에 남아 있습니다:\r\n" + data, AppName);
            return 0;
        }

        class InstallForm : Form
        {
            TextBox tbDir;
            CheckBox chkDesk, chkRun;
            Label lbStatus;
            Button btnInstall;

            public InstallForm()
            {
                Text = AppName + " 설치";
                Font = new Font("맑은 고딕", 10f);
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                StartPosition = FormStartPosition.CenterScreen;
                AutoScaleMode = AutoScaleMode.Dpi;
                ClientSize = new Size(520, 300);
                BackColor = Color.FromArgb(244, 245, 242);
                try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

                var head = new Label
                {
                    Text = AppName + "  " + Version, Font = new Font("맑은 고딕", 15f, FontStyle.Bold), ForeColor = Color.White,
                    BackColor = Color.FromArgb(23, 51, 43), Dock = DockStyle.Top, Height = 56, Padding = new Padding(16, 0, 0, 0),
                    TextAlign = ContentAlignment.MiddleLeft,
                };
                var desc = new Label
                {
                    Text = "교과·창체·행동특성 및 종합의견을 쓰고 나이스로 옮기는 프로그램입니다.\r\n관리자 권한 없이 이 사용자 계정에만 설치됩니다.",
                    Location = new Point(16, 68), Size = new Size(490, 44), ForeColor = Color.FromArgb(70, 80, 75),
                };
                var lbDir = new Label { Text = "설치 폴더", Location = new Point(16, 122), AutoSize = true };
                tbDir = new TextBox { Text = DefaultDir, Location = new Point(16, 144), Width = 400 };
                var browse = new Button { Text = "찾아보기", Location = new Point(424, 142), Width = 80 };
                browse.Click += (s, e) =>
                {
                    using (var d = new FolderBrowserDialog { SelectedPath = tbDir.Text })
                        if (d.ShowDialog(this) == DialogResult.OK) tbDir.Text = Path.Combine(d.SelectedPath, AppId);
                };
                chkDesk = new CheckBox { Text = "바탕화면에 바로 가기 만들기", Checked = true, Location = new Point(16, 178), AutoSize = true };
                chkRun = new CheckBox { Text = "설치 후 바로 실행", Checked = true, Location = new Point(16, 204), AutoSize = true };
                lbStatus = new Label { Location = new Point(16, 252), Size = new Size(300, 30), ForeColor = Color.FromArgb(31, 111, 92) };
                btnInstall = new Button
                {
                    Text = "설치", Location = new Point(330, 246), Size = new Size(90, 36), BackColor = Color.FromArgb(31, 111, 92),
                    ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("맑은 고딕", 10f, FontStyle.Bold),
                };
                var cancel = new Button { Text = "닫기", Location = new Point(428, 246), Size = new Size(76, 36) };
                cancel.Click += (s, e) => Close();
                btnInstall.Click += (s, e) => DoInstall();
                Controls.AddRange(new Control[] { head, desc, lbDir, tbDir, browse, chkDesk, chkRun, lbStatus, btnInstall, cancel });
                AcceptButton = btnInstall;
                CancelButton = cancel;
            }

            void DoInstall()
            {
                btnInstall.Enabled = false;
                try
                {
                    string dir = tbDir.Text.Trim();
                    Install(dir, chkDesk.Checked, s => { lbStatus.Text = s; lbStatus.Refresh(); });
                    if (chkRun.Checked) Process.Start(new ProcessStartInfo(Path.Combine(dir, ExeName)) { WorkingDirectory = dir });
                    MessageBox.Show(this, "설치를 마쳤습니다.\r\n시작 메뉴" + (chkDesk.Checked ? "와 바탕화면" : "") + "에서 '" + AppName + "'를 찾을 수 있습니다.", AppName);
                    Close();
                }
                catch (Exception ex)
                {
                    lbStatus.Text = "";
                    MessageBox.Show(this, ex.Message, AppName + " 설치", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    btnInstall.Enabled = true;
                }
            }
        }
    }
}
