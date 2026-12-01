using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>맨 위: 레벨·경험치 막대, 원·루비 (01_game_design §13).</summary>
    public sealed class HudView
    {
        readonly GameSession session;
        readonly Text level;
        readonly Text expText;
        readonly Bar exp;
        readonly Text won;
        readonly Text ruby;
        readonly RectTransform rubyIcon;

        public HudView(GameSession session, RectTransform parent, float width)
        {
            this.session = session;
            var bar = Ui.TopLeft(Ui.Rect(parent, "Hud"), 0, 0, width, ScreenLayout.HudHeight);

            level = Ui.Label(bar, "Level", 15, Ui.Text, bold: true);
            Ui.TopLeft(level.rectTransform, 10, 4, 70, 20);

            expText = Ui.Label(bar, "ExpText", 10, Ui.SubText, TextAnchor.MiddleRight);
            Ui.TopRight(expText.rectTransform, 10, 4, 60, 20);
            exp = new Bar(bar, "Exp", new Color32(20, 22, 30, 255), new Color32(110, 200, 255, 255));
            Ui.TopLeft(exp.Root, 80, 11, width - 80 - 76, 6);

            var wonIcon = Ui.Box(bar, "WonIcon", Ui.WonColor);
            Ui.TopLeft(wonIcon.rectTransform, 10, 33, 8, 8);
            won = Ui.Label(bar, "Won", 14, Ui.WonColor, bold: true);
            Ui.TopLeft(won.rectTransform, 22, 27, 200, 20);

            ruby = Ui.Label(bar, "Ruby", 14, Ui.RubyColor, TextAnchor.MiddleRight, bold: true);
            Ui.TopRight(ruby.rectTransform, 10, 27, 120, 20);
            rubyIcon = Ui.Box(bar, "RubyIcon", Ui.RubyColor).rectTransform;
            Ui.TopRight(rubyIcon, 134, 33, 8, 8);
            rubyIcon.localRotation = Quaternion.Euler(0, 0, 45);
        }

        public void Refresh()
        {
            var p = session.Player;
            Ui.SetText(level, "Lv." + p.Level);
            double need = Leveling.ExpNeed(session.Config, p.Level);
            exp.Set(p.Exp / need);
            Ui.SetText(expText, KoreanNumberFormatter.Percent(p.Exp / need));
            var w = p.Wallet.Won;
            Ui.SetText(won, w.IsMax ? w.ToShort() + " 원 <size=10>(최대)</size>" : w.ToShort() + " 원");
            string rubyText = p.Wallet.Ruby.ToString("#,0") + " 루비";
            if (ruby.text != rubyText)
            {
                ruby.text = rubyText;
                Ui.TopRight(rubyIcon, 10 + Mathf.Ceil(ruby.preferredWidth) + 8, 33, 8, 8);
            }
        }
    }

    /// <summary>
    /// 전투 영역 위에 겹치는 UI: 스테이지 표기, 처치·보스 진행, 보스 체력, 용사·적 체력 막대,
    /// "자동 보스"·"보스 도전" 버튼.
    /// </summary>
    public sealed class BattleOverlay
    {
        readonly GameSession session;
        readonly BattleView view;
        readonly ChapterArt chapters;
        readonly Text stage;
        readonly Text progressText;
        readonly Bar progress;
        readonly Bar bossHp;
        readonly Text bossHpText;
        readonly Ui.ButtonParts bossButton;
        readonly Ui.ButtonParts autoButton;
        readonly Bar heroHp;
        readonly Text heroHpText;
        readonly Bar enemyHp;

        public BattleOverlay(GameSession session, BattleView view, ChapterArt chapters, RectTransform battleArea,
            RectTransform worldLayer, float width)
        {
            this.session = session;
            this.view = view;
            this.chapters = chapters;

            stage = Ui.Label(battleArea, "Stage", 14, Ui.Text, bold: true);
            Ui.TopLeft(stage.rectTransform, 10, 6, 180, 20);

            progressText = Ui.Label(battleArea, "ProgressText", 11, Ui.Text, TextAnchor.MiddleRight, bold: true);
            Ui.TopRight(progressText.rectTransform, 10, 4, 170, 16);
            progress = new Bar(battleArea, "Progress", new Color32(0, 0, 0, 120), new Color32(255, 200, 80, 255));
            Ui.TopRight(progress.Root, 10, 22, 120, 5);

            bossHp = new Bar(battleArea, "BossHp", new Color32(0, 0, 0, 150), new Color32(230, 60, 70, 255));
            Ui.TopLeft(bossHp.Root, 10, 34, width - 20, 12);
            bossHpText = Ui.Label(bossHp.Root, "Text", 10, Color.white, TextAnchor.MiddleCenter, bold: true);
            Ui.Stretch(bossHpText.rectTransform);

            autoButton = Ui.Button(battleArea, "AutoBoss", "", () => session.SetAutoBoss(!session.Player.AutoBoss), 11);
            Ui.BottomLeft(autoButton.Image.rectTransform, 8, 8, 104, 26);
            bossButton = Ui.Button(battleArea, "BossButton", "보스 도전", () => session.RequestBoss(), 12);
            Ui.BottomLeft(bossButton.Image.rectTransform, width - 8 - 96, 8, 96, 26);

            heroHp = new Bar(worldLayer, "HeroHp", new Color32(0, 0, 0, 160), new Color32(90, 220, 110, 255));
            heroHpText = Ui.Label(worldLayer, "HeroHpText", 9, Color.white, TextAnchor.LowerCenter);
            enemyHp = new Bar(worldLayer, "EnemyHp", new Color32(0, 0, 0, 160), new Color32(230, 60, 70, 255));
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
            Ui.SetText(stage, $"{StageMath.Label(cfg, p.CurrentStage)} {chapters.Get(chapter).name}");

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
                Ui.SetText(progressText, $"자동 사냥 중  처치 {b.Kills}");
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

            Ui.SetText(autoButton.Label, p.AutoBoss ? "자동 보스: 켬" : "자동 보스: 끔");
            autoButton.Image.color = p.AutoBoss ? Ui.ButtonColor : Ui.ButtonOff;
            bool canBoss = b.CanRequestBoss;
            bossButton.Button.interactable = canBoss;
            bossButton.Image.color = canBoss ? new Color32(214, 74, 74, 255) : Ui.ButtonOff;
            Ui.SetText(bossButton.Label, b.BossRequested ? "도전 예정" : "보스 도전");
            Ui.SetText(heroHpText, KoreanNumberFormatter.Format(System.Math.Ceiling(b.HeroHp)));
        }

        void RefreshBars(Battle b, bool bossFight)
        {
            if (bossFight) progress.Set(b.BossTimeLeft / session.Config.Boss.TimeLimit);
            bossHp.SetActive(bossFight);
            if (bossFight) bossHp.Set(b.Enemy.Hp / b.Enemy.MaxHp);

            // 용사 체력 (머리 위)
            var head = view.HeroHead;
            Ui.BottomLeft(heroHp.Root, head.x - 22, head.y, 44, 4);
            heroHp.Set(b.HeroMaxHp > 0 ? b.HeroHp / b.HeroMaxHp : 0);
            Ui.BottomLeft(heroHpText.rectTransform, head.x - 40, head.y + 5, 80, 12);

            // 일반 몬스터 체력 (보스는 위쪽 큰 막대)
            bool showEnemy = b.Phase == BattlePhase.Fight && b.Enemy != null && !b.Enemy.IsBoss && view.EnemyVisible;
            enemyHp.SetActive(showEnemy);
            if (showEnemy)
            {
                var eh = view.EnemyHead;
                Ui.BottomLeft(enemyHp.Root, eh.x - 18, eh.y, 36, 4);
                enemyHp.Set(b.Enemy.Hp / b.Enemy.MaxHp);
            }
        }
    }
}
