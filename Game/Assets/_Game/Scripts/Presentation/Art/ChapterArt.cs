using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleGame.Presentation
{
    [Serializable]
    public sealed class ChapterFile
    {
        public ChapterDef[] chapters;
    }

    [Serializable]
    public sealed class ChapterDef
    {
        public string name;
        public string skyTop;
        public string skyBottom;
        public string grass;
        public string ground;
        public string groundAlt;
        public SpeciesRef[] monsters;
        public SpeciesRef boss;
    }

    [Serializable]
    public sealed class SpeciesRef
    {
        public string species;
        public bool alt;
    }

    /// <summary>
    /// 챕터별 배경 색·몬스터·보스 (Resources/Data/chapters.json, D71). 챕터 11부터는 1~10을 다시 쓴다.
    /// 그림 크기(발밑에서 머리까지, 피벗에서 왼쪽 끝까지)는 시트를 재서 적어 둔 값이다 (그림을 바꾸면 다시 잰다).
    /// </summary>
    public sealed class ChapterArt
    {
        static readonly Dictionary<string, Vector2Int> Bounds = new Dictionary<string, Vector2Int>
        {
            // x = 피벗에서 왼쪽 끝까지, y = 땅에서 머리 끝까지 (대기 동작 4프레임 기준, 2026-12-01 측정)
            { "slime", new Vector2Int(14, 25) },
            { "bat", new Vector2Int(29, 56) },
            { "goblin", new Vector2Int(25, 47) },
            { "skeleton", new Vector2Int(23, 50) },
            { "golem", new Vector2Int(29, 67) },
            { "king_slime", new Vector2Int(27, 58) },
            { "bat_lord", new Vector2Int(49, 84) },
            { "goblin_chief", new Vector2Int(48, 87) },
            { "skeleton_king", new Vector2Int(43, 92) },
            { "golem_titan", new Vector2Int(46, 108) },
        };

        readonly ChapterDef[] chapters;

        public ChapterArt()
        {
            var text = Resources.Load<TextAsset>("Data/chapters");
            if (text == null) throw new InvalidOperationException("챕터 데이터 없음: Resources/Data/chapters");
            chapters = JsonUtility.FromJson<ChapterFile>(text.text).chapters;
        }

        public ChapterDef Get(int chapter) => chapters[Index(chapter) - 1];

        /// <summary>그림·데이터에 쓰는 챕터 번호 (1~10, 11부터는 1~10을 다시 씀).</summary>
        public int Index(int chapter) => (Math.Max(1, chapter) - 1) % chapters.Length + 1;

        public static Vector2Int BoundsOf(string species) => Bounds.TryGetValue(species, out var b) ? b : new Vector2Int(24, 48);

        public static Color32 Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? (Color32)c : new Color32(255, 0, 255, 255);
        }
    }

    /// <summary>임시 배경용 텍스처를 코드로 만든다 (D73: 하늘과 땅).</summary>
    public static class PixelTextures
    {
        static Sprite white;

        /// <summary>UI·막대용 흰색 1×1 스프라이트.</summary>
        public static Sprite White
        {
            get
            {
                if (white != null) return white;
                var tex = New(1, 1);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply(false, true);
                white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0, 0), 1, 0, SpriteMeshType.FullRect);
                return white;
            }
        }

        public static Texture2D New(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
        }

        /// <summary>위에서 아래로 띠를 나눠 칠한 하늘 (폭 1, 높이 h).</summary>
        public static Texture2D Sky(int h, Color32 top, Color32 bottom, int bands = 6)
        {
            var tex = New(1, h);
            var px = new Color32[h];
            for (int y = 0; y < h; y++)
            {
                float t = 1f - y / (float)Mathf.Max(1, h - 1);                  // 0 = 아래, 1 = 위
                float stepped = Mathf.Floor(t * bands) / Mathf.Max(1, bands - 1);
                px[y] = Color32.Lerp(bottom, top, Mathf.Clamp01(stepped));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>땅 띠: 위쪽 풀 줄 + 32픽셀 주기의 바둑판 (흐르는 것이 보이게).</summary>
        public static Texture2D Ground(int w, int h, Color32 grass, Color32 ground, Color32 alt)
        {
            var tex = New(w, h);
            var px = new Color32[w * h];
            var grassDark = Color32.Lerp(grass, ground, 0.5f);
            for (int y = 0; y < h; y++)
            {
                int fromTop = h - 1 - y;
                for (int x = 0; x < w; x++)
                {
                    Color32 c;
                    if (fromTop < 3) c = grass;
                    else if (fromTop == 3) c = (x / 4) % 2 == 0 ? grassDark : grass;
                    else c = ((x / 16) + ((fromTop - 4) / 8)) % 2 == 0 ? ground : alt;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
