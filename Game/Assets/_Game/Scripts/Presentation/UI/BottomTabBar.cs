using System;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 맨 아래 탭 바 (01_game_design §13). 2단계부터 성장·장비·뽑기·도감이 열리고, 퀘스트(3단계)는 잠긴 탭으로 보여 준다 (D73 순서).
    /// 고른 탭은 금테·아이콘 3px 솟음·금색 글씨. 잠긴 탭은 누르면 언제 열리는지 알린다.
    /// 배경은 화면 아래 끝(안전 영역)까지 칠하고, 버튼은 안전 영역 위에 둔다.
    /// </summary>
    public sealed class BottomTabBar
    {
        public const int Grow = 0;
        public const int Equip = 1;
        public const int Gacha = 2;
        public const int Book = 3;
        public const int Quest = 4;

        /// <summary>지금 열린 단계 (이 단계 이하의 탭이 열림).</summary>
        const int OpenStage = 2;

        static readonly (string label, string icon, int stage)[] Tabs =
        {
            ("성장", "ico_tab_grow", 1),
            ("장비", "ico_tab_equip", 2),
            ("뽑기", "ico_tab_gacha", 2),
            ("도감", "ico_tab_book", 2),
            ("퀘스트", "ico_tab_quest", 3),
        };

        static readonly Color SelectedText = new Color32(255, 209, 72, 255);
        /// <summary>잠긴 탭 글씨: 갈색 바 위에서 읽히되 뒤로 물러나 보이게 (대비 약 3.4:1).</summary>
        static readonly Color LockedText = new Color32(150, 130, 120, 255);

        readonly Image[] glows = new Image[Tabs.Length];
        readonly RectTransform[] icons = new RectTransform[Tabs.Length];
        readonly Text[] labels = new Text[Tabs.Length];

        /// <summary>탭을 골랐다 (열린 탭만).</summary>
        public event Action<int> Selected;

        public int Current { get; private set; } = -1;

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
                bool open = stage <= OpenStage;
                var area = Ui.BottomLeft(Ui.Rect(root, "Tab_" + label), x0 + i * cell, safeBottom, cell, h);

                if (open)
                {
                    // 금테 위 끝을 낮춰서, 3px 솟은 아이콘이 테두리에 부딪힌 것이 아니라 일부러 튀어나온 것으로 보이게
                    glows[i] = UiSkin.Frame(area, "Selected", "tab_on");
                    Ui.Stretch(glows[i].rectTransform, 3, 7, 3, 2);
                    glows[i].enabled = false;
                }

                var ico = UiSkin.Icon(area, "Icon", icon);
                icons[i] = ico.rectTransform;
                icons[i].anchorMin = icons[i].anchorMax = new Vector2(0.5f, 1f);
                icons[i].pivot = new Vector2(0.5f, 1f);
                icons[i].anchoredPosition = new Vector2(0, -6);
                if (!open)
                {
                    ico.color = new Color(0.45f, 0.45f, 0.52f, 1f);
                    var lockIcon = UiSkin.Icon(area, "Lock", "ico_lock");
                    var lrt = lockIcon.rectTransform;
                    lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 1f);
                    lrt.pivot = new Vector2(0f, 1f);
                    lrt.anchoredPosition = new Vector2(4, -20);
                }

                labels[i] = Ui.Label(area, "Label", 10, open ? Ui.Text : LockedText, TextAnchor.MiddleCenter, bold: true);
                Ui.TopLeft(labels[i].rectTransform, 0, 32, cell, 14);
                labels[i].text = label;

                var hit = area.gameObject.AddComponent<Image>();
                hit.color = new Color(0, 0, 0, 0);
                var button = area.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                int tab = i;
                if (open)
                {
                    button.onClick.AddListener(() => Select(tab));
                }
                else
                {
                    // "n단계"는 개발 일정 용어라 개발 빌드(에디터 포함)에서만 쓰고, 출시 빌드에서는 플레이어가 알아듣는 말로
                    string message = Debug.isDebugBuild ? $"{label} — {stage}단계에서 열려요" : $"{label} — 다음 업데이트에서 열려요";
                    button.onClick.AddListener(() => banner.Show(message, new Color32(255, 214, 120, 255), 1.4f));
                }
            }
        }

        /// <summary>탭을 고른다: 고른 탭만 금테·솟은 아이콘·금색 글씨, 그리고 Selected를 알린다.</summary>
        public void Select(int tab)
        {
            if (tab < 0 || tab >= Tabs.Length || glows[tab] == null) return;
            Current = tab;
            for (int i = 0; i < Tabs.Length; i++)
            {
                if (glows[i] == null) continue;
                bool on = i == tab;
                glows[i].enabled = on;
                icons[i].anchoredPosition = new Vector2(0, on ? -3 : -6);
                labels[i].color = on ? SelectedText : Ui.Text;
            }
            Selected?.Invoke(tab);
        }
    }
}
