using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    [Serializable]
    sealed class UiAtlasFile
    {
        public int ppu;
        public UiAtlasEntry[] sprites;
    }

    [Serializable]
    sealed class UiAtlasEntry
    {
        public string name;
        public string file;
        public int w;
        public int h;
        public int[] border;
    }

    /// <summary>
    /// UI 픽셀 키트 (Tools/pixel/ui_v1.py → Art/ui → Resources/Art/UI). 이름으로 스프라이트를 꺼낸다.
    /// 9-slice 테두리는 ui_atlas.json의 border(왼쪽·아래·오른쪽·위). 그림 한 칸 = 논리 픽셀 한 칸 (PPU 32 = 캔버스 기준).
    /// 키트가 없으면 흰 1×1로 대신해서 게임은 계속 돈다 (경고 로그만).
    /// </summary>
    public static class UiSkin
    {
        const string Dir = "Art/UI";

        static Dictionary<string, UiAtlasEntry> entries;
        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static bool Has(string name)
        {
            Load();
            return entries.ContainsKey(name);
        }

        public static Sprite Get(string name)
        {
            Load();
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            if (!entries.TryGetValue(name, out var e))
            {
                Debug.LogWarning("[UiSkin] 그림 없음: " + name);
                return Cache[name] = PixelTextures.White;
            }
            var tex = Resources.Load<Texture2D>(Dir + "/" + System.IO.Path.GetFileNameWithoutExtension(e.file));
            if (tex == null)
            {
                Debug.LogWarning("[UiSkin] 그림 파일 없음: Resources/" + Dir + "/" + e.file);
                return Cache[name] = PixelTextures.White;
            }
            tex.filterMode = FilterMode.Point;
            var b = e.border != null && e.border.Length == 4 ? new Vector4(e.border[0], e.border[1], e.border[2], e.border[3]) : Vector4.zero;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ScreenLayout.Ppu, 0,
                SpriteMeshType.FullRect, b);
            s.name = name;
            return Cache[name] = s;
        }

        static void Load()
        {
            if (entries != null) return;
            entries = new Dictionary<string, UiAtlasEntry>();
            var text = Resources.Load<TextAsset>(Dir + "/ui_atlas");
            if (text == null)
            {
                Debug.LogWarning("[UiSkin] UI 키트 없음: Resources/" + Dir + "/ui_atlas.json");
                return;
            }
            var file = JsonUtility.FromJson<UiAtlasFile>(text.text);
            if (file?.sprites == null) return;
            foreach (var e in file.sprites)
            {
                if (e != null && !string.IsNullOrEmpty(e.name)) entries[e.name] = e;
            }
        }

        // ------------------------------------------------------------ 그리기 도우미

        /// <summary>9-slice 틀 (패널·버튼 바탕·줄 바탕).</summary>
        public static Image Frame(Transform parent, string name, string sprite, bool raycast = false)
        {
            var img = Ui.Box(parent, name, Color.white, raycast);
            img.sprite = Get(sprite);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1;
            return img;
        }

        /// <summary>
        /// 아이콘 (그림 크기 그대로: 그림 1칸 = 논리 픽셀 1칸). SetNativeSize는 쓰지 않는다 —
        /// 만드는 순간에는 캔버스 기준 PPU가 아직 기본값(100)이라 크기가 3배 남짓으로 잘못 나온다.
        /// </summary>
        public static Image Icon(Transform parent, string name, string sprite)
        {
            var img = Ui.Box(parent, name, Color.white);
            var s = Get(sprite);
            img.sprite = s;
            img.type = Image.Type.Simple;
            float w = s == PixelTextures.White ? 16 : s.rect.width;
            float h = s == PixelTextures.White ? 16 : s.rect.height;
            img.rectTransform.sizeDelta = new Vector2(w, h);
            return img;
        }

        public static void SetFrame(Image img, string sprite)
        {
            var s = Get(sprite);
            if (img.sprite != s) img.sprite = s;
        }

        /// <summary>
        /// 키트 버튼. style은 btn_green·btn_blue·btn_red·btn_gold·btn_gray·chip_on·chip_off 등.
        /// 눌린 그림(style_down)이 있으면 누르는 동안 그 그림으로 바꾸고 글씨·아이콘도 2px 내린다 (PressShift).
        /// 없으면(칩) 누르는 동안 살짝 어두워진다.
        /// </summary>
        public static Ui.ButtonParts Button(Transform parent, string name, string style, string label, UnityAction onClick,
            int size = 12, bool twoLines = false)
        {
            var parts = Ui.Button(parent, name, label, onClick, size, twoLines);
            parts.Image.sprite = Get(style);
            parts.Image.type = Image.Type.Sliced;
            parts.Image.pixelsPerUnitMultiplier = 1;
            parts.Image.color = Color.white;
            var colors = parts.Button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.disabledColor = Color.white;
            parts.Button.colors = colors;
            if (Has(style + "_down"))
            {
                parts.Button.transition = Selectable.Transition.SpriteSwap;
                SetPressed(parts, style);
                parts.Image.gameObject.AddComponent<PressShift>().Init(parts.Button, parts.Content);
            }
            return parts;
        }

        /// <summary>버튼 바탕을 바꾼다 (눌린 그림도 같은 색으로). 눌린 그림이 없는 칩은 바탕만 바꾼다.</summary>
        public static void SetStyle(Ui.ButtonParts parts, string style)
        {
            SetFrame(parts.Image, style);
            if (parts.Button.transition == Selectable.Transition.SpriteSwap) SetPressed(parts, style);
        }

        static void SetPressed(Ui.ButtonParts parts, string style)
        {
            var s = Get(Has(style + "_down") ? style + "_down" : style);
            var state = parts.Button.spriteState;
            if (state.pressedSprite == s) return;
            state.pressedSprite = s;
            parts.Button.spriteState = state;
        }
    }
}
