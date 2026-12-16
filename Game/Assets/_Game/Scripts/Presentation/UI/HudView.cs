using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 맨 위 (UI v1, 05_ui_design.md): 왼쪽은 용사 초상화·레벨 배지·이름·경험치 막대, 오른쪽은 원·루비 재화 칸.
    /// </summary>
    public sealed class HudView
    {
        const float PillWidth = 118;
        const float PillHeight = 20;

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
            Ui.TopLeft(faceImg.rectTransform, 8, 6, 36, 36);
            var frame = UiSkin.Icon(bar, "PortraitFrame", "portrait_frame");
            Ui.TopLeft(frame.rectTransform, 4, 2, 44, 44);

            var badge = UiSkin.Frame(bar, "LevelBadge", "chip_on");
            Ui.TopLeft(badge.rectTransform, 6, 40, 40, 15);
            level = Ui.Label(badge.rectTransform, "Level", 9, new Color32(58, 32, 14, 255), TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(level.rectTransform, 0, 0, 0, 1);

            float infoX = 54;
            float infoW = Mathf.Max(80, width - infoX - PillWidth - 16);
            var name = Ui.Label(bar, "Name", 13, Ui.Text, bold: true);
            Ui.TopLeft(name.rectTransform, infoX, 6, infoW, 16);
            name.text = "용사";
            exp = new Bar(bar, "Exp", new Color32(96, 206, 255, 255));
            Ui.TopLeft(exp.Root, infoX, 26, infoW, 8);
            expText = Ui.Label(bar, "ExpText", 9, Ui.SubText);
            Ui.TopLeft(expText.rectTransform, infoX, 36, infoW, 12);

            // 재화 칸 (위: 원, 아래: 루비)
            won = Pill(bar, "Won", "ico_coin", 6, Ui.WonColor, width);
            wonMax = Ui.Label(won.transform.parent, "Max", 8, new Color32(255, 120, 90, 255), TextAnchor.UpperLeft, bold: true);
            Ui.TopLeft(wonMax.rectTransform, 19, -1, 30, 10);
            ruby = Pill(bar, "Ruby", "ico_ruby", 30, Ui.RubyColor, width);
        }

        static Text Pill(RectTransform parent, string name, string icon, float y, Color color, float width)
        {
            var pill = UiSkin.Frame(parent, name + "Pill", "pill");
            Ui.TopRight(pill.rectTransform, 6, y, PillWidth, PillHeight);
            var ico = UiSkin.Icon(pill.rectTransform, "Icon", icon);
            var irt = ico.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
            irt.pivot = new Vector2(0, 0.5f);
            irt.anchoredPosition = new Vector2(2, 0);
            var text = Ui.Label(pill.rectTransform, name, 12, color, TextAnchor.MiddleRight, bold: true);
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
    /// 왼쪽 "자동 보스" 칸, 오른쪽 "보스 도전" 버튼, 용사·적 머리 위 체력 막대.
    /// </summary>
    public sealed class BattleOverlay
    {
        readonly GameSession session;
        readonly BattleView view;
        readonly ChapterArt chapters;
        readonly Text stage;
        readonly Text progressText;
        readonly Bar progress;
        readonly Image skull;
        readonly Bar bossHp;
        readonly Text bossHpText;
        readonly Ui.ButtonParts bossButton;
        readonly Image bossButtonIcon;
        readonly Image bossBadge;
        readonly Image autoSlot;
        readonly Image autoIcon;
        readonly Text autoLabel;
        readonly Bar heroHp;
        readonly Text heroHpText;
        readonly Bar enemyHp;

        public BattleOverlay(GameSession session, BattleView view, ChapterArt chapters, RectTransform battleArea,
            RectTransform worldLayer, float width)
        {
            this.session = session;
            this.view = view;
            this.chapters = chapters;

            // 스테이지 명판 (가운데 위)
            float plateW = 156;
            var plate = UiSkin.Frame(battleArea, "StagePlate", "plate");
            Ui.TopLeft(plate.rectTransform, Mathf.Floor((width - plateW) / 2), 4, plateW, 24);
            stage = Ui.Label(plate.rectTransform, "Stage", 12, Ui.Text, TextAnchor.MiddleCenter, bold: true);
            Ui.Stretch(stage.rectTransform, 8, 0, 8, 1);

            // 진행 막대 + 보스 해골
            float barW = 112;
            float barX = Mathf.Floor((width - barW) / 2) - 8;
            progress = new Bar(battleArea, "Progress", new Color32(255, 200, 80, 255));
            Ui.TopLeft(progress.Root, barX, 34, barW, 8);
            skull = UiSkin.Icon(battleArea, "Skull", "ico_boss");
            Ui.TopLeft(skull.rectTransform, barX + barW - 4, 26, 24, 24);
            progressText = Ui.Label(battleArea, "ProgressText", 10, Ui.Text, TextAnchor.MiddleCenter, bold: true);
            Ui.TopLeft(progressText.rectTransform, barX - 20, 44, barW + 40, 14);

            // 보스 체력 (보스전에서만)
            bossHp = new Bar(battleArea, "BossHp", new Color32(232, 64, 72, 255));
            Ui.TopLeft(bossHp.Root, 60, 62, width - 120, 12);
            bossHpText = Ui.Label(bossHp.Root, "Text", 9, Color.white, TextAnchor.MiddleCenter, bold: true);
            Ui.Stretch(bossHpText.rectTransform);
            bossHpText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);

            // 왼쪽: 자동 보스 켜기·끄기
            autoSlot = UiSkin.Frame(battleArea, "AutoBoss", "slot", raycast: true);
            Ui.TopLeft(autoSlot.rectTransform, 8, 6, 36, 36);
            autoIcon = UiSkin.Icon(autoSlot.rectTransform, "Icon", "ico_auto");
            Center(autoIcon.rectTransform);
            var autoButton = autoSlot.gameObject.AddComponent<Button>();
            autoButton.targetGraphic = autoSlot;
            autoButton.onClick.AddListener(() => session.SetAutoBoss(!session.Player.AutoBoss));
            autoLabel = Ui.Label(battleArea, "AutoLabel", 9, Ui.Text, TextAnchor.MiddleCenter, bold: true);
            Ui.TopLeft(autoLabel.rectTransform, 0, 43, 52, 12);

            // 오른쪽: 보스 도전
            bossButton = UiSkin.Button(battleArea, "BossButton", "btn_red", "도전", () => session.RequestBoss(), 10);
            Ui.TopRight(bossButton.Image.rectTransform, 6, 6, 48, 46);
            bossButton.Label.alignment = TextAnchor.LowerCenter;
            Ui.Stretch(bossButton.Label.rectTransform, 0, 0, 0, 6);
            bossButtonIcon = UiSkin.Icon(bossButton.Image.rectTransform, "Icon", "ico_boss");
            var brt = bossButtonIcon.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0, -3);
            // 도전할 수 있을 때 깜박이는 "!" 표시 (눌러 볼 일이 있다는 신호)
            bossBadge = UiSkin.Icon(bossButton.Image.rectTransform, "Badge", "badge");
            var bb = bossBadge.rectTransform;
            bb.anchorMin = bb.anchorMax = new Vector2(1f, 1f);
            bb.pivot = new Vector2(0.5f, 0.5f);
            bb.anchoredPosition = new Vector2(-3, -3);
            bossBadge.enabled = false;

            // 머리 위 체력 막대
            heroHp = new Bar(worldLayer, "HeroHp", new Color32(96, 224, 112, 255));
            heroHpText = Ui.Label(worldLayer, "HeroHpText", 9, Color.white, TextAnchor.LowerCenter, shadow: false);
            heroHpText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            enemyHp = new Bar(worldLayer, "EnemyHp", new Color32(232, 64, 72, 255));
        }

        static void Center(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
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

            if (bossFight)
            {
                Ui.SetText(progressText, $"{view.EnemyName}  {b.BossTimeLeft:0.0}초");
                progress.SetColor(new Color32(255, 140, 90, 255));
            }
            else if (b.BossEngaged)
            {
                Ui.SetText(progressText, "보스 등장!");
                progress.Set(1);
                progress.SetColor(new Color32(255, 140, 90, 255));
            }
            else if (p.Farming)
            {
                Ui.SetText(progressText, $"자동 사냥 중 · 처치 {b.Kills}");
                progress.Set(System.Math.Min(1.0, b.Kills / (double)b.KillsNeeded));
                progress.SetColor(new Color32(150, 160, 180, 255));
            }
            else
            {
                Ui.SetText(progressText, $"처치 {System.Math.Min(b.Kills, b.KillsNeeded)}/{b.KillsNeeded}");
                progress.Set(b.Kills / (double)b.KillsNeeded);
                progress.SetColor(new Color32(255, 200, 80, 255));
            }

            if (bossFight)
            {
                Ui.SetText(bossHpText, $"{KoreanNumberFormatter.Format(b.Enemy.Hp)} / {KoreanNumberFormatter.Format(b.Enemy.MaxHp)}");
            }

            bool auto = p.AutoBoss;
            Ui.SetText(autoLabel, auto ? "자동 보스" : "자동 끔");
            autoLabel.color = auto ? (Color)new Color32(255, 209, 72, 255) : Ui.SubText;
            autoIcon.color = auto ? Color.white : new Color(0.45f, 0.45f, 0.52f, 1f);

            bool canBoss = b.CanRequestBoss;
            bossButton.Button.interactable = canBoss;
            UiSkin.SetFrame(bossButton.Image, canBoss ? "btn_red" : "btn_gray");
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

            // 용사 체력 (머리 위)
            var head = view.HeroHead;
            Ui.BottomLeft(heroHp.Root, head.x - 22, head.y, 44, 6);
            heroHp.Set(b.HeroMaxHp > 0 ? b.HeroHp / b.HeroMaxHp : 0);
            Ui.BottomLeft(heroHpText.rectTransform, head.x - 40, head.y + 6, 80, 12);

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
