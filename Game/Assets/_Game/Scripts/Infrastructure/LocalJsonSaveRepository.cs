using System;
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
    /// </summary>
    public sealed class LocalJsonSaveRepository : ISaveRepository
    {
        public const int FormatVersion = 1;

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
            // 지금은 버전 1뿐이라 할 일이 없다.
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
