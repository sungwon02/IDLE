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

        /// <summary>
        /// 움직이는 연출을 멈춘 장면으로 찍는다 (비평 3·5·6번): 엽전이 날아가는 중(fx_coins), 원 칸 옆 증가량(fx_gain),
        /// 강화한 줄의 금테·"+1"(fx_upgrade), 보스 등장 배너(fx_boss_banner), 보스 체력 잔상(fx_boss_hit).
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureEffects()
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

            var s = root.Session;
            s.DevAddWon(5000);
            s.Buy(StatId.Atk, BuyAmount.Ten);
            s.Buy(StatId.Hp, BuyAmount.Ten);
            s.Player.AutoBoss = false;
            for (int i = 0; i < 40; i++) yield return null;   // 원 추가로 늘어난 숫자가 다 오를 때까지

            // 1) 처치 직후: 엽전이 날아가는 중, 2) 닿은 뒤: 원 칸 옆 "+N원"
            int kills = s.Battle.Kills;
            float end = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < end && s.Battle.Kills == kills) yield return null;
            Assert.Less(Time.realtimeSinceStartup, end, "처치가 일어나지 않음");
            yield return new WaitForSeconds(0.25f);
            Save(cam, rt, Path.Combine(outDir, "fx_coins.png"));
            yield return new WaitForSeconds(0.45f);
            Save(cam, rt, Path.Combine(outDir, "fx_gain.png"));
            yield return null;   // 그림 저장으로 길어진 프레임을 먼저 넘긴다 (패널 연출은 실제 시간으로 흐름)

            // 3) 강화: 그 줄의 금테·아이콘 튀기·"+1"·레벨 글씨 금색 (다음 프레임에 GameRoot가 이벤트를 처리한 직후)
            s.DevAddWon(1000);
            s.Buy(StatId.Atk, BuyAmount.One);
            yield return null;
            Save(cam, rt, Path.Combine(outDir, "fx_upgrade.png"));

            // 4) 보스 등장 배너, 5) 보스를 때린 직후: 체력 막대의 깎인 양 잔상
            s.Player.Farming = true;
            end = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < end && !(s.Battle.Phase == BattlePhase.Travel && s.Battle.NextIsBoss))
            {
                if (s.Battle.CanRequestBoss) s.RequestBoss();
                yield return null;
            }
            Assert.Less(Time.realtimeSinceStartup, end, "보스가 오지 않음");
            yield return new WaitForSeconds(0.2f);
            Save(cam, rt, Path.Combine(outDir, "fx_boss_banner.png"));
            end = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < end && !s.Battle.InBossFight) yield return null;
            double hp = s.Battle.Enemy != null ? s.Battle.Enemy.Hp : 0;
            while (Time.realtimeSinceStartup < end && s.Battle.InBossFight && s.Battle.Enemy.Hp >= hp) yield return null;
            Assert.Less(Time.realtimeSinceStartup, end, "보스를 때리지 못함");
            yield return new WaitForSeconds(0.1f);
            Save(cam, rt, Path.Combine(outDir, "fx_boss_hit.png"));

            cam.targetTexture = null;
            rt.Release();
        }

        /// <summary>2단계 탭 화면 (뽑기 10회 결과 · 장비 목록 · 도감 · 확률표)을 찍는다.</summary>
        [UnityTest]
        public IEnumerator CaptureStage2Tabs() => CaptureTabs("", Width, Height);

        /// <summary>
        /// 작은 화면에서 2단계 탭 (아이폰 SE 2·3세대 750×1334, 배율 2 → 논리 375×667, 상태 표시줄 20).
        /// 파일 이름 앞에 se_가 붙는다.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureStage2TabsSmall()
        {
            ScreenLayout.Override = (750, 1334, new Rect(0, 0, 750, 1334 - 20 * 2));
            return CaptureTabs("se_", 750, 1334);
        }

        /// <summary>
        /// 지원하는 가장 작은 화면에서 2단계 탭 (1080×1920, 배율 3 → 논리 360×640, 안전 영역 없음 — 02 §3.6의 최소 크기).
        /// 파일 이름 앞에 min_이 붙는다.
        /// </summary>
        [UnityTest]
        public IEnumerator CaptureStage2TabsMin()
        {
            ScreenLayout.Override = (1080, 1920, new Rect(0, 0, 1080, 1920));
            return CaptureTabs("min_", 1080, 1920);
        }

        IEnumerator CaptureTabs(string prefix, int width, int height)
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
            var rt = new RenderTexture(width, height, 24) { filterMode = FilterMode.Point };
            cam.targetTexture = rt;

            var s = root.Session;
            s.Player.Wallet.AddRubyFree(3000, "Test", DateTime.UtcNow);
            s.DevAddWon(50000);
            root.SelectTab(BottomTabBar.Gacha);
            yield return null;
            // 화면의 버튼을 누른 것과 같은 길: 뽑기 패널이 결과를 그리도록 10회 버튼을 직접 누른다
            var ten = GameObject.Find("Ten")?.GetComponent<UnityEngine.UI.Button>();
            Assert.IsNotNull(ten, "10회 뽑기 버튼 없음");
            ten.onClick.Invoke();
            for (int i = 0; i < 3; i++) yield return null;
            Save(cam, rt, Path.Combine(outDir, prefix + "tab_gacha.png"));

            for (int i = 0; i < 3; i++) s.Gacha(10);   // 합성할 거리를 만든다
            root.SelectTab(BottomTabBar.Equip);
            for (int i = 0; i < 3; i++) yield return null;
            Save(cam, rt, Path.Combine(outDir, prefix + "tab_equip.png"));

            root.SelectTab(BottomTabBar.Book);
            for (int i = 0; i < 3; i++) yield return null;
            Save(cam, rt, Path.Combine(outDir, prefix + "tab_book.png"));
            // 도감 맨 아래 (첫 등록 루비 각주가 줄바꿈되는지)
            var bookScroll = GameObject.Find("CollectionPanel")?.GetComponentInChildren<UnityEngine.UI.ScrollRect>();
            Assert.IsNotNull(bookScroll, "도감 스크롤 없음");
            bookScroll.verticalNormalizedPosition = 0f;
            for (int i = 0; i < 3; i++) yield return null;
            Save(cam, rt, Path.Combine(outDir, prefix + "tab_book_end.png"));

            // 확률표 창 (48종 확률 표)
            root.SelectTab(BottomTabBar.Gacha);
            yield return null;
            var rates = GameObject.Find("RatesButton")?.GetComponent<UnityEngine.UI.Button>();
            Assert.IsNotNull(rates, "확률표 버튼 없음");
            rates.onClick.Invoke();
            for (int i = 0; i < 3; i++) yield return null;
            Save(cam, rt, Path.Combine(outDir, prefix + "tab_rates.png"));

            cam.targetTexture = null;
            rt.Release();
        }

        /// <summary>장착한 무기에 따라 바뀌는 용사 (D78·D81): 검·도끼·망치·대검을 하나씩 장착해 전투 화면을 찍는다.</summary>
        [UnityTest]
        public IEnumerator CaptureHeroWeapons()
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

            var s = root.Session;
            root.SelectTab(BottomTabBar.Equip);
            foreach (var (grade, step) in new[] { (1, 4), (2, 3), (4, 2), (5, 1) })
            {
                int index = EquipmentCatalog.Index(EquipSlot.Weapon, grade, step);
                s.Equipment.Add(index);
                Assert.IsTrue(s.Equip(index), "장착 실패: " + EquipmentCatalog.Id(index));
                for (int i = 0; i < 3; i++) yield return null;
                Save(cam, rt, Path.Combine(outDir, $"hero_{EquipmentCatalog.Id(index)}.png"));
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
