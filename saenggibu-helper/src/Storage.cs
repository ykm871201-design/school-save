// 저장, 자동 백업, 내보내기/가져오기
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Saenggibu
{
    public static class Storage
    {
        public static string DirOverride;   // 시험용: /data=폴더
        public static string Dir
        {
            get { return DirOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SaenggibuHelper"); }
        }
        public static string DataFile { get { return Path.Combine(Dir, "data.json"); } }
        public static string BackupDir { get { return Path.Combine(Dir, "backup"); } }
        public const int MaxBackups = 40;

        static JavaScriptSerializer Json()
        {
            var j = new JavaScriptSerializer();
            j.MaxJsonLength = int.MaxValue;
            j.RecursionLimit = 64;
            return j;
        }

        public static string ToJson(AppData d) { return Json().Serialize(d); }

        public static AppData FromJson(string json)
        {
            var d = Json().Deserialize<AppData>(json);
            if (d == null) throw new InvalidDataException("내용이 비어 있습니다.");
            d.EnsureDefaults();
            return d;
        }

        public static AppData Load(out bool isNew)
        {
            isNew = false;
            Directory.CreateDirectory(Dir);
            if (File.Exists(DataFile))
            {
                try { return FromJson(File.ReadAllText(DataFile, Encoding.UTF8)); }
                catch (Exception ex)
                {
                    // 손상된 파일은 따로 보관하고 가장 최근 백업으로 복구 시도
                    string bad = DataFile + ".broken_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    try { File.Copy(DataFile, bad, true); } catch { }
                    var last = ListBackups().FirstOrDefault();
                    if (last != null)
                    {
                        try { return FromJson(File.ReadAllText(last, Encoding.UTF8)); } catch { }
                    }
                    throw new InvalidDataException("자료 파일을 읽지 못했습니다: " + ex.Message + "\n원본은 " + bad + " 에 보관했습니다.");
                }
            }
            isNew = true;
            var nd = new AppData();
            nd.EnsureDefaults();
            return nd;
        }

        public static void Save(AppData d)
        {
            Directory.CreateDirectory(Dir);
            string tmp = DataFile + ".tmp";
            File.WriteAllText(tmp, ToJson(d), new UTF8Encoding(false));
            if (File.Exists(DataFile)) File.Replace(tmp, DataFile, null);
            else File.Move(tmp, DataFile);
        }

        /// 프로그램을 켤 때 하루 한 번 백업
        public static void DailyBackup()
        {
            if (!File.Exists(DataFile)) return;
            Directory.CreateDirectory(BackupDir);
            string today = DateTime.Now.ToString("yyyyMMdd");
            if (Directory.GetFiles(BackupDir, "data_" + today + "_*.json").Length > 0) return;
            Backup("auto");
        }

        public static string Backup(string tag)
        {
            if (!File.Exists(DataFile)) return null;
            Directory.CreateDirectory(BackupDir);
            string path = Path.Combine(BackupDir, "data_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + tag + ".json");
            File.Copy(DataFile, path, true);
            foreach (var old in ListBackups().Skip(MaxBackups)) { try { File.Delete(old); } catch { } }
            return path;
        }

        public static string[] ListBackups()
        {
            if (!Directory.Exists(BackupDir)) return new string[0];
            return Directory.GetFiles(BackupDir, "data_*.json").OrderByDescending(f => f).ToArray();
        }
    }
}
