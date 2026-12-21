using System;
using System.Collections.Generic;
using System.Globalization;
using IdleGame.Core;

namespace IdleGame.Domain
{
    /// <summary>
    /// 저장 파일 내용 (02_tech_design §3.3). 원은 문자열로 저장한다 (§3.4).
    /// 필드를 바꾸면 SaveVersion을 올리고 변환 함수(LocalJsonSaveRepository.Migrate)를 추가한다.
    /// v1: 1단계. v2 (2단계, 2026-12-22): 장비(가진 장비·강화·도감·장착·뽑기 천장) 추가 — v1 저장은 빈 장비로 읽는다.
    /// </summary>
    public sealed class SaveData
    {
        public const int CurrentVersion = 2;

        public int SaveVersion = CurrentVersion;
        public string LastSavedUtc;
        public WalletSave Wallet = new WalletSave();
        public CharacterSave Character = new CharacterSave();
        public Dictionary<string, int> WonStats = new Dictionary<string, int>();
        public Dictionary<string, int> SpStats = new Dictionary<string, int>();
        public StageSave Stage = new StageSave();
        public List<WalletLogSave> WalletLog = new List<WalletLogSave>();
        public EquipmentSave Equipment = new EquipmentSave();
    }

    /// <summary>장비 (v2). 장비는 이름(id, 예: "weapon.rare.3")으로 저장해 번호 순서가 바뀌어도 깨지지 않게 한다.</summary>
    public sealed class EquipmentSave
    {
        public Dictionary<string, ItemSave> Items = new Dictionary<string, ItemSave>();
        public string Weapon;
        public string Armor;
        public int GachaPity;
    }

    public sealed class ItemSave
    {
        public int Count;
        public int Level;
        public bool Registered;
    }

    public sealed class WalletSave
    {
        public string Won = "0";
        public long RubyFree;
        public long RubyPaid;
    }

    public sealed class CharacterSave
    {
        public int Level = 1;
        public double Exp;
        public int SpUnspent;
    }

    public sealed class StageSave
    {
        public int HighestCleared;
        public int Current = 1;
        public bool Farming;
        public bool AutoBoss = true;
    }

    public sealed class WalletLogSave
    {
        public string Utc;
        public string Currency;
        public double Delta;
        public string Reason;
    }

    public enum SaveSource
    {
        None,
        Main,
        Temp,
        Backup,
    }

    public sealed class SaveLoadResult
    {
        /// <summary>읽은 저장 (없거나 모두 손상이면 null → 새 게임).</summary>
        public SaveData Data;
        public SaveSource Source;
        /// <summary>읽지 못한 파일과 이유.</summary>
        public List<string> Problems = new List<string>();
        /// <summary>있는데 읽지 못한 저장 파일을 옮겨 보관한 폴더 (D76). 옮긴 파일이 없으면 null.</summary>
        public string KeptUnreadableIn;
        /// <summary>보관한 파일 이름 (save.json·save.tmp·save.bak 중).</summary>
        public List<string> KeptFiles = new List<string>();
    }

    /// <summary>저장소. 지금은 기기 안 파일, 나중에 서버 (02_tech_design §3.3).</summary>
    public interface ISaveRepository
    {
        SaveLoadResult Load();
        void Save(SaveData data);
    }

    /// <summary>PlayerState ↔ SaveData. 읽을 때 범위를 벗어난 값은 바로잡는다.</summary>
    public static class SaveMapper
    {
        public static SaveData ToSave(PlayerState p, DateTime utc)
        {
            var d = new SaveData { LastSavedUtc = FormatUtc(utc) };
            d.Wallet.Won = p.Wallet.Won.ToSaveString();
            d.Wallet.RubyFree = p.Wallet.RubyFree;
            d.Wallet.RubyPaid = p.Wallet.RubyPaid;
            d.Character.Level = p.Level;
            d.Character.Exp = p.Exp;
            d.Character.SpUnspent = p.SpUnspent;
            for (int i = 0; i < StatKeys.WonCount; i++) d.WonStats[StatKeys.Key((StatId)i)] = p.WonStatLevels[i];
            for (int i = 0; i < StatKeys.SpCount; i++) d.SpStats[StatKeys.Key((SpStatId)i)] = p.SpLevels[i];
            d.Stage.HighestCleared = p.HighestCleared;
            d.Stage.Current = p.CurrentStage;
            d.Stage.Farming = p.Farming;
            d.Stage.AutoBoss = p.AutoBoss;
            foreach (var e in p.Wallet.Log)
            {
                d.WalletLog.Add(new WalletLogSave
                {
                    Utc = FormatUtc(e.Utc), Currency = e.Currency, Delta = e.Delta, Reason = e.Reason,
                });
            }

            var inv = p.Equipment;
            for (int i = 0; i < EquipmentCatalog.Count; i++)
            {
                if (!inv.Registered[i] && inv.Count[i] == 0 && inv.Level[i] == 0) continue;
                d.Equipment.Items[EquipmentCatalog.Id(i)] = new ItemSave { Count = inv.Count[i], Level = inv.Level[i], Registered = inv.Registered[i] };
            }
            d.Equipment.Weapon = IdOrNull(inv.Equipped(EquipSlot.Weapon));
            d.Equipment.Armor = IdOrNull(inv.Equipped(EquipSlot.Armor));
            d.Equipment.GachaPity = inv.GachaPity;
            return d;
        }

        static string IdOrNull(int index) => index >= 0 ? EquipmentCatalog.Id(index) : null;

        /// <summary>장비를 되살린다. 모르는 이름은 건너뛰고, 수량·레벨·천장 횟수는 범위 안으로 바로잡는다.</summary>
        static void RestoreEquipment(EquipmentSave e, BalanceConfig cfg, Inventory inv)
        {
            if (e == null) return;
            if (e.Items != null)
            {
                foreach (var kv in e.Items)
                {
                    if (kv.Value == null || !EquipmentCatalog.TryParse(kv.Key, out int i)) continue;
                    inv.Count[i] = Math.Max(0, kv.Value.Count);
                    inv.Level[i] = Math.Max(0, Math.Min(kv.Value.Level, cfg.Equipment.MaxLevel));
                    inv.Registered[i] = kv.Value.Registered || inv.Count[i] > 0;   // 가진 장비는 등록된 것
                }
            }
            inv.RestoreEquipped(EquipSlot.Weapon, EquipmentCatalog.TryParse(e.Weapon, out int w) ? w : -1);
            inv.RestoreEquipped(EquipSlot.Armor, EquipmentCatalog.TryParse(e.Armor, out int a) ? a : -1);
            int pity = cfg.Equipment.Gacha.PityCount;
            inv.GachaPity = Math.Max(0, pity > 0 ? Math.Min(e.GachaPity, pity - 1) : e.GachaPity);
        }

        public static PlayerState FromSave(SaveData d, BalanceConfig cfg)
        {
            var p = new PlayerState();

            var w = d.Wallet ?? new WalletSave();
            var log = new List<WalletLogEntry>();
            if (d.WalletLog != null)
            {
                foreach (var e in d.WalletLog)
                {
                    if (e == null) continue;
                    log.Add(new WalletLogEntry { Utc = ParseUtc(e.Utc), Currency = e.Currency, Delta = e.Delta, Reason = e.Reason });
                }
            }
            p.Wallet.Restore(Won.FromSaveString(w.Won), w.RubyFree, w.RubyPaid, log);

            var c = d.Character ?? new CharacterSave();
            p.Level = Math.Max(1, c.Level);
            p.Exp = double.IsNaN(c.Exp) || double.IsInfinity(c.Exp) || c.Exp < 0 ? 0 : c.Exp;
            p.SpUnspent = Math.Max(0, c.SpUnspent);

            if (d.WonStats != null)
            {
                foreach (var kv in d.WonStats)
                {
                    if (!StatKeys.TryParse(kv.Key, out StatId id)) continue;
                    var def = cfg.WonStat(id);
                    int lv = Math.Max(0, kv.Value);
                    if (def.HasMax) lv = Math.Min(lv, def.MaxLevel);
                    p.WonStatLevels[(int)id] = lv;
                }
            }
            if (d.SpStats != null)
            {
                foreach (var kv in d.SpStats)
                {
                    if (StatKeys.TryParse(kv.Key, out SpStatId id)) p.SpLevels[(int)id] = Math.Max(0, kv.Value);
                }
            }

            var s = d.Stage ?? new StageSave();
            p.HighestCleared = Math.Max(0, s.HighestCleared);
            p.CurrentStage = Math.Max(1, Math.Min(s.Current, p.HighestCleared + 1));
            p.Farming = s.Farming;
            p.AutoBoss = s.AutoBoss;
            RestoreEquipment(d.Equipment, cfg, p.Equipment);
            return p;
        }

        public static string FormatUtc(DateTime t)
        {
            var u = t.Kind == DateTimeKind.Local ? t.ToUniversalTime() : DateTime.SpecifyKind(t, DateTimeKind.Utc);
            return u.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        public static DateTime ParseUtc(string s) =>
            DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var t)
                ? t
                : DateTime.MinValue;
    }
}
