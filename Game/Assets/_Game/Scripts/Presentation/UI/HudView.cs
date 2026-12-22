using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 맨 위 (UI v1, 05_ui_design.md): 왼쪽은 용사 초상화·레벨 배지·이름·경험치 막대, 오른쪽은 원·루비 재화 칸.
    /// 글씨는 4단계 크기(10·12·14·18, 05 §2.1)만 쓴다. 왼쪽 끝은 6px 선 (목표 줄·칩·스탯 줄과 맞춤).
    /// 획득 연출 (비평 5번): 날아간 재화가 칸에 닿으면(Arrive) 칸이 1px 튀고, 칸 왼쪽에 증가량이 뜨고, 숫자가 0.3초 동안 올라간다.
    /// 레벨 업 때는 Lv 배지가 2px 튀고 경험치 막대가 잠깐 흰색이 된다.
    /// </summary>
    public sealed class HudView
    {
        const float PillWidth = 118;
        const float PillHeight = 22;
        const float BounceTime = 0.08f;
        const float GainLife = 0.8f;
        const float GainMerge = 0.6f;
        const float GainRise = 4f;
        const float BadgeBounceTime = 0.12f;
        const float ExpFlashTime = 0.1f;

        static readonly Color ExpColor = new Color32(96, 206, 255, 255);
        static readonly Color GainColor = new Color32(140, 240, 140, 255);

        /// <summary>재화 칸 하나 (원 또는 루비).</summary>
        sealed class Slot
        {
            public bool Ruby;
            public RectTransform Pill;
            public Vector2 PillPos;
            public RectTransform Icon;
            public Text Value;
            public readonly TweenCounter Counter = new TweenCounter();
            public Text Gain;
            public Outline GainOutline;
            public Vector2 GainPos;
            public float GainAge = -1f;
            public double GainSum;
            public float Bounce;
            public bool Up;
        }

        static Sprite face;

        readonly GameSession session;
        readonly Text level;
        readonly RectTransform badge;
        readonly Vector2 badgePos;
        readonly Text expText;
        readonly Bar exp;
        readonly Slot won;
        readonly Text wonMax;
        readonly Slot ruby;
        float badgeBounce;
        float expFlash;

        public HudView(GameSession session, RectTransform parent, float width)
        {
            this.session = session;
            var bar = Ui.TopLeft(Ui.Rect(parent, "Hud"), 0, 0, width, ScreenLayout.HudHeight);

            // 초상화: 용사 대기 자세의 얼굴 부분 + 금색 틀
            var faceImg = Ui.Box(bar, "Face", Color.white);
            faceImg.sprite = Face();
            Ui.TopLeft(faceImg.rectTransform, 10, 6, 36, 36);
            var frame = UiSkin.Icon(bar, "PortraitFrame", "portrait_frame");
            Ui.TopLeft(frame.rectTransform, 6, 2, 44, 44);

            var badgeImg = UiSkin.Frame(bar, "LevelBadge", "chip_on");
            badge = Ui.TopLeft(badgeImg.rectTransform, 8, 40, 40, 16);
            badgePos = badge.anchoredPosition;
            level = Ui.Label(badge, "Level", 10, new Color32(58, 32, 14, 255), TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(level.rectTransform, 0, 0, 0, 1);

            float infoX = 56;
            float infoW = Mathf.Max(80, width - infoX - PillWidth - 16);
            var name = Ui.Label(bar, "Name", 14, Ui.Text, bold: true);
            Ui.TopLeft(name.rectTransform, infoX, 5, infoW, 18);
            name.text = "용사";
            exp = new Bar(bar, "Exp", ExpColor);
            Ui.TopLeft(exp.Root, infoX, 26, infoW, 8);
            expText = Ui.Label(bar, "ExpText", 10, Ui.SubText);
            Ui.TopLeft(expText.rectTransform, infoX, 36, infoW, 13);

            // 재화 칸 (위: 원, 아래: 루비)
            won = MakeSlot(bar, "Won", "ico_coin", 6, Ui.WonColor, width, false);
            wonMax = Ui.Label(won.Pill, "Max", 10, new Color32(255, 120, 90, 255), TextAnchor.UpperLeft, bold: true);
            Ui.TopLeft(wonMax.rectTransform, 19, -2, 30, 12);
            ruby = MakeSlot(bar, "Ruby", "ico_ruby", 32, Ui.RubyColor, width, true);
        }

        /// <summary>원 칸 엽전 아이콘 (날아가는 엽전의 목적지).</summary>
        public RectTransform WonIcon => won.Icon;

        /// <summary>루비 칸 루비 아이콘.</summary>
        public RectTransform RubyIcon => ruby.Icon;

        static Slot MakeSlot(RectTransform parent, string name, string icon, float y, Color color, float width, bool isRuby)
        {
            var s = new Slot { Ruby = isRuby };
            var pill = UiSkin.Frame(parent, name + "Pill", "pill");
            s.Pill = Ui.TopRight(pill.rectTransform, 6, y, PillWidth, PillHeight);
            s.PillPos = s.Pill.anchoredPosition;
            var ico = UiSkin.Icon(s.Pill, "Icon", icon);
            s.Icon = ico.rectTransform;
            s.Icon.anchorMin = s.Icon.anchorMax = new Vector2(0, 0.5f);
            s.Icon.pivot = new Vector2(0, 0.5f);
            s.Icon.anchoredPosition = new Vector2(2, 0);
            s.Value = Ui.Label(s.Pill, name, 14, color, TextAnchor.MiddleRight, bold: true);
            Ui.Stretch(s.Value.rectTransform, 20, 0, 7, 1);
            s.Value.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);

            // 증가량: 칸 왼쪽 바깥 (칸 왼쪽 끝 -3px에 오른쪽 정렬, 칸 세로 가운데). 이 자리는 이름·경험치 막대와 겹치지 않는다
            s.Gain = Ui.Label(parent, name + "Gain", 10, GainColor, TextAnchor.MiddleRight, bold: true, shadow: false);
            float pillLeft = width - 6 - PillWidth;
            Ui.TopLeft(s.Gain.rectTransform, pillLeft - 3 - 120, y, 120, PillHeight);
            s.GainPos = s.Gain.rectTransform.anchoredPosition;
            s.GainOutline = Ui.AddOutline(s.Gain);
            s.Gain.gameObject.SetActive(false);
            return s;
        }

        /// <summary>용사 시트 대기 첫 프레임에서 얼굴 36×36을 잘라 쓴다 (그림을 늘리지 않음).</summary>
        static Sprite Face()
        {
            if (face != null) return face;
            var idle = ArtLibrary.Hero().Get("idle");
            if (idle == null || idle.Frames.Length == 0) return PixelTextures.White;
            var f = idle.Frames[0];
            var r = f.rect;
            face = Sprite.Create(f.texture, new Rect(r.x + 45, r.y + 44, 36, 36), new Vector2(0.5f, 0.5f), ScreenLayout.Ppu, 0,
                SpriteMeshType.FullRect);
            face.name = "hero_face";
            return face;
        }

        /// <summary>
        /// 날아간 재화의 첫 개가 칸에 닿았다 (RewardFx): 칸을 1px 튀기고, 칸 왼쪽에 증가량을 띄우고, 기다리던 숫자를 올린다.
        /// 0.6초 안에 또 벌면 같은 글씨에 더하고 다시 띄운다.
        /// </summary>
        public void Arrive(bool isRuby, double amount)
        {
            var s = isRuby ? ruby : won;
            s.Bounce = BounceTime;
            s.GainSum = s.GainAge >= 0f && s.GainAge < GainMerge ? s.GainSum + amount : amount;
            s.GainAge = 0f;
            Ui.SetText(s.Gain, isRuby ? "+" + s.GainSum.ToString("#,0") : "+" + KoreanNumberFormatter.Format(s.GainSum) + "원");
            s.Gain.gameObject.SetActive(true);
            PlaceGain(s, 0f);
            s.Counter.Release();
        }

        public void Handle(GameEvent e)
        {
            if (e.Type == GameEventType.GachaPulled)
            {
                // 뽑기는 루비를 쓰고 도감 루비를 받는 일이 한 번에 일어난다: 쓴 만큼 먼저 내리고(쓰는 건 바로),
                // 받은 루비는 날아와 닿을 때 "+N"과 함께 올린다 (05 §3 획득 연출, 2단계 검토 CRIT-2)
                ruby.Counter.SetTarget(System.Math.Max(0, ruby.Counter.Shown - e.Amount));
                Ui.SetText(ruby.Value, Format(ruby));
                return;
            }
            if (e.Type != GameEventType.LevelUp) return;
            badgeBounce = BadgeBounceTime;
            expFlash = ExpFlashTime;
            badge.anchoredPosition = badgePos + new Vector2(0, 2);
            // 번쩍이는 0.1초 동안은 막대를 가득 찬 흰색으로 (레벨 업 직후 남은 경험치는 0에 가까워 채움이 거의 없으므로)
            exp.Set(1);
            exp.SetColor(Color.white);
        }

        /// <summary>매 프레임: 숫자 올리기, 칸 튀기, 증가량 글씨, Lv 배지·경험치 막대.</summary>
        public void Tick(float dt)
        {
            TickSlot(won, dt);
            TickSlot(ruby, dt);
            if (badgeBounce > 0f)
            {
                badgeBounce -= dt;
                if (badgeBounce <= 0f) badge.anchoredPosition = badgePos;
            }
            if (expFlash > 0f)
            {
                expFlash -= dt;
                if (expFlash <= 0f)
                {
                    exp.SetColor(ExpColor);
                    var p = session.Player;
                    exp.Set(p.Exp / Leveling.ExpNeed(session.Config, p.Level));
                }
            }
        }

        static void TickSlot(Slot s, float dt)
        {
            if (s.Counter.Tick(dt)) Ui.SetText(s.Value, Format(s));
            if (s.Bounce > 0f) s.Bounce -= dt;
            bool up = s.Bounce > 0f;
            if (up != s.Up)
            {
                s.Up = up;
                s.Pill.anchoredPosition = s.PillPos + new Vector2(0, up ? 1 : 0);
            }
            if (s.GainAge < 0f) return;
            s.GainAge += dt;
            float t = s.GainAge / GainLife;
            if (t >= 1f)
            {
                s.GainAge = -1f;
                s.Gain.gameObject.SetActive(false);
                return;
            }
            PlaceGain(s, t);
        }

        /// <summary>증가량 글씨: 4px 떠오르며 0.8초에 사라진다 (뒤 40%에서 흐려짐).</summary>
        static void PlaceGain(Slot s, float t)
        {
            s.Gain.rectTransform.anchoredPosition = s.GainPos + new Vector2(0, Mathf.Round(GainRise * t));
            float a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            var c = GainColor;
            c.a = a;
            s.Gain.color = c;
            s.GainOutline.effectColor = new Color(0.07f, 0.04f, 0.1f, 0.85f * a);
        }

        static string Format(Slot s)
        {
            double v = System.Math.Floor(s.Counter.Shown);
            return s.Ruby ? v.ToString("#,0") : KoreanNumberFormatter.Format(v);
        }

        public void Refresh()
        {
            var p = session.Player;
            Ui.SetText(level, "Lv." + p.Level);
            double need = Leveling.ExpNeed(session.Config, p.Level);
            if (expFlash <= 0f) exp.Set(p.Exp / need);   // 레벨 업 번쩍임 동안은 가득 찬 막대를 둔다
            Ui.SetText(expText, "EXP " + KoreanNumberFormatter.Percent(p.Exp / need));
            var w = p.Wallet.Won;
            won.Counter.SetTarget(w.Value);
            Ui.SetText(won.Value, Format(won));
            Ui.SetText(wonMax, w.IsMax ? "MAX" : "");
            ruby.Counter.SetTarget(p.Wallet.Ruby);
            Ui.SetText(ruby.Value, Format(ruby));
        }
    }

    /// <summary>
    /// 전투 영역 위에 겹치는 UI (UI v1): 가운데 스테이지 명판과 진행 막대(보스 해골), 보스 체력 막대,
    /// 오른쪽 "도전" 버튼과 바로 아래 "자동 도전" 칩, 용사·적 머리 위 체력 막대.
    /// 전투 화면 위 글씨는 막대·판·버튼 안에만 두고 어두운 외곽선을 붙인다 (하늘·배경 그림 위에 그대로 뜬 글씨는 배경에 따라 안 읽힌다).
    /// 보스전 (비평 3번): 진행 막대가 남은 시간 막대가 되고 왼쪽에 시계, 10초 이하면 0.25초마다 깜박인다 (빨강은 체력 전용).
    /// 보스 체력 막대는 16px에 보스 해골을 겹치고, 막대 안 왼쪽에 이름·오른쪽에 체력, 깎인 양은 잠깐 밝은 잔상으로 남는다.
    /// </summary>
    public sealed class BattleOverlay
    {
        const float UrgentSeconds = 10f;
        const float BlinkPeriod = 0.25f;

        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color BarGold = new Color32(255, 200, 80, 255);
        static readonly Color BarOrange = new Color32(255, 140, 90, 255);
        static readonly Color BarApricot = new Color32(255, 224, 190, 255);
        static readonly Color BarGray = new Color32(150, 160, 180, 255);
        static readonly Color HpHigh = new Color32(96, 224, 112, 255);
        static readonly Color HpMid = new Color32(255, 200, 80, 255);
        static readonly Color HpLow = new Color32(232, 64, 72, 255);
        static readonly Color HpTrail = new Color32(255, 226, 150, 255);

        readonly GameSession session;
        readonly BattleView view;
        readonly ChapterArt chapters;
        readonly Banner banner;
        readonly Text stage;
        readonly Text progressText;
        readonly Bar progress;
        readonly Image skull;
        readonly Image clock;
        readonly Bar bossHp;
        readonly Image bossIcon;
        readonly Text bossName;
        readonly Text bossHpText;
        readonly Ui.ButtonParts bossButton;
        readonly Image bossButtonIcon;
        readonly Image bossBadge;
        readonly Ui.ButtonParts autoChip;
        readonly Bar heroHp;
        readonly Text heroHpText;
        readonly Bar enemyHp;

        public BattleOverlay(GameSession session, BattleView view, ChapterArt chapters, Banner banner, RectTransform battleArea,
            RectTransform worldLayer, float width)
        {
            this.session = session;
            this.view = view;
            this.chapters = chapters;
            this.banner = banner;

            // 스테이지 명판 (가운데 위)
            float plateW = 156;
            var plate = UiSkin.Frame(battleArea, "StagePlate", "plate");
            Ui.TopLeft(plate.rectTransform, Mathf.Floor((width - plateW) / 2), 4, plateW, 24);
            stage = Ui.Label(plate.rectTransform, "Stage", 14, Ui.Text, TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(stage.rectTransform, 8, 0, 8, 1);
            Ui.AddOutline(stage);

            // 진행 막대 + 보스 해골. 처치 수·상황 글씨는 막대 안에 쓴다 (오른쪽 20px은 해골 자리)
            float barW = 120;
            float barX = Mathf.Floor((width - barW) / 2) - 10;
            progress = new Bar(battleArea, "Progress", BarGold);
            Ui.TopLeft(progress.Root, barX, 34, barW, 14);
            progressText = Ui.Label(progress.Root, "Text", 10, Color.white, TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(progressText.rectTransform, 6, 0, 20, 1);
            Ui.AddOutline(progressText);
            skull = UiSkin.Icon(battleArea, "Skull", "ico_boss");
            Ui.TopLeft(skull.rectTransform, barX + barW - 6, 29, 24, 24);
            // 보스전에서만: 진행 막대 왼쪽 시계 (막대가 남은 시간이라는 표시)
            clock = UiSkin.Icon(battleArea, "Clock", "ico_clock");
            Ui.TopLeft(clock.rectTransform, barX - 15, 35, 12, 12);
            clock.enabled = false;

            // 보스 체력 (보스전에서만): 16px, 오른쪽 끝은 자동 도전 칩과 8px 떼고 좌우 여백을 같게.
            // 왼쪽 끝에 보스 해골을 겹치고, 막대 안 왼쪽에 이름, 오른쪽에 남은 체력
            bossHp = new Bar(battleArea, "BossHp", HpLow);
            Ui.TopLeft(bossHp.Root, 66, 56, width - 132, 16);
            bossName = Ui.Label(bossHp.Root, "Name", 10, Color.white, TextAnchor.MiddleLeft, bold: true, shadow: false);
            Ui.Stretch(bossName.rectTransform, 10, 0, 6, 1);
            Ui.AddOutline(bossName);
            bossHpText = Ui.Label(bossHp.Root, "Text", 10, Color.white, TextAnchor.MiddleRight, bold: true, shadow: false);
            Ui.Stretch(bossHpText.rectTransform, 10, 0, 6, 1);
            Ui.AddOutline(bossHpText);
            bossHp.EnableTrail(HpTrail);
            bossIcon = UiSkin.Icon(battleArea, "BossHpIcon", "ico_boss");
            Ui.TopLeft(bossIcon.rectTransform, 48, 52, 24, 24);
            bossIcon.enabled = false;

            // 오른쪽: 보스 도전
            bossButton = UiSkin.Button(battleArea, "BossButton", "btn_red", "도전", () => session.RequestBoss(), 10);
            Ui.TopRight(bossButton.Image.rectTransform, 6, 6, 48, 46);
            bossButton.Label.alignment = TextAnchor.LowerCenter;
            Ui.Stretch(bossButton.Label.rectTransform, 0, 0, 0, 6);
            bossButtonIcon = UiSkin.Icon(bossButton.Content, "Icon", "ico_boss");
            var brt = bossButtonIcon.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0, -3);
            // 도전할 수 있을 때 깜박이는 "!" 표시 (눌러 볼 일이 있다는 신호)
            bossBadge = UiSkin.Icon(bossButton.Content, "Badge", "badge");
            var bb = bossBadge.rectTransform;
            bb.anchorMin = bb.anchorMax = new Vector2(1f, 1f);
            bb.pivot = new Vector2(0.5f, 0.5f);
            bb.anchoredPosition = new Vector2(-3, -3);
            bossBadge.enabled = false;

            // [도전] 바로 아래: 자동 도전 켜기·끄기 칩 (관련된 조작을 한 자리에 모은다).
            // 누르는 범위는 아래로만 10px 넓힌다 (18px은 손가락에 작고, 위로 넓히면 [도전]과 겹친다)
            autoChip = UiSkin.Button(battleArea, "AutoBoss", "chip_off", "자동 끔", ToggleAuto, 10);
            Ui.TopRight(autoChip.Image.rectTransform, 2, 55, 56, 18);
            Ui.NoShadow(autoChip.Label);
            var autoHit = Ui.Box(autoChip.Image.transform, "Hit", new Color(0, 0, 0, 0), raycast: true);
            Ui.Stretch(autoHit.rectTransform, 0, 0, 0, -10);

            // 머리 위 체력 막대
            heroHp = new Bar(worldLayer, "HeroHp", HpHigh);
            heroHpText = Ui.Label(worldLayer, "HeroHpText", 10, Color.white, TextAnchor.LowerCenter, shadow: false);
            Ui.AddOutline(heroHpText);
            enemyHp = new Bar(worldLayer, "EnemyHp", HpLow);
        }

        void ToggleAuto()
        {
            bool on = !session.Player.AutoBoss;
            session.SetAutoBoss(on);
            if (on) banner.Show("자동 도전 켬", new Color32(255, 214, 120, 255), 1.2f);
            else banner.Show("자동 도전 끔 · [도전]으로 직접", new Color32(200, 200, 210, 255), 1.2f);
            Refresh(true);
        }

        /// <summary>막대·위치는 매 프레임, texts가 true일 때만 글씨·버튼 상태를 바꾼다.</summary>
        public void Refresh(bool texts)
        {
            var b = session.Battle;
            var p = session.Player;
            var cfg = session.Config;
            bool bossFight = b.InBossFight;
            RefreshBars(b, bossFight);
            if (!texts) return;

            int chapter = StageMath.Chapter(cfg, p.CurrentStage);
            Ui.SetText(stage, $"<color=#FFD148>{StageMath.Label(cfg, p.CurrentStage)}</color>  {chapters.Get(chapter).name}");

            // 진행 막대 안 글씨: 평소 처치 수, 다 채웠는데 자동이 꺼져 있으면 "도전 가능!", 보스전에서는 남은 시간
            // (보스전 막대 색·깜박임은 매 프레임 RefreshBars에서)
            if (bossFight)
            {
                Ui.SetText(progressText, $"{b.BossTimeLeft:0.0}초");
            }
            else if (b.BossEngaged)
            {
                // 보스가 오는 중: 알림은 배너("보스 등장! 이름")가 맡고 막대는 주황으로만 (같은 말이 두 곳에 나오지 않게)
                Ui.SetText(progressText, "");
                progress.Set(1);
                progress.SetColor(BarOrange);
            }
            else if (p.Farming)
            {
                Ui.SetText(progressText, "반복 사냥");
                progress.Set(System.Math.Min(1.0, b.Kills / (double)b.KillsNeeded));
                progress.SetColor(BarGray);
            }
            else if (b.CanRequestBoss && !p.AutoBoss)
            {
                // 다 채웠고 아직 [도전]을 안 눌렀을 때만 (눌러서 "예정"이면 처치 수로 돌아감)
                Ui.SetText(progressText, "도전 가능!");
                progress.Set(1);
                progress.SetColor(BarGold);
            }
            else
            {
                Ui.SetText(progressText, $"처치 {System.Math.Min(b.Kills, b.KillsNeeded)}/{b.KillsNeeded}");
                progress.Set(b.Kills / (double)b.KillsNeeded);
                progress.SetColor(BarGold);
            }

            if (bossFight)
            {
                Ui.SetText(bossName, view.EnemyName);
                Ui.SetText(bossHpText, $"{KoreanNumberFormatter.Format(b.Enemy.Hp)} / {KoreanNumberFormatter.Format(b.Enemy.MaxHp)}");
            }

            bool auto = p.AutoBoss;
            UiSkin.SetFrame(autoChip.Image, auto ? "chip_on" : "chip_off");
            Ui.SetText(autoChip.Label, auto ? "자동 도전" : "자동 끔");
            autoChip.Label.color = auto ? ChipOnText : Ui.SubText;
            autoChip.Label.fontStyle = auto ? FontStyle.Bold : FontStyle.Normal;

            bool canBoss = b.CanRequestBoss;
            bossButton.Button.interactable = canBoss;
            UiSkin.SetStyle(bossButton, canBoss ? "btn_red" : "btn_gray");
            bossButtonIcon.color = canBoss ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
            bossBadge.enabled = canBoss && ((int)(Time.unscaledTime * 2.5f) % 2 == 0);
            Ui.SetText(bossButton.Label, b.BossRequested ? "예정" : "도전");
            Ui.SetText(heroHpText, KoreanNumberFormatter.Format(System.Math.Ceiling(b.HeroHp)));
        }

        void RefreshBars(Battle b, bool bossFight)
        {
            // 보스전: 진행 막대 = 남은 시간. 10초 이하면 0.25초마다 채움을 주황 ↔ 살구로 바꾸고 시계도 보였다 숨었다 (단색 교체, 반투명 없음)
            if (bossFight)
            {
                progress.Set(b.BossTimeLeft / session.Config.Boss.TimeLimit);
                bool urgent = b.BossTimeLeft <= UrgentSeconds;
                bool blinkOn = ((int)(Time.unscaledTime / BlinkPeriod) & 1) == 0;
                progress.SetColor(urgent && !blinkOn ? BarApricot : BarOrange);
                bool showClock = !urgent || blinkOn;
                if (clock.enabled != showClock) clock.enabled = showClock;
            }
            else if (clock.enabled)
            {
                clock.enabled = false;
            }
            // 보스전에는 막대 끝 해골을 숨긴다 (바로 아래 보스 체력 막대 해골과 겹쳐 읽히지 않게): 남은 시간 글씨는 막대 가운데로
            if (skull.enabled == bossFight)
            {
                skull.enabled = !bossFight;
                Ui.Stretch(progressText.rectTransform, 6, 0, bossFight ? 6 : 20, 1);
            }

            bossHp.SetActive(bossFight);
            if (bossIcon.enabled != bossFight) bossIcon.enabled = bossFight;
            if (bossFight)
            {
                bossHp.Set(b.Enemy.Hp / b.Enemy.MaxHp);
                bossHp.Tick(Time.deltaTime);
            }

            // 용사 체력 (머리 위): 절반 이상 초록, 4분의 1 이상 노랑, 그 아래 빨강
            var head = view.HeroHead;
            Ui.BottomLeft(heroHp.Root, head.x - 22, head.y, 44, 6);
            double ratio = b.HeroMaxHp > 0 ? b.HeroHp / b.HeroMaxHp : 0;
            heroHp.Set(ratio);
            heroHp.SetColor(ratio >= 0.5 ? HpHigh : ratio >= 0.25 ? HpMid : HpLow);
            Ui.BottomLeft(heroHpText.rectTransform, head.x - 40, head.y + 6, 80, 13);

            // 일반 몬스터 체력 (보스는 위쪽 큰 막대)
            bool showEnemy = b.Phase == BattlePhase.Fight && b.Enemy != null && !b.Enemy.IsBoss && view.EnemyVisible;
            enemyHp.SetActive(showEnemy);
            if (showEnemy)
            {
                var eh = view.EnemyHead;
                Ui.BottomLeft(enemyHp.Root, eh.x - 18, eh.y, 36, 6);
                enemyHp.Set(b.Enemy.Hp / b.Enemy.MaxHp);
            }
        }
    }
}
