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
            var open = UiSkin.Button(battleArea, "DevButton", "btn_gray", "테스트", null, 10);
            Ui.TopLeft(open.Image.rectTransform, 6, 6, 44, 18);   // 왼쪽 위 (자동 도전 칩은 [도전] 아래로 옮김)

            window = UiSkin.Frame(battleArea, "DevWindow", "panel", raycast: true).rectTransform;
            float w = Mathf.Min(260, width - 20);
            Ui.TopLeft(window, (width - w) / 2, 50, w, 180);
            var title = Ui.Label(window, "Title", 12, Ui.Text, TextAnchor.MiddleCenter, bold: true);
            Ui.TopLeft(title.rectTransform, 0, 8, w, 18);
            title.text = "테스트 메뉴 (출시 전 제거)";

            float bw = w - 24;
            Add(window, "btn_blue", "원 ×1,000", 32, bw, () => session.DevAddWon(Math.Max(1e6, session.Player.Wallet.Won.Value * 999)));
            Add(window, "btn_blue", "원 최대로 (9,999극)", 66, bw, () => session.DevAddWon(Won.Cap));
            var reset = Add(window, "btn_red", "처음부터 다시 (저장 삭제)", 100, bw, () =>
            {
                if (Time.unscaledTime < resetArmedUntil)
                {
                    resetProgress();
                    return;
                }
                resetArmedUntil = Time.unscaledTime + 3f;
            });
            resetLabel = reset.Label;
            Add(window, "btn_gray", "닫기", 134, bw, () => window.gameObject.SetActive(false));

            open.Button.onClick.AddListener(() => window.gameObject.SetActive(!window.gameObject.activeSelf));
            window.gameObject.SetActive(false);
        }

        static Ui.ButtonParts Add(RectTransform parent, string style, string label, float y, float w, UnityEngine.Events.UnityAction onClick)
        {
            var b = UiSkin.Button(parent, label, style, label, onClick, 12);
            Ui.TopLeft(b.Image.rectTransform, 12, y, w, 30);
            return b;
        }

        public void Refresh()
        {
            if (!window.gameObject.activeSelf) return;
            Ui.SetText(resetLabel, Time.unscaledTime < resetArmedUntil ? "한 번 더 누르면 삭제" : "처음부터 다시 (저장 삭제)");
        }
    }
}
