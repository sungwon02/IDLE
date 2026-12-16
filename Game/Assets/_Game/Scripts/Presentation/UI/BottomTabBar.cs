using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 맨 아래 탭 바 (01_game_design §13: 맨 아래 탭 바). 지금은 "성장"만 열려 있고,
    /// 장비·뽑기·도감(2단계)·퀘스트(3단계)는 잠긴 탭으로 보여 준다 (D73 순서). 누르면 언제 열리는지 알린다.
    /// 배경은 화면 아래 끝(안전 영역)까지 칠하고, 버튼은 안전 영역 위에 둔다.
    /// </summary>
    public sealed class BottomTabBar
    {
        static readonly (string label, string icon, int stage)[] Tabs =
        {
            ("성장", "ico_tab_grow", 0),
            ("장비", "ico_tab_equip", 2),
            ("뽑기", "ico_tab_gacha", 2),
            ("도감", "ico_tab_book", 2),
            ("퀘스트", "ico_tab_quest", 3),
        };

        public BottomTabBar(RectTransform root, float screenWidth, float safeLeft, float safeWidth, float safeBottom, Banner banner)
        {
            float h = ScreenLayout.TabBarHeight;
            var bg = UiSkin.Frame(root, "TabBar", "tab_bar", raycast: true);
            Ui.BottomLeft(bg.rectTransform, -1, 0, screenWidth + 2, safeBottom + h);

            float cell = Mathf.Floor(safeWidth / Tabs.Length);
            float x0 = safeLeft + Mathf.Floor((safeWidth - cell * Tabs.Length) / 2);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (label, icon, stage) = Tabs[i];
                bool open = stage == 0;
                var area = Ui.BottomLeft(Ui.Rect(root, "Tab_" + label), x0 + i * cell, safeBottom, cell, h);

                if (open)
                {
                    var glow = UiSkin.Frame(area, "Selected", "tab_on");
                    Ui.Stretch(glow.rectTransform, 3, 4, 3, 2);
                }

                var ico = UiSkin.Icon(area, "Icon", icon);
                var irt = ico.rectTransform;
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1f);
                irt.pivot = new Vector2(0.5f, 1f);
                irt.anchoredPosition = new Vector2(0, -6);
                if (!open) ico.color = new Color(0.45f, 0.45f, 0.52f, 1f);

                if (!open)
                {
                    var lockIcon = UiSkin.Icon(area, "Lock", "ico_lock");
                    var lrt = lockIcon.rectTransform;
                    lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1f);
                    lrt.pivot = new Vector2(0f, 1f);
                    lrt.anchoredPosition = new Vector2(4, -20);
                }

                var text = Ui.Label(area, "Label", 10, open ? Ui.Text : Ui.SubText, TextAnchor.MiddleCenter, bold: true);
                Ui.TopLeft(text.rectTransform, 0, 32, cell, 14);
                text.text = label;

                var hit = area.gameObject.AddComponent<Image>();
                hit.color = new Color(0, 0, 0, 0);
                var button = area.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                if (!open)
                {
                    string message = $"{label} — {stage}단계에서 열려요";
                    button.onClick.AddListener(() => banner.Show(message, new Color32(255, 214, 120, 255), 1.4f));
                }
            }
        }
    }
}
