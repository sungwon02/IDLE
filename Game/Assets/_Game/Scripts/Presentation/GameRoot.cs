using System;
using System.Collections.Generic;
using System.IO;
using IdleGame.Core;
using IdleGame.Domain;
using IdleGame.Infrastructure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 게임 시작점 (Main 씬의 GameRoot 오브젝트). 데이터·저장을 읽고, 화면을 코드로 만들고, 매 프레임 규칙을 진행한다.
    /// 저장 시점 (02_tech_design §3.3): 강화·스테이지 클리어·레벨업 직후(1초에 한 번까지), 30초마다, 앱이 백그라운드로 갈 때.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        const float AutosaveSeconds = 30f;
        const float MinSaveGap = 1f;
        const float UiRefreshSeconds = 0.1f;

        /// <summary>테스트에서 저장 위치를 바꿀 때만 쓴다 (null이면 Application.persistentDataPath).</summary>
        public static string SaveDirectoryOverride;

        readonly List<GameEvent> events = new List<GameEvent>();
        readonly ITimeProvider time = new SystemTimeProvider();

        GameSession session;
        LocalJsonSaveRepository repo;
        ChapterArt chapters;
        ScreenLayout layout;
        Camera cam;

        GameObject world;
        GameObject uiRoot;
        BattleView battle;
        HudView hud;
        BattleOverlay overlay;
        UpgradePanel panel;
        GoalBar goal;
        BottomTabBar tabs;
        DevPanel dev;
        FloatingTexts floats;
        Banner banner;

        public GameSession Session => session;

        int screenWidth;
        int screenHeight;
        Rect safeArea;
        float lastSave;
        float uiTimer;
        bool resetting;
        string pendingNotice;

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;

            try
            {
                var balanceText = Resources.Load<TextAsset>("Balance/balance");
                if (balanceText == null) throw new InvalidOperationException("Resources/Balance/balance.json 없음");
                var cfg = BalanceLoader.Parse(balanceText.text);
                chapters = new ChapterArt();

                repo = new LocalJsonSaveRepository(SaveDirectoryOverride ?? Application.persistentDataPath);
                var loaded = repo.LoadForStart(time.UtcNow);
                foreach (var problem in loaded.Problems) Debug.LogWarning("[Save] 읽지 못함: " + problem);
                if (loaded.KeptUnreadableIn != null) Debug.LogWarning("[Save] 읽지 못한 저장 파일을 보관함: " + loaded.KeptUnreadableIn);
                PlayerState player;
                if (loaded.Data != null)
                {
                    player = SaveMapper.FromSave(loaded.Data, cfg);
                    Debug.Log($"[Save] 불러옴 ({loaded.Source}): 스테이지 {player.CurrentStage}, Lv.{player.Level}, 원 {player.Wallet.Won.ToShort()}");
                }
                else
                {
                    player = PlayerState.NewGame(cfg, time.UtcNow);
                    Debug.Log("[Save] 새 게임");
                }
                session = new GameSession(cfg, player, new SystemRandom(), time);

                cam = Camera.main;
                if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Ui.PanelColor;
                EnsureEventSystem();
                BuildViews();
                // D76: 읽지 못한 파일은 보관했고, 무엇으로 시작했는지 알린다. 가장 최근 저장(save.json)으로 이어가면
                // (쓰다 만 임시 파일·손상된 백업만 보관한 경우) 진행에 변화가 없으므로 알리지 않는다.
                if (loaded.KeptUnreadableIn != null && loaded.Source != SaveSource.Main)
                {
                    pendingNotice = loaded.Data == null
                        ? "저장을 읽지 못해 새로 시작해요\n<size=11>읽지 못한 파일은 따로 보관했어요</size>"
                        : "최근 저장을 읽지 못했어요\n<size=11>이전 저장으로 이어갑니다</size>";
                }

                if (loaded.Data == null) SaveNow();
                lastSave = Time.unscaledTime;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                ShowFatal(e.Message);
            }
        }

        void Update()
        {
            if (session == null) return;
            float dt = Time.deltaTime;

            if (Screen.width != screenWidth || Screen.height != screenHeight || Screen.safeArea != safeArea) BuildViews();

            // 시작 알림은 Unity 시작 화면이 끝난 뒤에 띄운다 (그 뒤에서 시간이 흘러 버리지 않게)
            if (pendingNotice != null && UnityEngine.Rendering.SplashScreen.isFinished)
            {
                banner.Show(pendingNotice, new Color32(255, 170, 90, 255), 6f);
                pendingNotice = null;
            }

            session.Tick(dt);
            events.Clear();
            session.DrainEvents(events);
            foreach (var e in events) battle.Handle(e);

            battle.Tick(dt);
            floats.Tick(dt);
            banner.Tick(dt);

            // 막대·위치는 매 프레임, 글씨는 0.1초마다 (매 프레임 문자열을 만들지 않게)
            uiTimer -= Time.unscaledDeltaTime;
            bool texts = uiTimer <= 0 || events.Count > 0;
            overlay.Refresh(texts);
            if (texts)
            {
                uiTimer = UiRefreshSeconds;
                hud.Refresh();
                goal.Refresh();
                panel.Refresh();
                dev?.Refresh();
            }

            float now = Time.unscaledTime;
            if ((session.SaveRequested && now - lastSave >= MinSaveGap) || now - lastSave >= AutosaveSeconds) SaveNow();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveNow();
        }

        void OnApplicationQuit() => SaveNow();

        public void SaveNow()
        {
            if (session == null || resetting) return;
            try
            {
                repo.Save(SaveMapper.ToSave(session.Player, time.UtcNow));
                session.SaveRequested = false;
            }
            catch (Exception e)
            {
                Debug.LogError("[Save] 저장 실패: " + e.Message);
            }
            lastSave = Time.unscaledTime;
        }

        /// <summary>테스트 메뉴: 저장을 지우고 새 게임으로 다시 시작.</summary>
        void ResetProgress()
        {
            resetting = true;
            foreach (var path in new[] { repo.MainPath, repo.TempPath, repo.BackupPath, repo.CorruptPath })
            {
                if (File.Exists(path)) File.Delete(path);
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        // ------------------------------------------------------------ 화면 만들기

        void BuildViews()
        {
            battle?.Destroy();
            if (world != null) Destroy(world);
            if (uiRoot != null) Destroy(uiRoot);

            screenWidth = Screen.width;
            screenHeight = Screen.height;
            safeArea = Screen.safeArea;
            layout = ScreenLayout.Current();
            layout.ApplyTo(cam);
            float w = layout.Width;

            world = new GameObject("World");

            uiRoot = new GameObject("UI", typeof(RectTransform));
            uiRoot.layer = 5;
            var canvas = uiRoot.AddComponent<Canvas>();
            if (ScreenLayout.Override.HasValue)
            {
                // 스크린샷용: 카메라가 UI까지 그림 파일(RenderTexture)로 그리게 한다 (ScreenshotTests)
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5;
                canvas.sortingOrder = 100;
            }
            else
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            canvas.pixelPerfect = true;
            var scaler = uiRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = layout.Scale;
            scaler.referencePixelsPerUnit = ScreenLayout.Ppu;
            uiRoot.AddComponent<GraphicRaycaster>();
            var rootRt = (RectTransform)uiRoot.transform;

            // 배경 판: 위(노치까지)는 어두운 띠 + 금색 선, 아래는 목표 줄·강화 패널을 감싸는 틀 (UI v1, 05_ui_design.md)
            var topBg = Ui.Box(rootRt, "TopBg", new Color32(12, 14, 22, 240));
            Ui.BottomLeft(topBg.rectTransform, 0, layout.BattleTop, w + 2, layout.Height - layout.BattleTop + 2);
            var topLine = Ui.Box(rootRt, "TopLine", new Color32(212, 150, 46, 255));
            Ui.BottomLeft(topLine.rectTransform, 0, layout.BattleTop, w + 2, 1);
            float tabTop = layout.SafeBottom + ScreenLayout.TabBarHeight;
            var bottomBg = UiSkin.Frame(rootRt, "BottomPanel", "panel");
            Ui.BottomLeft(bottomBg.rectTransform, -4, tabTop - 6, w + 8, layout.BattleBottom - tabTop + 8);

            // 월드와 같은 좌표를 쓰는 층 (체력 막대·떠오르는 글씨)
            var worldLayer = Ui.BottomLeft(Ui.Rect(rootRt, "WorldLayer"), 0, 0, w, layout.Height);

            // 안전 영역 안쪽
            float safeW = w - layout.SafeLeft - layout.SafeRight;
            var hudArea = Ui.BottomLeft(Ui.Rect(rootRt, "HudArea"), layout.SafeLeft, layout.BattleTop, safeW, ScreenLayout.HudHeight);
            var battleArea = Ui.BottomLeft(Ui.Rect(rootRt, "BattleArea"), layout.SafeLeft, layout.BattleBottom, safeW, ScreenLayout.BattleHeight);
            var goalArea = Ui.BottomLeft(Ui.Rect(rootRt, "GoalArea"), layout.SafeLeft, layout.BattleBottom - ScreenLayout.GoalBarHeight,
                safeW, ScreenLayout.GoalBarHeight);
            float panelHeight = layout.BattleBottom - ScreenLayout.GoalBarHeight - tabTop;
            var panelArea = Ui.BottomLeft(Ui.Rect(rootRt, "PanelArea"), layout.SafeLeft, tabTop, safeW, panelHeight);

            floats = new FloatingTexts(worldLayer);
            banner = new Banner(battleArea, 120);
            battle = new BattleView(session, layout, chapters, world.transform, floats, banner);
            hud = new HudView(session, hudArea, safeW);
            overlay = new BattleOverlay(session, battle, chapters, battleArea, worldLayer, safeW);
            goal = new GoalBar(session, goalArea, safeW);
            panel = new UpgradePanel(session, panelArea, safeW, panelHeight);
            tabs = new BottomTabBar(rootRt, w, layout.SafeLeft, safeW, layout.SafeBottom, banner);
            dev = DevPanel.Enabled ? new DevPanel(session, battleArea, safeW, ResetProgress) : null;
            worldLayer.SetAsLastSibling();

            hud.Refresh();
            goal.Refresh();
            panel.Refresh();
            overlay.Refresh(true);
            Debug.Log($"[Screen] {layout.PixelWidth}x{layout.PixelHeight} → 배율 {layout.Scale}, 논리 {layout.Width}x{layout.Height}, " +
                      $"안전 영역 위 {layout.SafeTop} 아래 {layout.SafeBottom}");
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(go);
        }

        void ShowFatal(string message)
        {
            var go = new GameObject("FatalError", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var t = Ui.Label(go.transform, "Message", 28, Color.white, TextAnchor.MiddleCenter);
            Ui.Stretch(t.rectTransform, 20, 20, 20, 20);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.text = "시작 오류\n" + message;
        }
    }
}
