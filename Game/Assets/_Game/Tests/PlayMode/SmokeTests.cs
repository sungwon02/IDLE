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
    }
}
