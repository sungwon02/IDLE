using System;
using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 테스트 메뉴 (MVP 확인용). 원 상한 표시처럼 평소 플레이로는 확인하기 어려운 것을 확인한다.
    /// ⚠️ 출시 전에 끈다 (Enabled = false).
    /// </summary>
    public sealed class DevPanel
    {
        public static readonly bool Enabled = true;

        readonly RectTransform window;
        float resetArmedUntil;
        readonly Text resetLabel;

        public DevPanel(GameSession session, RectTransform battleArea, float width, Action resetProgress)
        {
            var open = Ui.Button(battleArea, "DevButton", "테스트", null, 10);
            Ui.TopLeft(open.Image.rectTransform, 6, 60, 44, 18);   // 왼쪽 "자동 보스" 칸 아래 (UI v1)
            open.Image.color = new Color32(60, 60, 70, 200);

            window = Ui.Box(battleArea, "DevWindow", new Color32(15, 17, 24, 235), raycast: true).rectTransform;
            float w = Mathf.Min(260, width - 20);
            Ui.TopLeft(window, (width - w) / 2, 50, w, 172);
            var title = Ui.Label(window, "Title", 12, Ui.Text, TextAnchor.MiddleCenter, bold: true);
            Ui.TopLeft(title.rectTransform, 0, 4, w, 20);
            title.text = "테스트 메뉴 (출시 전 제거)";

            float bw = w - 20;
            Add(window, "원 ×1,000", 28, bw, () => session.DevAddWon(Math.Max(1e6, session.Player.Wallet.Won.Value * 999)));
            Add(window, "원 최대로 (9,999극)", 62, bw, () => session.DevAddWon(Won.Cap));
            var reset = Add(window, "처음부터 다시 (저장 삭제)", 96, bw, () =>
            {
                if (Time.unscaledTime < resetArmedUntil)
                {
                    resetProgress();
                    return;
                }
                resetArmedUntil = Time.unscaledTime + 3f;
            });
            resetLabel = reset.Label;
            reset.Image.color = new Color32(170, 60, 60, 255);
            Add(window, "닫기", 130, bw, () => window.gameObject.SetActive(false)).Image.color = Ui.ButtonOff;

            open.Button.onClick.AddListener(() => window.gameObject.SetActive(!window.gameObject.activeSelf));
            window.gameObject.SetActive(false);
        }

        static Ui.ButtonParts Add(RectTransform parent, string label, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var b = Ui.Button(parent, label, label, onClick, 12);
            Ui.TopLeft(b.Image.rectTransform, 10, y, w, 28);
            return b;
        }

        public void Refresh()
        {
            if (!window.gameObject.activeSelf) return;
            Ui.SetText(resetLabel, Time.unscaledTime < resetArmedUntil ? "한 번 더 누르면 삭제" : "처음부터 다시 (저장 삭제)");
        }
    }
}
