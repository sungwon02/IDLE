using System;
using System.Collections;
using System.IO;
using IdleGame.Core;
using IdleGame.Domain;
using IdleGame.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace IdleGame.Tests
{
    /// <summary>
    /// 화면 확인용 스크린샷 (Windows에는 iOS 시뮬레이터가 없어서, 아이폰 크기 화면을 그림 파일로 뽑아 본다).
    /// 환경 변수 IDLE_SCREENSHOT_DIR가 있을 때만 찍고, 없으면 건너뛴다 (평소 테스트에는 영향 없음).
    /// 예: $env:IDLE_SCREENSHOT_DIR='C:\shots'; unity test <절대 경로>\Game --mode PlayMode --filter ScreenshotTests -o <절대 경로>
    /// 기기: iPhone 17 (1206×2622, 배율 3 → 논리 402×874, 안전 영역 위 62·아래 34).
    /// 찍는 것: main.png·boss.png (1장 전투·보스전), ch01~ch10.png (챕터마다 배경과 그 챕터 몬스터).
    /// </summary>
    public class ScreenshotTests
    {
        const int Width = 1206;
        const int Height = 2622;

        string saveDir;

        [SetUp]
        public void SetUp()
        {
            saveDir = Path.Combine(Path.GetTempPath(), "idle-shot-" + Guid.NewGuid().ToString("N"));
            GameRoot.SaveDirectoryOverride = saveDir;
            ScreenLayout.Override = (Width, Height, new Rect(0, 34 * 3, Width, Height - (62 + 34) * 3));
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            GameRoot.SaveDirectoryOverride = null;
            ScreenLayout.Override = null;
            if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
        }

        [UnityTest]
        public IEnumerator CaptureMainScreens()
        {
            string outDir = Environment.GetEnvironmentVariable("IDLE_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(outDir))
            {
                Assert.Ignore("IDLE_SCREENSHOT_DIR가 없어서 스크린샷을 건너뜀");
                yield break;
            }
            Directory.CreateDirectory(outDir);

            SceneManager.LoadScene("Main");
            yield return null;
            var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
            Assert.IsNotNull(root?.Session, "게임 시작 실패");
            var cam = Camera.main;
            var rt = new RenderTexture(Width, Height, 24) { filterMode = FilterMode.Point };
            cam.targetTexture = rt;

            // 몇 단계 강화한 상태로 전투를 잠깐 돌린다 (버튼·숫자가 보이게)
            var s = root.Session;
            s.DevAddWon(5000);
            s.Buy(StatId.Atk, BuyAmount.Ten);
            s.Buy(StatId.Hp, BuyAmount.Ten);
            s.Player.SpUnspent = 3;
            s.DevAddWon(800);
            Time.timeScale = 3f;
            float end = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Time.timeScale = 1f;
            yield return null;
            Save(cam, rt, Path.Combine(outDir, "main.png"));

            // 보스전 화면
            if (s.Battle.CanRequestBoss || true)
            {
                s.Player.Farming = true;
                s.RequestBoss();
                Time.timeScale = 3f;
                end = Time.realtimeSinceStartup + 6f;
                while (Time.realtimeSinceStartup < end && !s.Battle.InBossFight) yield return null;
                Time.timeScale = 1f;
                for (int i = 0; i < 20; i++) yield return null;
                Save(cam, rt, Path.Combine(outDir, "boss.png"));
            }

            cam.targetTexture = null;
            rt.Release();
        }

        /// <summary>챕터 10개의 전투 화면을 한 장씩 찍는다 (배경 그림이 게임에서 어떻게 보이는지 확인).</summary>
        [UnityTest]
        public IEnumerator CaptureChapterBackgrounds()
        {
            string outDir = Environment.GetEnvironmentVariable("IDLE_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(outDir))
            {
                Assert.Ignore("IDLE_SCREENSHOT_DIR가 없어서 스크린샷을 건너뜀");
                yield break;
            }
            Directory.CreateDirectory(outDir);

            SceneManager.LoadScene("Main");
            yield return null;
            var root = UnityEngine.Object.FindFirstObjectByType<GameRoot>();
            Assert.IsNotNull(root?.Session, "게임 시작 실패");
            var cam = Camera.main;
            var rt = new RenderTexture(Width, Height, 24) { filterMode = FilterMode.Point };
            cam.targetTexture = rt;

            // 어느 챕터 몬스터든 바로 쓰러뜨리게 아주 세게 만들고, 단계가 넘어가지 않게 자동 보스를 끈다
            var s = root.Session;
            s.DevAddWon(Won.Cap);
            s.Buy(StatId.Atk, BuyAmount.Max);
            s.Buy(StatId.Hp, BuyAmount.Max);
            s.Player.AutoBoss = false;
            int perChapter = s.Config.Stage.StagesPerChapter;

            for (int ch = 1; ch <= 10; ch++)
            {
                int stage = (ch - 1) * perChapter + 1;
                s.Player.CurrentStage = stage;
                s.Player.HighestCleared = stage - 1;

                // 몬스터 종류는 이동을 시작할 때 고른다: 지금 이동이 끝나고 → 다음 이동이 시작되고 → 그 몬스터가 도착하면 찍는다
                Time.timeScale = 3f;
                float end = Time.realtimeSinceStartup + 15f;
                while (Time.realtimeSinceStartup < end && s.Battle.Phase == BattlePhase.Travel) yield return null;
                while (Time.realtimeSinceStartup < end && s.Battle.Phase != BattlePhase.Travel) yield return null;
                while (Time.realtimeSinceStartup < end && s.Battle.Phase == BattlePhase.Travel) yield return null;
                Time.timeScale = 1f;
                Assert.Less(Time.realtimeSinceStartup, end, $"{ch}장 몬스터가 제때 나오지 않음");
                for (int i = 0; i < 3; i++) yield return null;
                Save(cam, rt, Path.Combine(outDir, $"ch{ch:00}.png"));
            }

            cam.targetTexture = null;
            rt.Release();
        }

        static void Save(Camera cam, RenderTexture rt, string path)
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            Debug.Log("[Screenshot] " + path);
        }
    }
}
