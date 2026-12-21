using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using IdleGame.Domain;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace IdleGame.Infrastructure
{
    /// <summary>
    /// 기기 안 JSON 저장 (02_tech_design §3.3).
    /// 파일: save.json(현재) · save.bak(바로 전) · save.tmp(쓰는 중) · save.corrupt(손상돼 밀려난 파일, 확인용).
    /// 안전한 쓰기: save.tmp에 쓰기 → 다시 읽어 검증 → 현재 파일을 save.bak으로 → save.tmp를 save.json으로.
    /// 도중에 꺼져도 save.json · save.tmp · save.bak 중 검증을 통과하는 것을 이 순서로 읽는다.
    /// 손상 감지: payload의 SHA-256을 함께 저장한다 (조작 방지가 아니라 깨진 파일을 알아보는 용도).
    /// 게임 시작은 LoadForStart: 있는데 읽지 못한 저장 파일은 unreadable/&lt;UTC 시각&gt;/로 옮겨 보관한다 (D76).
    /// </summary>
    public sealed class LocalJsonSaveRepository : ISaveRepository
    {
        public const int FormatVersion = 1;
        public const string UnreadableFolderName = "unreadable";

        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        readonly string directory;

        public LocalJsonSaveRepository(string directory)
        {
            this.directory = directory;
        }

        public string MainPath => Path.Combine(directory, "save.json");
        public string TempPath => Path.Combine(directory, "save.tmp");
        public string BackupPath => Path.Combine(directory, "save.bak");
        public string CorruptPath => Path.Combine(directory, "save.corrupt");

        public SaveLoadResult Load()
        {
            var result = new SaveLoadResult();
            TryLoad(MainPath, SaveSource.Main, result);
            if (result.Data == null) TryLoad(TempPath, SaveSource.Temp, result);
            if (result.Data == null) TryLoad(BackupPath, SaveSource.Backup, result);
            return result;
        }

        /// <summary>
        /// 게임을 시작할 때 쓴다 (D76). Load()와 같지만, 있는데 읽지 못한 저장 파일(save.json·save.tmp·save.bak)을
        /// unreadable/&lt;UTC 시각&gt;/ 폴더로 옮겨 보관한다. 손상된 파일, 더 새 버전 앱이 만든 파일, 읽기 오류 모두 해당한다.
        /// 그래서 이어지는 저장(새 게임이든 백업에서 이어가든)이 그 파일을 덮거나 지우지 않는다.
        /// 파일마다 한 번만 읽고, 그 결과로 시작할 저장과 옮길 파일을 함께 정한다 (두 번 읽으면 판정이 어긋날 수 있음).
        /// save.json·save.bak을 옮기지 못하면 예외를 그대로 던진다 — 지킬 수 없는 파일을 두고 새 게임을 저장해 덮어쓰지 않게.
        /// save.tmp는 옮기지 못해도 시작을 막지 않는다 (쓰다 만 임시 파일이고, 다음 저장이 어차피 덮는다).
        /// 보관한 파일은 자동으로 다시 읽지 않는다 (수동 복구만, D76).
        /// </summary>
        public SaveLoadResult LoadForStart(DateTime utc)
        {
            var result = new SaveLoadResult();
            var unreadable = new List<string>();
            foreach (var (path, source) in new[] { (MainPath, SaveSource.Main), (TempPath, SaveSource.Temp), (BackupPath, SaveSource.Backup) })
            {
                if (!File.Exists(path)) continue;
                string error;
                SaveData data;
                try
                {
                    if (!TryParse(File.ReadAllText(path, Utf8NoBom), out data, out error)) data = null;
                }
                catch (Exception e)
                {
                    data = null;
                    error = e.Message;
                }
                if (data != null)
                {
                    if (result.Data == null)
                    {
                        result.Data = data;
                        result.Source = source;
                    }
                }
                else
                {
                    result.Problems.Add(Path.GetFileName(path) + ": " + error);
                    unreadable.Add(path);
                }
            }
            if (unreadable.Count > 0) Keep(unreadable, utc, result);
            return result;
        }

        void Keep(List<string> unreadable, DateTime utc, SaveLoadResult result)
        {
            string folder = UniqueFolder(Path.Combine(directory, UnreadableFolderName,
                utc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)));
            bool created = false;
            foreach (var path in unreadable)
            {
                try
                {
                    if (!created)
                    {
                        Directory.CreateDirectory(folder);
                        created = true;
                    }
                    File.Move(path, Path.Combine(folder, Path.GetFileName(path)));
                    result.KeptFiles.Add(Path.GetFileName(path));
                }
                catch (Exception e) when (path == TempPath)
                {
                    result.Problems.Add("save.tmp 보관 실패 (무시하고 시작): " + e.Message);
                }
            }
            if (result.KeptFiles.Count > 0) result.KeptUnreadableIn = folder;
            else if (created) TryDeleteEmptyFolder(folder);
        }

        static void TryDeleteEmptyFolder(string folder)
        {
            try
            {
                if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            }
            catch (Exception)
            {
                // 빈 폴더가 남아도 해는 없다
            }
        }

        static string UniqueFolder(string basePath)
        {
            string path = basePath;
            for (int n = 2; Directory.Exists(path) || File.Exists(path); n++) path = basePath + "-" + n;
            return path;
        }

        public void Save(SaveData data)
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(TempPath, Serialize(data), Utf8NoBom);
            if (!TryParse(File.ReadAllText(TempPath, Utf8NoBom), out _, out var error))
                throw new IOException("저장 파일 검증 실패: " + error);

            if (File.Exists(MainPath))
            {
                // 손상된 현재 파일이 정상 백업을 덮지 않게 따로 밀어 둔다
                bool mainOk = TryParse(File.ReadAllText(MainPath, Utf8NoBom), out _, out _);
                MoveReplacing(MainPath, mainOk ? BackupPath : CorruptPath);
            }
            File.Move(TempPath, MainPath);
        }

        void TryLoad(string path, SaveSource source, SaveLoadResult result)
        {
            if (!File.Exists(path)) return;
            string text;
            try
            {
                text = File.ReadAllText(path, Utf8NoBom);
            }
            catch (Exception e)
            {
                result.Problems.Add(Path.GetFileName(path) + ": " + e.Message);
                return;
            }
            if (TryParse(text, out var data, out var error))
            {
                result.Data = data;
                result.Source = source;
            }
            else
            {
                result.Problems.Add(Path.GetFileName(path) + ": " + error);
            }
        }

        static void MoveReplacing(string from, string to)
        {
            if (File.Exists(to)) File.Delete(to);
            File.Move(from, to);
        }

        public static string Serialize(SaveData data)
        {
            var payload = JToken.FromObject(data, JsonSetup.Serializer());
            var envelope = new JObject
            {
                ["format"] = FormatVersion,
                ["checksum"] = Sha256Hex(payload.ToString(Formatting.None)),
                ["payload"] = payload,
            };
            return envelope.ToString(Formatting.Indented);
        }

        public static bool TryParse(string text, out SaveData data, out string error)
        {
            data = null;
            error = null;
            try
            {
                JObject envelope;
                using (var sr = new StringReader(text))
                using (var reader = new JsonTextReader(sr))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    reader.FloatParseHandling = FloatParseHandling.Double;
                    envelope = JObject.Load(reader);
                }

                int format = envelope.Value<int?>("format") ?? 0;
                if (format != FormatVersion)
                {
                    error = "모르는 파일 형식 " + format;
                    return false;
                }
                string checksum = envelope.Value<string>("checksum");
                if (!(envelope["payload"] is JObject payload) || string.IsNullOrEmpty(checksum))
                {
                    error = "내용 없음";
                    return false;
                }
                if (!string.Equals(Sha256Hex(payload.ToString(Formatting.None)), checksum, StringComparison.OrdinalIgnoreCase))
                {
                    error = "체크섬 불일치 (파일 손상)";
                    return false;
                }

                int version = payload.Value<int?>("saveVersion") ?? 0;
                if (version < 1 || version > SaveData.CurrentVersion)
                {
                    error = "모르는 저장 버전 " + version;
                    return false;
                }
                Migrate(payload, version);

                data = payload.ToObject<SaveData>(JsonSetup.Serializer());
                if (data == null)
                {
                    error = "변환 실패";
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                error = e.GetType().Name + ": " + e.Message;
                data = null;
                return false;
            }
        }

        /// <summary>옛 버전 저장을 지금 버전으로 바꾼다. 버전을 올릴 때 여기에 단계별 변환을 추가한다.</summary>
        static void Migrate(JObject payload, int fromVersion)
        {
            // v1 → v2 (2단계): 장비가 새로 생겼다. v1에는 장비가 없으므로 빈 장비로 둔다 (equipment 칸이 없으면 기본값).
            var eq = payload["equipment"];
            if (fromVersion < 2 && (eq == null || eq.Type == JTokenType.Null)) payload["equipment"] = new JObject();
            payload["saveVersion"] = SaveData.CurrentVersion;
        }

        static string Sha256Hex(string s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Utf8NoBom.GetBytes(s));
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
