using System.Collections.Generic;
using UnityEngine;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 전투 배경 (UI v1 다듬기): 챕터 색 하늘 + 챕터 그림 3겹(원경·중경·땅)을 이동할 때 서로 다른 속도로 흘려 깊이감을 준다.
    /// 그림은 Tools/pixel/bg_v1.py → Art/backgrounds → Resources/Art/Backgrounds (chNN_far·chNN_mid·chNN_ground, 가로로 이어 붙는 타일).
    /// 그림이 없으면 예전 임시 땅(바둑판)으로 대신한다. 위치는 정수 논리 픽셀로 맞춘다 (반 픽셀 떨림 없음).
    /// </summary>
    public sealed class BattleBackground
    {
        const string Dir = "Art/Backgrounds";

        sealed class Layer
        {
            public float Factor;
            public int TileWidth;
            public float Y;
            public readonly List<SpriteRenderer> Tiles = new List<SpriteRenderer>();
        }

        static readonly (string name, float factor, int order)[] ArtLayers =
        {
            ("far", 0.2f, -18),
            ("mid", 0.5f, -15),
            ("ground", 1f, -10),
        };

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        readonly Transform root;
        readonly ScreenLayout layout;
        readonly ChapterArt chapters;
        readonly List<Layer> layers = new List<Layer>();
        readonly List<Object> owned = new List<Object>();
        int shownChapter = -1;

        public BattleBackground(Transform parent, ScreenLayout layout, ChapterArt chapters)
        {
            this.layout = layout;
            this.chapters = chapters;
            root = new GameObject("Background").transform;
            root.SetParent(parent, false);
        }

        /// <summary>그림이 있는 챕터인지 (없으면 임시 땅).</summary>
        public bool HasArt { get; private set; }

        public void Show(int chapter)
        {
            if (chapter == shownChapter) return;
            shownChapter = chapter;
            Clear();
            var ch = chapters.Get(chapter);
            BuildSky(ch);
            HasArt = TryBuildArt(chapters.Index(chapter));
            if (!HasArt) BuildFallbackGround(ch);
            Place(0);
        }

        /// <summary>
        /// 이동한 거리(논리 픽셀)에 맞춰 겹마다 다른 속도로 흘린다. 첫 타일은 한 장 왼쪽에서 시작한다
        /// (전투 화면이 흔들려 오른쪽으로 1px 밀려도 왼쪽 끝이 비지 않게, 개수는 오른쪽 끝까지 덮을 만큼 넉넉함).
        /// </summary>
        public void Place(float scroll)
        {
            foreach (var l in layers)
            {
                float off = Mathf.Repeat(scroll * l.Factor, l.TileWidth);
                for (int i = 0; i < l.Tiles.Count; i++)
                {
                    l.Tiles[i].transform.localPosition = ScreenLayout.ToWorld((i - 1) * l.TileWidth - off, l.Y);
                }
            }
        }

        public void Destroy()
        {
            Clear();
            Object.Destroy(root.gameObject);
        }

        void Clear()
        {
            foreach (var l in layers)
            {
                foreach (var t in l.Tiles)
                {
                    if (t != null) Object.Destroy(t.gameObject);
                }
            }
            layers.Clear();
            foreach (var o in owned)
            {
                if (o != null) Object.Destroy(o);
            }
            owned.Clear();
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
        }

        /// <summary>
        /// 땅선부터 화면 맨 위까지 칠한다. 띠 6개는 전투 영역 하늘(땅선~전투 영역 위 끝, 224픽셀) 안에서만 나눠
        /// 배경 그림을 그릴 때 기준으로 삼은 하늘(bg_v1.py sky_rows)과 같게 하고, 그 위(HUD 뒤)는 skyTop 한 색으로 둔다.
        /// </summary>
        void BuildSky(ChapterDef ch)
        {
            int skyHeight = Mathf.CeilToInt(layout.Height - layout.GroundY) + 1;
            int bandHeight = Mathf.RoundToInt(layout.BattleTop - layout.GroundY);
            var tex = PixelTextures.Sky(skyHeight, ChapterArt.Hex(ch.skyTop), ChapterArt.Hex(ch.skyBottom), 6, bandHeight);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 1, skyHeight), Vector2.zero, ScreenLayout.Ppu, 0, SpriteMeshType.FullRect);
            owned.Add(tex);
            owned.Add(sprite);
            // 양옆으로 2px씩 더 깐다: 전투 화면이 흔들릴 때(치명타 좌우 1px) 가장자리가 비지 않게
            var sky = NewRenderer("Sky", -20, sprite);
            sky.transform.localPosition = ScreenLayout.ToWorld(-2, layout.GroundY);
            sky.transform.localScale = new Vector3(Mathf.Ceil(layout.Width) + 4, 1, 1);
        }

        bool TryBuildArt(int index)
        {
            var sprites = new Sprite[ArtLayers.Length];
            for (int i = 0; i < ArtLayers.Length; i++)
            {
                sprites[i] = Load($"ch{index:00}_{ArtLayers[i].name}");
                if (sprites[i] == null) return false;
            }
            for (int i = 0; i < ArtLayers.Length; i++)
            {
                var (name, factor, order) = ArtLayers[i];
                var s = sprites[i];
                var layer = new Layer
                {
                    Factor = factor,
                    TileWidth = Mathf.RoundToInt(s.rect.width),
                    Y = name == "ground" ? layout.BattleBottom : layout.GroundY,
                };
                int count = Mathf.CeilToInt(layout.Width / layer.TileWidth) + 2;
                for (int t = 0; t < count; t++) layer.Tiles.Add(NewRenderer($"{name}_{t}", order, s));
                layers.Add(layer);
            }
            return true;
        }

        void BuildFallbackGround(ChapterDef ch)
        {
            int w = Mathf.CeilToInt(layout.Width) + 64;
            int h = (int)ScreenLayout.GroundHeight;
            var tex = PixelTextures.Ground(w, h, ChapterArt.Hex(ch.grass), ChapterArt.Hex(ch.ground), ChapterArt.Hex(ch.groundAlt));
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, ScreenLayout.Ppu, 0, SpriteMeshType.FullRect);
            owned.Add(tex);
            owned.Add(sprite);
            var layer = new Layer { Factor = 1f, TileWidth = 32, Y = layout.BattleBottom };
            layer.Tiles.Add(NewRenderer("Ground", -10, sprite));
            layers.Add(layer);
        }

        SpriteRenderer NewRenderer(string name, int order, Sprite sprite)
        {
            var r = new GameObject(name).AddComponent<SpriteRenderer>();
            r.transform.SetParent(root, false);
            r.sortingOrder = order;
            r.sprite = sprite;
            return r;
        }

        static Sprite Load(string name)
        {
            if (Cache.TryGetValue(name, out var s) && s != null) return s;
            var tex = Resources.Load<Texture2D>(Dir + "/" + name);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.zero, ScreenLayout.Ppu, 0, SpriteMeshType.FullRect);
            s.name = name;
            Cache[name] = s;
            return s;
        }
    }
}
