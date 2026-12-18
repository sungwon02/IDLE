using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// uGUI 요소를 코드로 만든다 (사용자가 에디터에서 손으로 연결할 일이 없게, D36).
    /// 좌표는 논리 픽셀. 1단계 글꼴은 아이폰 기본 글꼴 (D73).
    /// </summary>
    public static class Ui
    {
        public static readonly Color Text = new Color32(240, 240, 245, 255);
        public static readonly Color SubText = new Color32(160, 168, 186, 255);
        public static readonly Color WonColor = new Color32(255, 209, 72, 255);
        public static readonly Color RubyColor = new Color32(255, 92, 120, 255);
        public static readonly Color PanelColor = new Color32(24, 27, 38, 255);
        public static readonly Color RowColor = new Color32(37, 42, 58, 255);
        public static readonly Color ButtonColor = new Color32(58, 120, 216, 255);
        public static readonly Color ButtonOff = new Color32(70, 76, 92, 255);
        public static readonly Color TabOn = new Color32(70, 82, 112, 255);
        public static readonly Color TabOff = new Color32(40, 45, 62, 255);

        static Font font;

        public static Font Font
        {
            get
            {
                if (font != null) return font;
                string[] names = { "Apple SD Gothic Neo", "AppleSDGothicNeo-Regular", "Helvetica Neue", "Arial Unicode MS", "Arial" };
                try
                {
                    font = Font.CreateDynamicFontFromOSFont(names, 16);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Ui] 기기 글꼴을 못 불러옴: " + e.Message);
                }
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>부모의 위쪽 왼쪽을 기준으로 놓는다 (x 오른쪽, y 아래로).</summary>
        public static RectTransform TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
            rt.sizeDelta = new Vector2(Mathf.Round(w), Mathf.Round(h));
            return rt;
        }

        /// <summary>부모의 위쪽 오른쪽 기준 (x는 오른쪽 끝에서 왼쪽으로).</summary>
        public static RectTransform TopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-Mathf.Round(x), -Mathf.Round(y));
            rt.sizeDelta = new Vector2(Mathf.Round(w), Mathf.Round(h));
            return rt;
        }

        /// <summary>부모의 왼쪽 아래 기준 (월드와 같은 좌표).</summary>
        public static RectTransform BottomLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            rt.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
            rt.sizeDelta = new Vector2(Mathf.Round(w), Mathf.Round(h));
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Box(Transform parent, string name, Color color, bool raycast = false)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = PixelTextures.White;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Label(Transform parent, string name, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft,
            bool bold = false, bool shadow = true)
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Shadow>();
                s.effectColor = new Color(0, 0, 0, 0.6f);
                s.effectDistance = new Vector2(1, -1);
            }
            return t;
        }

        public sealed class ButtonParts
        {
            public Button Button;
            public Image Image;
            /// <summary>글씨·아이콘을 담는 칸 (버튼 크기와 같음). 눌린 그림(btn_*_down)으로 바뀌는 동안 이 칸만 2px 내린다 (PressShift).</summary>
            public RectTransform Content;
            public Text Label;
            public Text Sub;
        }

        /// <summary>단색 버튼. sub가 있으면 두 줄 (위: 작은 글씨, 아래: 굵은 글씨).</summary>
        public static ButtonParts Button(Transform parent, string name, string label, UnityAction onClick, int size = 12,
            bool twoLines = false)
        {
            var img = Box(parent, name, ButtonColor, raycast: true);
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(onClick);
            var content = Stretch(Rect(img.transform, "Content"));
            var parts = new ButtonParts { Button = b, Image = img, Content = content };
            if (twoLines)
            {
                parts.Label = Label(content, "Top", size - 1, Text, TextAnchor.MiddleCenter);
                Stretch(parts.Label.rectTransform, 2, 2, 2, 0);
                parts.Label.rectTransform.anchorMin = new Vector2(0, 0.5f);
                parts.Label.rectTransform.offsetMin = new Vector2(2, 0);
                parts.Sub = Label(content, "Bottom", size, Text, TextAnchor.MiddleCenter, bold: true);
                Stretch(parts.Sub.rectTransform, 2, 0, 2, 2);
                parts.Sub.rectTransform.anchorMax = new Vector2(1, 0.5f);
                parts.Sub.rectTransform.offsetMax = new Vector2(-2, 0);
            }
            else
            {
                parts.Label = Label(content, "Label", size, Text, TextAnchor.MiddleCenter, bold: true);
                Stretch(parts.Label.rectTransform);
            }
            parts.Label.text = label;
            return parts;
        }

        /// <summary>글씨를 바꾼다. 실제로 바뀌었으면 true (바뀔 때만 다시 배치하려고).</summary>
        public static bool SetText(Text t, string s)
        {
            if (t == null || t.text == s) return false;
            t.text = s;
            return true;
        }

        /// <summary>
        /// 전투 화면 위 글씨의 외곽선 (UI v1 다듬기, 05 §2 "글씨 크기와 외곽선"): 그림자 대신 어두운 외곽선 하나로 통일해서
        /// 뒤 배경 그림이 바뀌어도 읽히게 한다. 글씨는 shadow: false로 만든 뒤 붙인다.
        /// </summary>
        public static Outline AddOutline(Text t, float alpha = 0.85f)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.07f, 0.04f, 0.1f, alpha);
            o.effectDistance = new Vector2(1, -1);
            return o;
        }

        /// <summary>
        /// 글씨가 그려지는 캔버스 배율. 화면을 만드는 순간에는 CanvasScaler가 아직 배율을 적용하지 않아(1),
        /// 그때 잰 글씨 폭(preferredWidth)은 실제 배율에서와 1px 안팎 다를 수 있다 → 배율이 바뀌면 다시 잰다.
        /// </summary>
        public static float CanvasScale(Graphic g)
        {
            var c = g.canvas;
            return c != null ? c.scaleFactor : 1f;
        }

        /// <summary>
        /// 기본 그림자를 끈다 (금색 칩 위 진한 글씨처럼 그림자가 번져 보이는 곳). 외곽선(Outline)은 그대로 둔다
        /// — Outline도 Shadow를 물려받으므로 정확히 Shadow인 것만 끈다.
        /// </summary>
        public static void NoShadow(Text t)
        {
            foreach (var s in t.GetComponents<Shadow>())
            {
                if (s.GetType() == typeof(Shadow)) s.enabled = false;
            }
        }

        /// <summary>한쪽(왼쪽 아래 기준) 가장자리만 바꾼다: 늘어나는 글씨 칸의 왼쪽 여백.</summary>
        public static void SetLeft(RectTransform rt, float left)
        {
            var o = rt.offsetMin;
            if (!Mathf.Approximately(o.x, left)) rt.offsetMin = new Vector2(left, o.y);
        }
    }

    /// <summary>
    /// 가로 막대 (체력·경험치·진행). UI 키트의 홈(bar_bg) 안에 흰 바탕 채움(bar_fill)을 색으로 물들여 채운다.
    /// 채움은 테두리 안쪽 1픽셀 들여서, 폭은 픽셀 단위로 맞춘다.
    /// </summary>
    public sealed class Bar
    {
        const float TrailHold = 0.2f;
        const float TrailShrink = 0.25f;

        readonly RectTransform root;
        readonly RectTransform fill;
        readonly Image fillImage;
        float lastRatio = -1;
        float lastWidth = -1;
        float fillPx;

        // 깎인 양 잔상 (EnableTrail을 부른 막대만)
        RectTransform trail;
        Image trailImage;
        float trailPx;
        float holdLeft;
        float shrinkFrom;
        float shrinkT = 1f;

        public Bar(Transform parent, string name, Color color)
        {
            var bg = UiSkin.Frame(parent, name, "bar_bg");
            root = bg.rectTransform;
            fillImage = UiSkin.Frame(root, "Fill", "bar_fill");
            fillImage.color = color;
            fill = fillImage.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0, 1);
            fill.pivot = new Vector2(0, 0.5f);
            fill.anchoredPosition = new Vector2(1, 0);
            fill.sizeDelta = new Vector2(0, -2);
        }

        public RectTransform Root => root;

        /// <summary>앞 채움 폭 (픽셀).</summary>
        public float FillPixels => fillPx;

        /// <summary>잔상 폭 (픽셀, 잔상이 없으면 0).</summary>
        public float TrailPixels => trail == null ? 0 : Mathf.Round(trailPx);

        public void SetColor(Color c)
        {
            if (fillImage.color != c) fillImage.color = c;
        }

        /// <summary>
        /// 깎인 양 잔상 (보스 체력, 비평 3번): 앞 채움 뒤에 단색 채움을 하나 더 두고, 깎이면 0.2초 머문 뒤 0.25초에 걸쳐
        /// 앞 채움까지 줄어든다 (폭은 정수 픽셀). 매 프레임 Tick을 불러야 한다.
        /// </summary>
        public void EnableTrail(Color color)
        {
            if (trail != null) return;
            trailImage = UiSkin.Frame(root, "Trail", "bar_fill");
            trailImage.color = color;
            trail = trailImage.rectTransform;
            trail.anchorMin = Vector2.zero;
            trail.anchorMax = new Vector2(0, 1);
            trail.pivot = new Vector2(0, 0.5f);
            trail.anchoredPosition = new Vector2(1, 0);
            trail.sizeDelta = new Vector2(0, -2);
            trail.SetSiblingIndex(fill.GetSiblingIndex());   // 앞 채움 뒤에 그린다
            trailImage.enabled = false;
            trailPx = fillPx;
        }

        public void Set(double ratio)
        {
            float r = Mathf.Clamp01((float)ratio);
            float inner = Mathf.Max(0, root.sizeDelta.x - 2);
            if (Mathf.Approximately(r, lastRatio) && Mathf.Approximately(inner, lastWidth)) return;
            lastRatio = r;
            lastWidth = inner;
            float px = Mathf.Round(r * inner);
            if (trail != null)
            {
                if (px >= trailPx)
                {
                    trailPx = px;       // 늘었거나 새로 찼다: 잔상 없이 같이
                    holdLeft = 0f;
                    shrinkT = 1f;
                }
                else if (px < fillPx)
                {
                    holdLeft = TrailHold;   // 깎였다: 잔상은 지금 폭에 잠깐 머문다
                    shrinkT = 1f;
                }
            }
            fillPx = px;
            fill.sizeDelta = new Vector2(px, -2);
            fillImage.enabled = px >= 1;
            ApplyTrail();
        }

        public void Tick(float dt)
        {
            if (trail == null || trailPx <= fillPx) return;
            if (holdLeft > 0f)
            {
                holdLeft -= dt;
                if (holdLeft <= 0f)
                {
                    shrinkFrom = trailPx;
                    shrinkT = 0f;
                }
            }
            else if (shrinkT < 1f)
            {
                shrinkT = Mathf.Min(1f, shrinkT + dt / TrailShrink);
                trailPx = Mathf.Lerp(shrinkFrom, fillPx, shrinkT);
            }
            else
            {
                trailPx = fillPx;
            }
            ApplyTrail();
        }

        void ApplyTrail()
        {
            if (trail == null) return;
            float w = Mathf.Round(trailPx);
            trail.sizeDelta = new Vector2(w, -2);
            bool on = w > fillPx;
            if (trailImage.enabled != on) trailImage.enabled = on;
        }

        public void SetActive(bool on)
        {
            if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        }
    }

    /// <summary>떠오르며 사라지는 글씨 (피해량·획득량). 좌표는 월드와 같은 논리 픽셀.</summary>
    public sealed class FloatingTexts
    {
        sealed class Item
        {
            public Text Text;
            public Outline Outline;
            public Shadow Drop;
            public Vector2 Start;
            public float Age;
            public float Life;
            public float Rise;
            public Color Color;
            public int Size;
            public int Pop;
        }

        /// <summary>처음 이 시간 동안은 글씨를 pop만큼 크게 그렸다가 원래 크기로 (늘리지 않고 글씨 크기만 바꿔 또렷함).</summary>
        const float PopTime = 0.07f;

        readonly RectTransform layer;
        readonly List<Item> active = new List<Item>();
        readonly Stack<Item> free = new Stack<Item>();

        public FloatingTexts(RectTransform layer)
        {
            this.layer = layer;
        }

        public void Spawn(string text, Vector2 at, Color color, int size = 11, bool bold = true, float life = 0.8f, float rise = 20f,
            int pop = 0)
        {
            Item it;
            if (free.Count > 0)
            {
                it = free.Pop();
                it.Text.gameObject.SetActive(true);
            }
            else
            {
                // 상용 방치형처럼 굵은 외곽선 숫자 (UI v1): 그림자 대신 어두운 외곽선 + 아래로 2px 진한 그림자 (두꺼워 보이게)
                it = new Item { Text = Ui.Label(layer, "Float", size, color, TextAnchor.LowerCenter, shadow: false) };
                it.Outline = it.Text.gameObject.AddComponent<Outline>();
                it.Outline.effectDistance = new Vector2(1, -1);
                it.Drop = it.Text.gameObject.AddComponent<Shadow>();
                it.Drop.effectDistance = new Vector2(0, -2);
                Ui.BottomLeft(it.Text.rectTransform, 0, 0, 200, 24);
                it.Text.rectTransform.pivot = new Vector2(0.5f, 0);
            }
            it.Text.text = text;
            it.Text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            it.Size = size;
            it.Pop = pop;
            it.Color = color;
            it.Start = at;
            it.Age = 0;
            it.Life = life;
            it.Rise = rise;
            it.Text.transform.SetAsLastSibling();
            Place(it);
            active.Add(it);
        }

        public void Tick(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var it = active[i];
                it.Age += dt;
                if (it.Age >= it.Life)
                {
                    it.Text.gameObject.SetActive(false);
                    active.RemoveAt(i);
                    free.Push(it);
                    continue;
                }
                Place(it);
            }
        }

        public void Clear()
        {
            foreach (var it in active)
            {
                it.Text.gameObject.SetActive(false);
                free.Push(it);
            }
            active.Clear();
        }

        static void Place(Item it)
        {
            float t = it.Age / it.Life;
            float ease = 1f - (1f - t) * (1f - t);
            it.Text.rectTransform.anchoredPosition = new Vector2(Mathf.Round(it.Start.x), Mathf.Round(it.Start.y + it.Rise * ease));
            int fs = it.Age < PopTime ? it.Size + it.Pop : it.Size;
            if (it.Text.fontSize != fs) it.Text.fontSize = fs;
            var c = it.Color;
            c.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            it.Text.color = c;
            if (it.Outline != null) it.Outline.effectColor = new Color(0.07f, 0.04f, 0.1f, 0.9f * c.a);
            if (it.Drop != null) it.Drop.effectColor = new Color(0.07f, 0.04f, 0.1f, 0.9f * c.a);
        }
    }

    /// <summary>전투 영역 가운데에 잠깐 뜨는 알림 (클리어·실패·레벨업).</summary>
    public sealed class Banner
    {
        readonly Text text;
        float left;
        float total;

        readonly RectTransform box;
        readonly Image plate;
        readonly Outline outline;
        readonly float maxWidth;

        /// <summary>금테 명판(plate) 위에 글씨를 띄운다 (UI v1). 명판 폭은 글씨에 맞춘다.</summary>
        public Banner(RectTransform parent, float y)
        {
            box = Ui.Rect(parent, "Banner");
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
            box.pivot = new Vector2(0.5f, 0.5f);
            box.anchoredPosition = new Vector2(0, -Mathf.Round(y));
            maxWidth = Mathf.Max(120, parent.sizeDelta.x - 12);
            plate = UiSkin.Frame(box, "Plate", "plate");
            Ui.Stretch(plate.rectTransform);
            text = Ui.Label(box, "Text", 18, Color.white, TextAnchor.MiddleCenter, bold: true, shadow: false);
            Ui.Stretch(text.rectTransform, 12, 0, 12, 1);
            outline = text.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(1, -1);
            box.gameObject.SetActive(false);
        }

        public void Show(string message, Color color, float seconds = 1.6f)
        {
            text.text = message;
            text.color = color;
            int lines = 1;
            foreach (char ch in message)
            {
                if (ch == '\n') lines++;
            }
            float w = Mathf.Min(maxWidth, Mathf.Ceil(text.preferredWidth) + 32);
            box.sizeDelta = new Vector2(Mathf.Round(w), lines > 1 ? 48 : 32);
            left = total = seconds;
            SetAlpha(1f);
            box.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (left <= 0) return;
            left -= dt;
            if (left <= 0)
            {
                box.gameObject.SetActive(false);
                return;
            }
            SetAlpha(Mathf.Clamp01(left / Mathf.Min(0.4f, total)));
        }

        void SetAlpha(float a)
        {
            var c = text.color;
            c.a = a;
            text.color = c;
            plate.color = new Color(1, 1, 1, a);
            outline.effectColor = new Color(0, 0, 0, 0.75f * a);
        }
    }
}
