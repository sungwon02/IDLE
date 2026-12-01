using System;
using System.Collections.Generic;
using UnityEngine;

namespace IdleGame.Presentation
{
    // ---- 그림 시트 메타데이터 (Tools/pixel이 만든 *_anim.json, JsonUtility로 읽으므로 필드 이름을 파일과 같게 둔다)

    [Serializable]
    public sealed class SheetMeta
    {
        public int[] cell;
        public int[] pivot_px;
        public int ppu;
        public AnimMeta[] animations;
        public NamedSheet[] species;
        public NamedSheet[] bosses;
    }

    [Serializable]
    public sealed class AnimMeta
    {
        public string name;
        public string label;
        public int row;
        public int frames;
        public int[] durations_ms;
        public bool loop;
        public int hit_frame = -1;
    }

    [Serializable]
    public sealed class NamedSheet
    {
        public string name;
        public string label;
        public string sheet;
        public string sheet_alt;
        public int[] chapters;
    }

    /// <summary>동작 하나 (프레임 그림 + 프레임 시간).</summary>
    public sealed class SpriteAnim
    {
        public string Name;
        public Sprite[] Frames;
        public float[] Durations;
        public bool Loop;
        /// <summary>공격 판정 프레임 (없으면 -1).</summary>
        public int HitFrame = -1;
        public float Length;
        /// <summary>동작 시작부터 판정 프레임이 보이기 시작할 때까지(초).</summary>
        public float HitTime;

        public int FrameAt(float t)
        {
            if (Frames.Length == 0) return 0;
            float acc = 0;
            for (int i = 0; i < Durations.Length; i++)
            {
                acc += Durations[i];
                if (t < acc) return i;
            }
            return Frames.Length - 1;
        }
    }

    /// <summary>시트 한 장을 동작별 프레임으로 자른 것. 피벗은 칸의 발밑 가운데.</summary>
    public sealed class SpriteSheet
    {
        readonly Dictionary<string, SpriteAnim> anims = new Dictionary<string, SpriteAnim>();

        public string Key { get; private set; }
        public int CellWidth { get; private set; }
        public int CellHeight { get; private set; }

        public SpriteAnim Get(string name) => anims.TryGetValue(name, out var a) ? a : null;

        public static SpriteSheet Create(string key, Texture2D tex, SheetMeta meta)
        {
            var sheet = new SpriteSheet { Key = key, CellWidth = meta.cell[0], CellHeight = meta.cell[1] };
            int cw = meta.cell[0], ch = meta.cell[1];
            var pivot = new Vector2(meta.pivot_px[0] / (float)cw, (ch - 1 - meta.pivot_px[1]) / (float)ch);
            int ppu = meta.ppu > 0 ? meta.ppu : ScreenLayout.Ppu;
            foreach (var a in meta.animations)
            {
                var anim = new SpriteAnim
                {
                    Name = a.name,
                    Loop = a.loop,
                    Frames = new Sprite[a.frames],
                    Durations = new float[a.frames],
                    HitFrame = a.hit_frame,
                };
                for (int f = 0; f < a.frames; f++)
                {
                    var rect = new Rect(f * cw, tex.height - (a.row + 1) * ch, cw, ch);
                    anim.Frames[f] = Sprite.Create(tex, rect, pivot, ppu, 0, SpriteMeshType.FullRect);
                    anim.Frames[f].name = $"{key}_{a.name}_{f}";
                    anim.Durations[f] = (a.durations_ms != null && f < a.durations_ms.Length ? a.durations_ms[f] : 100) / 1000f;
                    anim.Length += anim.Durations[f];
                    if (f < a.hit_frame) anim.HitTime += anim.Durations[f];
                }
                sheet.anims[a.name] = anim;
            }
            return sheet;
        }
    }

    /// <summary>그림 시트를 Resources/Art에서 읽고 한 번만 자른다.</summary>
    public static class ArtLibrary
    {
        const string HeroDir = "Art/Hero";
        const string MonsterDir = "Art/Monsters";
        const string BossDir = "Art/Bosses";

        static readonly Dictionary<string, SpriteSheet> Cache = new Dictionary<string, SpriteSheet>();
        static SheetMeta heroMeta, monsterMeta, bossMeta;

        public static SpriteSheet Hero()
        {
            heroMeta = heroMeta ?? LoadMeta(HeroDir + "/hero_v2_anim");
            return Load(HeroDir, "hero_v2_anim_sheet.png", heroMeta);
        }

        public static SpriteSheet Monster(string species, bool alt)
        {
            monsterMeta = monsterMeta ?? LoadMeta(MonsterDir + "/monsters_anim");
            var s = Find(monsterMeta.species, species);
            return Load(MonsterDir, alt ? s.sheet_alt : s.sheet, monsterMeta);
        }

        public static SpriteSheet Boss(string name, bool alt)
        {
            bossMeta = bossMeta ?? LoadMeta(BossDir + "/bosses_anim");
            var s = Find(bossMeta.bosses, name);
            return Load(BossDir, alt ? s.sheet_alt : s.sheet, bossMeta);
        }

        public static string MonsterLabel(string species)
        {
            monsterMeta = monsterMeta ?? LoadMeta(MonsterDir + "/monsters_anim");
            return Find(monsterMeta.species, species).label;
        }

        public static string BossLabel(string name)
        {
            bossMeta = bossMeta ?? LoadMeta(BossDir + "/bosses_anim");
            return Find(bossMeta.bosses, name).label;
        }

        static NamedSheet Find(NamedSheet[] list, string name)
        {
            foreach (var s in list)
            {
                if (s.name == name) return s;
            }
            throw new ArgumentException("그림 시트 이름 없음: " + name);
        }

        static SheetMeta LoadMeta(string path)
        {
            var text = Resources.Load<TextAsset>(path);
            if (text == null) throw new InvalidOperationException("그림 메타데이터 없음: Resources/" + path);
            return JsonUtility.FromJson<SheetMeta>(text.text);
        }

        static SpriteSheet Load(string dir, string file, SheetMeta meta)
        {
            string path = dir + "/" + System.IO.Path.GetFileNameWithoutExtension(file);
            if (Cache.TryGetValue(path, out var sheet)) return sheet;
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null) throw new InvalidOperationException("그림 시트 없음: Resources/" + path);
            tex.filterMode = FilterMode.Point;
            sheet = SpriteSheet.Create(path, tex, meta);
            Cache[path] = sheet;
            return sheet;
        }
    }

    /// <summary>스프라이트 하나에 동작을 재생한다. 시간은 호출하는 쪽이 넘긴다.</summary>
    public sealed class SpriteAnimator
    {
        readonly SpriteRenderer renderer;
        SpriteSheet sheet;
        SpriteAnim anim;
        float time;
        float speed = 1f;
        int frame = -1;

        public SpriteAnimator(SpriteRenderer renderer)
        {
            this.renderer = renderer;
        }

        public SpriteSheet Sheet => sheet;
        public SpriteAnim Current => anim;
        public bool Finished { get; private set; }
        public bool IsPlaying(string name) => anim != null && anim.Name == name && !Finished;

        public void SetSheet(SpriteSheet s)
        {
            if (sheet == s) return;
            sheet = s;
            anim = null;
            frame = -1;
        }

        /// <summary>restart가 false면 같은 동작이 재생 중일 때 처음으로 되돌리지 않는다.</summary>
        public void Play(string name, float playSpeed = 1f, bool restart = false)
        {
            var a = sheet?.Get(name);
            if (a == null) return;
            speed = playSpeed;
            if (!restart && a == anim && (!Finished || !a.Loop)) return;
            anim = a;
            time = 0;
            Finished = false;
            frame = -1;
            Apply();
        }

        public void Tick(float dt)
        {
            if (anim == null) return;
            time += dt * speed;
            if (time >= anim.Length)
            {
                if (anim.Loop)
                {
                    time %= anim.Length;
                }
                else
                {
                    time = anim.Length;
                    Finished = true;
                }
            }
            Apply();
        }

        void Apply()
        {
            int f = anim.FrameAt(time);
            if (f == frame) return;
            frame = f;
            renderer.sprite = anim.Frames[f];
        }
    }
}
