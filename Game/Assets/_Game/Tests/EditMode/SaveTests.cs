using System;
using System.IO;
using IdleGame.Core;
using IdleGame.Domain;
using IdleGame.Infrastructure;
using NUnit.Framework;

namespace IdleGame.Tests
{
    /// <summary>저장·불러오기·손상 복구 (02_tech_design §3.3).</summary>
    public class SaveTests
    {
        string dir;
        BalanceConfig cfg;
        LocalJsonSaveRepository repo;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "idle-save-test-" + Guid.NewGuid().ToString("N"));
            cfg = TestUtil.LoadBalance();
            repo = new LocalJsonSaveRepository(dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        PlayerState Sample(double won, int level)
        {
            var t = new DateTime(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc);
            var p = PlayerState.NewGame(cfg, t);
            p.Wallet.AddWon(won);
            p.Wallet.TrySpendWon(1, "WonStat:atk", t);
            p.Level = level;
            p.Exp = 12.25;
            p.SpUnspent = 2;
            p.WonStatLevels[(int)StatId.Atk] = 52;
            p.WonStatLevels[(int)StatId.CritRate] = 1000;
            p.SpLevels[(int)SpStatId.CritDmg] = 7;
            p.CurrentStage = 27;
            p.HighestCleared = 26;
            p.Farming = true;
            p.AutoBoss = false;
            return p;
        }

        [Test]
        public void RoundTrip_KeepsEverything()
        {
            var p = Sample(1.2345678901234567e40, 12);
            repo.Save(SaveMapper.ToSave(p, DateTime.UtcNow));
            var r = repo.Load();
            Assert.AreEqual(SaveSource.Main, r.Source);
            var q = SaveMapper.FromSave(r.Data, cfg);
            Assert.AreEqual(p.Wallet.Won.Value, q.Wallet.Won.Value);
            Assert.AreEqual(300, q.Wallet.RubyFree);
            Assert.AreEqual(12, q.Level);
            Assert.AreEqual(12.25, q.Exp);
            Assert.AreEqual(2, q.SpUnspent);
            Assert.AreEqual(52, q.WonStatLevels[(int)StatId.Atk]);
            Assert.AreEqual(1000, q.WonStatLevels[(int)StatId.CritRate]);
            Assert.AreEqual(7, q.SpLevels[(int)SpStatId.CritDmg]);
            Assert.AreEqual(27, q.CurrentStage);
            Assert.AreEqual(26, q.HighestCleared);
            Assert.IsTrue(q.Farming);
            Assert.IsFalse(q.AutoBoss);
            Assert.AreEqual(2, q.Wallet.Log.Count);
            Assert.AreEqual("WonStat:atk", q.Wallet.Log[1].Reason);
            Assert.AreEqual(new DateTime(2026, 12, 1, 9, 30, 0, DateTimeKind.Utc), q.Wallet.Log[1].Utc);
        }

        [Test]
        public void WonIsStoredAsString()
        {
            var p = Sample(Won.Cap, 1);
            string text = LocalJsonSaveRepository.Serialize(SaveMapper.ToSave(p, DateTime.UtcNow));
            StringAssert.Contains("\"won\": \"1E+52\"", text);
        }

        [Test]
        public void NoFile_IsNewGame()
        {
            var r = repo.Load();
            Assert.IsNull(r.Data);
            Assert.AreEqual(SaveSource.None, r.Source);
            Assert.AreEqual(0, r.Problems.Count);
        }

        [Test]
        public void CorruptMain_FallsBackToBackup_AndKeepsBackupOnNextSave()
        {
            repo.Save(SaveMapper.ToSave(Sample(100, 5), DateTime.UtcNow));
            repo.Save(SaveMapper.ToSave(Sample(200, 6), DateTime.UtcNow));
            Assert.IsTrue(File.Exists(repo.BackupPath));

            // 현재 파일 손상 (값을 바꿔 체크섬 불일치)
            string text = File.ReadAllText(repo.MainPath).Replace("\"level\": 6", "\"level\": 99");
            File.WriteAllText(repo.MainPath, text);

            var r = repo.Load();
            Assert.AreEqual(SaveSource.Backup, r.Source);
            Assert.AreEqual(5, r.Data.Character.Level);
            Assert.AreEqual(1, r.Problems.Count);
            StringAssert.Contains("체크섬", r.Problems[0]);

            // 다음 저장: 손상 파일은 save.corrupt로 밀리고, 정상 백업은 덮이지 않음
            repo.Save(SaveMapper.ToSave(Sample(300, 7), DateTime.UtcNow));
            Assert.IsTrue(File.Exists(repo.CorruptPath));
            Assert.AreEqual(7, repo.Load().Data.Character.Level);
            Assert.IsTrue(LocalJsonSaveRepository.TryParse(File.ReadAllText(repo.BackupPath), out var bak, out _));
            Assert.AreEqual(5, bak.Character.Level);
        }

        [Test]
        public void TruncatedMain_FallsBack()
        {
            repo.Save(SaveMapper.ToSave(Sample(100, 5), DateTime.UtcNow));
            repo.Save(SaveMapper.ToSave(Sample(200, 6), DateTime.UtcNow));
            string text = File.ReadAllText(repo.MainPath);
            File.WriteAllText(repo.MainPath, text.Substring(0, text.Length / 2));
            var r = repo.Load();
            Assert.AreEqual(SaveSource.Backup, r.Source);
        }

        [Test]
        public void CrashBetweenMoves_UsesTemp()
        {
            // 저장 도중 꺼짐: save.json은 save.bak으로 옮겨졌고 save.tmp만 남은 상태
            repo.Save(SaveMapper.ToSave(Sample(100, 5), DateTime.UtcNow));
            File.Move(repo.MainPath, repo.BackupPath);
            File.WriteAllText(repo.TempPath, LocalJsonSaveRepository.Serialize(SaveMapper.ToSave(Sample(200, 6), DateTime.UtcNow)));
            var r = repo.Load();
            Assert.AreEqual(SaveSource.Temp, r.Source);
            Assert.AreEqual(6, r.Data.Character.Level);
        }

        [Test]
        public void FutureVersion_IsRejected()
        {
            var d = SaveMapper.ToSave(Sample(100, 5), DateTime.UtcNow);
            d.SaveVersion = SaveData.CurrentVersion + 1;
            Assert.IsFalse(LocalJsonSaveRepository.TryParse(LocalJsonSaveRepository.Serialize(d), out _, out var error));
            StringAssert.Contains("버전", error);
        }

        [Test]
        public void OutOfRangeValues_AreFixedOnLoad()
        {
            var d = SaveMapper.ToSave(Sample(100, 5), DateTime.UtcNow);
            d.WonStats["critRate"] = 5000;
            d.WonStats["unknown"] = 3;
            d.Character.Level = -3;
            d.Stage.Current = 999;
            d.Stage.HighestCleared = 4;
            var p = SaveMapper.FromSave(d, cfg);
            Assert.AreEqual(1000, p.WonStatLevels[(int)StatId.CritRate]);
            Assert.AreEqual(1, p.Level);
            Assert.AreEqual(5, p.CurrentStage);
        }

        [Test]
        public void SessionAfterLoad_ContinuesFromSavedStage()
        {
            var p = Sample(100, 5);
            repo.Save(SaveMapper.ToSave(p, DateTime.UtcNow));
            var loaded = SaveMapper.FromSave(repo.Load().Data, cfg);
            var s = TestUtil.NewSession(cfg, loaded);
            Assert.AreEqual(27, s.Player.CurrentStage);
            Assert.AreEqual(BattlePhase.Travel, s.Battle.Phase);
            Assert.AreEqual(0, s.Battle.Kills);
            Assert.AreEqual(s.Stats.Hp, s.Battle.HeroHp, 1e-9);
        }
    }
}
