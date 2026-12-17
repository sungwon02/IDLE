using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 맨 위 (UI v1, 05_ui_design.md): 왼쪽은 용사 초상화·레벨 배지·이름·경험치 막대, 오른쪽은 원·루비 재화 칸.
    /// 글씨는 4단계 크기(10·12·14·18, 05 §2)만 쓴다. 왼쪽 끝은 6px 선 (목표 줄·칩·스탯 줄과 맞춤).
    /// </summary>
    public sealed class HudView
    {
        const float PillWidth = 118;
        const float PillHeight = 22;

        static Sprite face;

        readonly GameSession session;
        readonly Text level;
        readonly Text expText;
        readonly Bar exp;
        readonly Text won;
        readonly Text wonMax;
        readonly Text ruby;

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

            var badge = UiSkin.Frame(bar, "LevelBadge", "chip_on");
            Ui.TopLeft(badge.rectTransform, 8, 40, 40, 16);
            level = Ui.Label(badge.rectTransform, "Level", 10, new Color32(58, 32, 14, 255), TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(level.rectTransform, 0, 0, 0, 1);

            float infoX = 56;
            float infoW = Mathf.Max(80, width - infoX - PillWidth - 16);
            var name = Ui.Label(bar, "Name", 14, Ui.Text, bold: true);
            Ui.TopLeft(name.rectTransform, infoX, 5, infoW, 18);
            name.text = "용사";
            exp = new Bar(bar, "Exp", new Color32(96, 206, 255, 255));
            Ui.TopLeft(exp.Root, infoX, 26, infoW, 8);
            expText = Ui.Label(bar, "ExpText", 10, Ui.SubText);
            Ui.TopLeft(expText.rectTransform, infoX, 36, infoW, 13);

            // 재화 칸 (위: 원, 아래: 루비)
            won = Pill(bar, "Won", "ico_coin", 6, Ui.WonColor);
            wonMax = Ui.Label(won.transform.parent, "Max", 10, new Color32(255, 120, 90, 255), TextAnchor.UpperLeft, bold: true);
            Ui.TopLeft(wonMax.rectTransform, 19, -2, 30, 12);
            ruby = Pill(bar, "Ruby", "ico_ruby", 32, Ui.RubyColor);
        }

        static Text Pill(RectTransform parent, string name, string icon, float y, Color color)
        {
            var pill = UiSkin.Frame(parent, name + "Pill", "pill");
            Ui.TopRight(pill.rectTransform, 6, y, PillWidth, PillHeight);
            var ico = UiSkin.Icon(pill.rectTransform, "Icon", icon);
            var irt = ico.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
            irt.pivot = new Vector2(0, 0.5f);
            irt.anchoredPosition = new Vector2(2, 0);
            var text = Ui.Label(pill.rectTransform, name, 14, color, TextAnchor.MiddleRight, bold: true);
            Ui.Stretch(text.rectTransform, 20, 0, 7, 1);
            text.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.75f);
            return text;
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

        public void Refresh()
        {
            var p = session.Player;
            Ui.SetText(level, "Lv." + p.Level);
            double need = Leveling.ExpNeed(session.Config, p.Level);
            exp.Set(p.Exp / need);
            Ui.SetText(expText, "EXP " + KoreanNumberFormatter.Percent(p.Exp / need));
            var w = p.Wallet.Won;
            Ui.SetText(won, w.ToShort());
            Ui.SetText(wonMax, w.IsMax ? "MAX" : "");
            Ui.SetText(ruby, p.Wallet.Ruby.ToString("#,0"));
        }
    }

    /// <summary>
    /// 전투 영역 위에 겹치는 UI (UI v1): 가운데 스테이지 명판과 진행 막대(보스 해골), 보스 체력 막대,
    /// 오른쪽 "도전" 버튼과 바로 아래 "자동 도전" 칩, 용사·적 머리 위 체력 막대.
    /// 전투 화면 위 글씨는 막대·판·버튼 안에만 두고 어두운 외곽선을 붙인다 (하늘·배경 그림 위에 그대로 뜬 글씨는 배경에 따라 안 읽힌다).
    /// </summary>
    public sealed class BattleOverlay
    {
        static readonly Color ChipOnText = new Color32(58, 32, 14, 255);
        static readonly Color BarGold = new Color32(255, 200, 80, 255);
        static readonly Color BarOrange = new Color32(255, 140, 90, 255);
        static readonly Color BarGray = new Color32(150, 160, 180, 255);
        static readonly Color HpHigh = new Color32(96, 224, 112, 255);
        static readonly Color HpMid = new Color32(255, 200, 80, 255);
        static readonly Color HpLow = new Color32(232, 64, 72, 255);

        readonly GameSession session;
        readonly BattleView view;
        readonly ChapterArt chapters;
        readonly Banner banner;
        readonly Text stage;
        readonly Text progressText;
        readonly Bar progress;
        readonly Image skull;
        readonly Bar bossHp;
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

            // 보스 체력 (보스전에서만): 보스 이름과 남은 체력을 막대 안에. 진행 막대와 같은 14px,
            // 오른쪽 끝은 자동 도전 칩과 8px 떼고 좌우 여백을 같게 (붙어서 한 덩어리로 보이지 않게)
            bossHp = new Bar(battleArea, "BossHp", HpLow);
            Ui.TopLeft(bossHp.Root, 66, 61, width - 132, 14);
            bossHpText = Ui.Label(bossHp.Root, "Text", 10, Color.white, TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(bossHpText.rectTransform, 0, 0, 0, 1);
            Ui.AddOutline(bossHpText);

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
            if (bossFight)
            {
                Ui.SetText(progressText, $"{b.BossTimeLeft:0.0}초");
                progress.SetColor(BarOrange);
            }
            else if (b.BossEngaged)
            {
                Ui.SetText(progressText, "보스 등장!");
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
                Ui.SetText(bossHpText,
                    $"{view.EnemyName}  {KoreanNumberFormatter.Format(b.Enemy.Hp)} / {KoreanNumberFormatter.Format(b.Enemy.MaxHp)}");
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
            if (bossFight) progress.Set(b.BossTimeLeft / session.Config.Boss.TimeLimit);
            bossHp.SetActive(bossFight);
            if (bossFight) bossHp.Set(b.Enemy.Hp / b.Enemy.MaxHp);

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
