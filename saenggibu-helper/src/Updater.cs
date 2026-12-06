// 업데이트 확인과 자동 설치
// GitHub 공개 저장소의 최신 릴리즈를 확인하고, 설치 파일을 내려받아 실행합니다.
// 설치 파일은 이 프로그램이 끝나기를 기다렸다가 같은 폴더에 덮어 설치한 뒤 다시 실행합니다.
// 작성한 자료(%APPDATA%\SaenggibuHelper)는 건드리지 않으며, 업데이트 전에 한 번 백업합니다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Saenggibu
{
    public static class Updater
    {
        public const string Repo = "ykm871201-design/school-save";
        public const string AssetPrefix = "SaenggibuHelper_Setup_";
        const string UninstKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SaenggibuHelper";

        public static string ApiUrl { get { return "https://api.github.com/repos/" + Repo + "/releases/latest"; } }
        public static string PageUrl { get { return "https://github.com/" + Repo + "/releases/latest"; } }

        public class Release
        {
            public string Tag, Name, Notes, Url;
            public Version Ver;
            public string AssetName, AssetUrl, Sha256;   // Sha256: GitHub가 알려 주는 값(없으면 null)
            public long AssetSize;
        }

        /// "v1.2.0", "1.2" → Version. 못 읽으면 null
        public static Version ParseVersion(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
            Version v;
            if (!Version.TryParse(s, out v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }

        public static bool IsNewer(Release r, string current)
        {
            var cur = ParseVersion(current);
            return r != null && r.Ver != null && cur != null && r.Ver > cur;
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object o;
            return d != null && d.TryGetValue(key, out o) && o != null ? o.ToString() : null;
        }

        /// GitHub API의 릴리즈 JSON 읽기
        public static Release ParseRelease(string json)
        {
            var d = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (d == null) throw new FormatException("릴리즈 정보를 읽지 못했습니다.");
            var r = new Release
            {
                Tag = Str(d, "tag_name"), Name = Str(d, "name"), Notes = Str(d, "body") ?? "", Url = Str(d, "html_url"),
            };
            r.Ver = ParseVersion(r.Tag);
            object assets;
            if (d.TryGetValue("assets", out assets) && assets is object[])
            {
                foreach (var o in (object[])assets)
                {
                    var a = o as Dictionary<string, object>;
                    string name = Str(a, "name") ?? "";
                    if (!name.StartsWith(AssetPrefix, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    r.AssetName = name;
                    r.AssetUrl = Str(a, "browser_download_url");
                    long size; long.TryParse(Str(a, "size") ?? "0", out size); r.AssetSize = size;
                    string dg = Str(a, "digest");
                    if (dg != null && dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) r.Sha256 = dg.Substring(7).ToLowerInvariant();
                    break;
                }
            }
            return r;
        }

        static WebClient Client()
        {
            // 이 프로그램은 옛 방식으로 빌드되어 TLS 1.2를 직접 켜 주어야 GitHub에 접속됨
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var w = new WebClient { Encoding = Encoding.UTF8 };
            w.Headers[HttpRequestHeader.UserAgent] = "SaenggibuHelper/" + Program.Version;
            return w;
        }

        /// 최신 릴리즈 확인 (인터넷 필요)
        public static Release Fetch()
        {
            using (var w = Client())
            {
                w.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                try { return ParseRelease(w.DownloadString(ApiUrl)); }
                catch (WebException ex)
                {
                    var resp = ex.Response as HttpWebResponse;
                    if (resp != null && resp.StatusCode == HttpStatusCode.NotFound)
                        throw new Exception("업데이트 정보를 찾지 못했습니다.\r\n(저장소가 비공개이거나 아직 릴리즈가 없습니다.)");
                    if (resp != null && resp.StatusCode == HttpStatusCode.Forbidden)
                        throw new Exception("잠시 뒤에 다시 확인해 주세요.\r\n(GitHub 확인 횟수 제한)");
                    throw new Exception("인터넷에 연결되어 있는지 확인해 주세요.\r\n(" + ex.Message + ")");
                }
            }
        }

        /// 설치 파일로 설치된 프로그램이면 설치 폴더, 아니면(압축 파일로 쓰는 중) null
        public static string InstalledDir()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(UninstKey))
                {
                    string dir = k == null ? null : k.GetValue("InstallLocation") as string;
                    if (string.IsNullOrEmpty(dir)) return null;
                    string a = Path.GetFullPath(dir).TrimEnd('\\');
                    string b = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
                    return a.Equals(b, StringComparison.OrdinalIgnoreCase) ? a : null;
                }
            }
            catch { return null; }
        }

        /// 업데이트할 곳. 설치판이면 설치 폴더, 설치 없이 쓰는 폴더면 그 폴더(portable = true),
        /// 그 폴더를 덮어쓸 수 없으면(압축 파일 안에서 바로 실행, 쓰기 막힘) null = 이 컴퓨터에 설치판으로 설치
        public static string Target(out bool portable)
        {
            portable = false;
            var inst = InstalledDir();
            if (inst != null) return inst;
            try
            {
                string here = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
                string temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\');
                if (here.StartsWith(temp, StringComparison.OrdinalIgnoreCase)) return null;
                if (!File.Exists(Path.Combine(here, "SaenggibuHelper.exe")) || !CanWrite(here)) return null;
                portable = true;
                return here;
            }
            catch { return null; }
        }

        static bool CanWrite(string dir)
        {
            try
            {
                string f = Path.Combine(dir, ".update_check_" + Process.GetCurrentProcess().Id);
                File.WriteAllText(f, "");
                File.Delete(f);
                return true;
            }
            catch { return false; }
        }

        public static string Sha256File(string path)
        {
            using (var sha = SHA256.Create())
            using (var f = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        /// 설치 파일 내려받기 + 크기·해시 확인. 내려받은 파일 경로를 돌려줌
        public static async Task<string> Download(Release r, Action<int> progress)
        {
            string dir = Path.Combine(Path.GetTempPath(), "SaenggibuHelper_update");
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir, "*.exe")) { try { File.Delete(old); } catch { } }
            string path = Path.Combine(dir, r.AssetName);
            using (var w = Client())
            {
                w.DownloadProgressChanged += (s, e) => { if (progress != null) progress(e.ProgressPercentage); };
                await w.DownloadFileTaskAsync(new Uri(r.AssetUrl), path);
            }
            long len = new FileInfo(path).Length;
            if (r.AssetSize > 0 && len != r.AssetSize) throw new Exception("내려받은 파일 크기가 맞지 않습니다. 다시 시도해 주세요.");
            if (r.Sha256 != null && Sha256File(path) != r.Sha256) throw new Exception("내려받은 파일이 손상되었습니다. 다시 시도해 주세요.");
            return path;
        }

        /// 설치 파일 실행: 이 프로그램이 끝나기를 기다렸다가 덮어 설치하고 다시 실행함
        public static void StartInstaller(string setupPath, string dir, bool portable)
        {
            string args = "/update /wait=" + Process.GetCurrentProcess().Id + (dir != null ? " \"/dir=" + dir + "\"" : "") + (portable && dir != null ? " /portable" : "");
            Process.Start(new ProcessStartInfo(setupPath, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(setupPath) });
        }

        public static void OpenPage(string url)
        {
            try { Process.Start(new ProcessStartInfo(string.IsNullOrEmpty(url) ? PageUrl : url) { UseShellExecute = true }); } catch { }
        }
    }

    /// 업데이트 확인 화면
    public class UpdateForm : Form
    {
        readonly Action beforeInstall;   // 자료 저장·백업
        Updater.Release rel;
        string target;
        bool portable;
        Label lbNow, lbStatus;
        TextBox tbNotes;
        ProgressBar bar;
        RoundButton btnUpdate, btnPage, btnClose;
        public bool InstallerStarted;
        public bool UpdateOffered;      // [지금 업데이트]를 보여 줌

        public UpdateForm(Action beforeInstall, bool check = true)
        {
            this.beforeInstall = beforeInstall;
            Ui.Form(this, "업데이트 확인", 580, 460);
            MinimizeBox = false; MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(20), Ui.S(16), Ui.S(20), Ui.S(12)) };
            lbNow = Ui.Lbl("지금 버전 " + Program.Version, 12f, true, Ui.Ink);
            lbNow.Dock = DockStyle.Top; lbNow.AutoSize = false; lbNow.Height = Ui.S(30);
            lbStatus = Ui.Lbl("새 버전을 확인하는 중입니다…", 10.5f, false, Ui.Muted);
            lbStatus.Dock = DockStyle.Top; lbStatus.AutoSize = false; lbStatus.Height = Ui.S(70);
            lbStatus.Padding = new Padding(0, Ui.S(4), 0, Ui.S(4));
            tbNotes = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(0xF7, 0xF8, 0xFA),
                BorderStyle = BorderStyle.FixedSingle, Font = Ui.F(9.5f), Visible = false,
            };
            bar = new ProgressBar { Dock = DockStyle.Bottom, Height = Ui.S(8), Visible = false };

            btnUpdate = Ui.Btn("지금 업데이트", async (s, e) => await DoUpdate(), true);
            btnPage = Ui.Btn("릴리즈 화면 열기", (s, e) => Updater.OpenPage(rel == null ? null : rel.Url), BtnKind.Ghost, 34);
            btnClose = Ui.Btn("닫기", (s, e) => Close());
            btnUpdate.Visible = false;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, BackColor = Ui.Surface };
            buttons.Controls.AddRange(new Control[] { btnPage, btnClose, btnUpdate });
            var foot = new Panel { Dock = DockStyle.Bottom, Height = Ui.S(54), BackColor = Ui.Surface, Padding = new Padding(0, Ui.S(12), 0, 0) };
            foot.Controls.Add(buttons);

            card.Controls.Add(tbNotes);
            card.Controls.Add(bar);
            card.Controls.Add(lbStatus);
            card.Controls.Add(lbNow);
            card.Controls.Add(foot);
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(16)), BackColor = Ui.Bg };
            body.Controls.Add(card);
            Controls.Add(body);
            CancelButton = btnClose;
            if (check) Shown += async (s, e) => await Check();
        }

        async Task Check()
        {
            Updater.Release r;
            try
            {
                r = await Task.Run(() => Updater.Fetch());
            }
            catch (Exception ex)
            {
                lbStatus.Text = ex.Message; lbStatus.ForeColor = Ui.Warn;
                return;
            }
            ShowRelease(r);
        }

        /// 확인한 릴리즈를 화면에 보여 줌 (시험에서도 씀)
        public void ShowRelease(Updater.Release r)
        {
            rel = r;
            if (rel.Ver == null) { lbStatus.Text = "릴리즈 버전을 읽지 못했습니다: " + rel.Tag; lbStatus.ForeColor = Ui.Warn; return; }
            if (!Updater.IsNewer(rel, Program.Version))
            {
                lbStatus.Text = "최신 버전을 쓰고 있습니다. (최신: " + rel.Ver + ")";
                lbStatus.ForeColor = Ui.Good;
                return;
            }
            tbNotes.Text = (rel.Name ?? rel.Tag) + "\r\n\r\n" + (rel.Notes ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            tbNotes.Visible = true;
            if (rel.AssetUrl == null)
            {
                lbStatus.Text = "새 버전 " + rel.Ver + "이 있지만 설치 파일이 없습니다. 릴리즈 화면에서 확인해 주세요.";
                lbStatus.ForeColor = Ui.CautionInk;
                return;
            }
            target = Updater.Target(out portable);
            string how = target == null
                ? "이 폴더는 바꿀 수 없어서, 이 컴퓨터에 설치판으로 설치한 뒤 실행합니다."
                : portable ? "지금 쓰는 폴더의 프로그램 파일을 새 버전으로 바꾼 뒤 다시 실행합니다."
                : "내려받아 설치한 뒤 다시 실행합니다.";
            lbStatus.Text = "새 버전 " + rel.Ver + "이 있습니다. [지금 업데이트]를 누르면 " + how + "\r\n작성한 자료는 그대로 남고, 업데이트 전에 한 번 백업합니다.";
            lbStatus.ForeColor = Ui.AccentInk;
            btnUpdate.Text = "지금 업데이트 (" + rel.Ver + ")";
            btnUpdate.Visible = true;
            UpdateOffered = true;
            AcceptButton = btnUpdate;
            ActiveControl = btnUpdate;
        }

        async Task DoUpdate()
        {
            btnUpdate.Enabled = false; btnClose.Enabled = false;
            bar.Visible = true; bar.Value = 0;
            lbStatus.ForeColor = Ui.Muted;
            lbStatus.Text = "내려받는 중입니다…";
            try
            {
                string path = await Updater.Download(rel, p => { try { BeginInvoke(new Action(() => bar.Value = Math.Max(0, Math.Min(100, p)))); } catch { } });
                lbStatus.Text = "자료를 저장하고 백업하는 중입니다…";
                if (beforeInstall != null) beforeInstall();
                Updater.StartInstaller(path, target, portable);
                InstallerStarted = true;
                lbStatus.Text = "업데이트를 시작합니다. 프로그램이 잠시 닫혔다가 다시 열립니다.";
                Close();
            }
            catch (Exception ex)
            {
                lbStatus.Text = "업데이트하지 못했습니다: " + ex.Message + "\r\n[릴리즈 화면 열기]에서 설치 파일을 내려받아 직접 실행해도 됩니다.";
                lbStatus.ForeColor = Ui.Warn;
                btnUpdate.Enabled = true; btnClose.Enabled = true;
                bar.Visible = false;
            }
        }
    }
}
