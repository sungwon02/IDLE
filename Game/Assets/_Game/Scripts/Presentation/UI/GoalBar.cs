using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 전투 영역 아래 "목표" 줄: 지금 스테이지의 보스 처치와 첫 클리어 루비 보상을 보여 준다.
    /// (퀘스트는 3단계 — 그때 이 자리가 퀘스트 안내가 된다. 지금은 실제 있는 보상만 보여 준다.)
    /// </summary>
    public sealed class GoalBar
    {
        readonly GameSession session;
        readonly Text title;
        readonly Text sub;
        readonly Text reward;
        readonly RectTransform rewardChip;

        public GoalBar(GameSession session, RectTransform parent, float width)
        {
            this.session = session;
            float h = ScreenLayout.GoalBarHeight - 4;
            var bg = UiSkin.Frame(parent, "GoalBar", "row");
            Ui.TopLeft(bg.rectTransform, 6, 2, width - 12, h);
            var root = bg.rectTransform;

            var slot = UiSkin.Frame(root, "FlagSlot", "slot");
            Ui.TopLeft(slot.rectTransform, 3, 2, h - 4, h - 4);
            var flag = UiSkin.Icon(slot.rectTransform, "Flag", "ico_flag");
            Center(flag.rectTransform);

            title = Ui.Label(root, "Title", 11, Ui.Text, bold: true);
            Ui.TopLeft(title.rectTransform, h + 4, 1, width - 120, 13);
            sub = Ui.Label(root, "Sub", 9, Ui.SubText);
            Ui.TopLeft(sub.rectTransform, h + 4, 13, width - 120, 11);

            rewardChip = UiSkin.Frame(root, "Reward", "pill").rectTransform;
            Ui.TopRight(rewardChip, 4, 4, 58, h - 8);
            var ruby = UiSkin.Icon(rewardChip, "Ruby", "ico_ruby");
            var rrt = ruby.rectTransform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0, 0.5f);
            rrt.pivot = new Vector2(0, 0.5f);
            rrt.anchoredPosition = new Vector2(3, 0);
            reward = Ui.Label(rewardChip, "Amount", 11, Ui.RubyColor, TextAnchor.MiddleRight, bold: true);
            Ui.Stretch(reward.rectTransform, 20, 0, 5, 0);
        }

        public void Refresh()
        {
            var p = session.Player;
            var b = session.Battle;
            var cfg = session.Config;
            Ui.SetText(title, $"목표  {StageMath.Label(cfg, p.CurrentStage)} 보스 처치");

            string line;
            if (b.InBossFight) line = $"보스전 진행 중 · 남은 시간 {b.BossTimeLeft:0.0}초";
            else if (b.BossEngaged) line = "보스 등장!";
            else if (p.Farming) line = "자동 사냥 중 · 강화하고 다시 도전하세요";
            else line = $"처치 {System.Math.Min(b.Kills, b.KillsNeeded)}/{b.KillsNeeded} · 다 채우면 보스 도전";
            Ui.SetText(sub, line);

            long ruby = p.CurrentStage > p.HighestCleared ? StageMath.FirstClearRuby(cfg, p.CurrentStage) : 0;
            bool show = ruby > 0;
            if (rewardChip.gameObject.activeSelf != show) rewardChip.gameObject.SetActive(show);
            if (show) Ui.SetText(reward, "+" + ruby);
        }

        static void Center(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }
    }
}
