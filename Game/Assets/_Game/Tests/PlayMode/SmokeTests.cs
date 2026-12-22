using System.Collections;
using System.IO;
using IdleGame.Domain;
using IdleGame.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace IdleGame.Tests
{
    /// <summary>
    /// Main 씬을 실제로 띄워 몇 초 돌린다 (전투 루프 확인, 02_tech_design §3.7).
    /// 오류 로그가 하나라도 나오면 테스트 프레임워크가 실패로 처리한다. 화면이 맞게 보이는지는 시뮬레이터·실기기로 따로 본다.
    /// </summary>
    public class SmokeTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "idle-playmode-" + System.Guid.NewGuid().ToString("N"));
            GameRoot.SaveDirectoryOverride = dir;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameRoot.SaveDirectoryOverride = null;
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [UnityTest]
        public IEnumerator MainScene_FightsEarnsAndSaves()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            var root = Object.FindFirstObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot 없음");
            Assert.IsNotNull(root.Session, "게임 시작 실패");
            Assert.IsTrue(File.Exists(Path.Combine(dir, "save.json")), "새 게임 저장 파일 없음");

            Time.timeScale = 4f;
            float end = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < end) yield return null;

            var s = root.Session;
            Assert.Greater(s.Player.Wallet.Won.Value, 0, "몬스터를 잡지 못함");

            // 강화 → 저장
            s.DevAddWon(1000);
            Assert.IsTrue(s.Buy(StatId.Atk, BuyAmount.Max));
            yield return null;
            root.SaveNow();
            var loaded = new IdleGame.Infrastructure.LocalJsonSaveRepository(dir).Load();
            Assert.IsNotNull(loaded.Data);
            Assert.AreEqual(s.LevelOf(StatId.Atk), loaded.Data.WonStats["atk"]);
        }

        /// <summary>D78: 무기를 장착하면 전투 화면의 용사가 그 무기를 든 시트로 바뀐다 (무기가 없으면 기본 칼).</summary>
        [UnityTest]
        public IEnumerator MainScene_EquippedWeapon_ChangesHeroSheet()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            var root = Object.FindFirstObjectByType<GameRoot>();
            Assert.IsNotNull(root?.Session, "게임 시작 실패");
            var hero = GameObject.Find("Hero")?.GetComponent<SpriteRenderer>();
            Assert.IsNotNull(hero, "용사 스프라이트 없음");
            StringAssert.Contains("hero_v2_anim_sheet", hero.sprite.name, "장착한 무기가 없으면 기본 칼");

            var s = root.Session;
            foreach (var (grade, step, file) in new[] { (2, 3, "hero_v2_epic_3_sheet"), (5, 1, "hero_v2_transcend_1_sheet") })
            {
                int index = EquipmentCatalog.Index(EquipSlot.Weapon, grade, step);
                s.Equipment.Add(index);
                Assert.IsTrue(s.Equip(index), "장착 실패: " + EquipmentCatalog.Id(index));
                yield return null;
                yield return null;
                StringAssert.Contains(file, hero.sprite.name, "장착한 무기를 든 그림이 아님");
            }
        }

        /// <summary>D76: 실제 시작 경로(GameRoot)가 읽지 못한 저장을 보관한 뒤 새 게임을 저장하는지.</summary>
        [UnityTest]
        public IEnumerator MainScene_UnreadableSave_IsKeptAndNewGameSaved()
        {
            Directory.CreateDirectory(dir);
            var future = new SaveData { SaveVersion = SaveData.CurrentVersion + 1 };
            string text = IdleGame.Infrastructure.LocalJsonSaveRepository.Serialize(future);
            File.WriteAllText(Path.Combine(dir, "save.json"), text);

            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            var root = Object.FindFirstObjectByType<GameRoot>();
            Assert.IsNotNull(root, "GameRoot 없음");
            Assert.IsNotNull(root.Session, "게임 시작 실패");
            Assert.AreEqual(1, root.Session.Player.CurrentStage, "새 게임이 아님");
            string keptRoot = Path.Combine(dir, IdleGame.Infrastructure.LocalJsonSaveRepository.UnreadableFolderName);
            var folders = Directory.GetDirectories(keptRoot);
            Assert.AreEqual(1, folders.Length);
            Assert.AreEqual(text, File.ReadAllText(Path.Combine(folders[0], "save.json")));
            Assert.IsTrue(File.Exists(Path.Combine(dir, "save.json")), "새 게임 저장 없음");
            Assert.AreNotEqual(text, File.ReadAllText(Path.Combine(dir, "save.json")));
        }
    }
}
