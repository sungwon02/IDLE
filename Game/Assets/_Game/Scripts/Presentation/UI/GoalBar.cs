using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// "목표" 줄 (UI v1): 전투 화면 아래쪽 땅 위에 겹쳐, 지금 스테이지의 보스 처치와 첫 클리어 루비 보상을 보여 준다.
    /// 둘째 줄에는 숫자 없이 다음에 할 일만 쓴다 (처치 수와 보스 남은 시간은 진행 막대 안에 있다).
    /// (퀘스트는 3단계 — 그때 이 자리가 퀘스트 안내가 된다. 지금은 실제 있는 보상만 보여 준다.)
    /// </summary>
    public sealed class GoalBar
    {
        readonly GameSession session;
        readonly Text title;
        readonly Text sub;
        readonly Text reward;
        readonly Text firstClear;
        readonly RectTransform rewardChip;
        float fitScale = -1;

        public GoalBar(GameSession session, RectTransform parent, float width)
        {
            this.session = session;
            float h = ScreenLayout.GoalBarHeight - 4;
            // 배경 그림 위에 놓이므로 바깥에 1px 어두운 테를 둘러 배경과 떼어 놓는다
            var edge = Ui.Box(parent, "GoalEdge", new Color32(7, 8, 14, 255));
            Ui.TopLeft(edge.rectTransform, 5, 1, width - 10, h + 2);
            var bg = UiSkin.Frame(parent, "GoalBar", "row");
            Ui.TopLeft(bg.rectTransform, 6, 2, width - 12, h);
            var root = bg.rectTransform;

            var slot = UiSkin.Frame(root, "FlagSlot", "slot");
            Ui.TopLeft(slot.rectTransform, 3, 2, h - 4, h - 4);
            var flag = UiSkin.Icon(slot.rectTransform, "Flag", "ico_flag");
            Center(flag.rectTransform);

            title = Ui.Label(root, "Title", 12, Ui.Text, bold: true);
            Ui.TopLeft(title.rectTransform, h + 4, 0, width - 140, 14);
            sub = Ui.Label(root, "Sub", 10, Ui.SubText);
            Ui.TopLeft(sub.rectTransform, h + 4, 13, width - 140, 12);

            // 첫 클리어 루비: 칩 폭은 숫자에 맞추고 오른쪽 끝은 고정한다. 칩 왼쪽의 "첫 클리어"는 매번 받는 보상이 아님을 알린다.
            rewardChip = UiSkin.Frame(root, "Reward", "pill").rectTransform;
            Ui.TopRight(rewardChip, 4, 4, 40, h - 8);
            var ruby = UiSkin.Icon(rewardChip, "Ruby", "ico_ruby");
            var rrt = ruby.rectTransform;
            rrt.anchorMin = rrt.anchorMax = new Vector2(0, 0.5f);
            rrt.pivot = new Vector2(0, 0.5f);
            rrt.anchoredPosition = new Vector2(3, 0);
            reward = Ui.Label(rewardChip, "Amount", 12, Ui.RubyColor, TextAnchor.MiddleLeft, bold: true);
            Ui.Stretch(reward.rectTransform, 21, 0, 0, 1);
            firstClear = Ui.Label(root, "FirstClear", 10, Ui.SubText, TextAnchor.MiddleRight);
            Ui.TopRight(firstClear.rectTransform, 48, 4, 60, h - 8);
            firstClear.text = "첫 클리어";
        }

        public void Refresh()
        {
            var p = session.Player;
            var b = session.Battle;
            var cfg = session.Config;
            Ui.SetText(title, $"목표  {StageMath.Label(cfg, p.CurrentStage)} 보스 처치");

            string line;
            if (b.InBossFight || b.BossEngaged) line = "제한 시간 안에 쓰러뜨리면 클리어";
            else if (p.Farming) line = "강화하고 다시 도전하세요";
            else if (p.AutoBoss) line = "다 잡으면 보스에 자동 도전";
            else line = "다 잡으면 [도전]을 누르세요";
            Ui.SetText(sub, line);

            long ruby = p.CurrentStage > p.HighestCleared ? StageMath.FirstClearRuby(cfg, p.CurrentStage) : 0;
            bool show = ruby > 0;
            if (rewardChip.gameObject.activeSelf != show)
            {
                rewardChip.gameObject.SetActive(show);
                firstClear.gameObject.SetActive(show);
            }
            if (show && (Ui.SetText(reward, "+" + ruby) || fitScale != Ui.CanvasScale(reward))) FitReward();
        }

        /// <summary>루비 칩 폭 = 3 + 아이콘 16 + 2 + 숫자 폭 + 6 (오른쪽 끝 고정), "첫 클리어"는 칩 왼쪽으로 4px 띄운다.</summary>
        void FitReward()
        {
            int tw = Mathf.CeilToInt(reward.preferredWidth);
            float chipW = 3 + 16 + 2 + tw + 6;
            rewardChip.sizeDelta = new Vector2(chipW, rewardChip.sizeDelta.y);
            var frt = firstClear.rectTransform;
            frt.anchoredPosition = new Vector2(-(4 + chipW + 4), frt.anchoredPosition.y);
            fitScale = Ui.CanvasScale(reward);
        }

        static void Center(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }
    }
}
