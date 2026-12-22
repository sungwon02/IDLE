using System;
using System.Collections.Generic;
using IdleGame.Domain;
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
        readonly List<Sprite> sprites = new List<Sprite>();
        Texture2D texture;
        /// <summary>실행 중에 만든 텍스처(PNG를 풀어 만든 것)라 내려놓을 때 지운다. 아니면 Resources 에셋이라 UnloadAsset.</summary>
        bool ownsTexture;

        public string Key { get; private set; }
        public int CellWidth { get; private set; }
        public int CellHeight { get; private set; }

        public SpriteAnim Get(string name) => anims.TryGetValue(name, out var a) ? a : null;

        public static SpriteSheet Create(string key, Texture2D tex, SheetMeta meta, bool ownsTexture = false)
        {
            var sheet = new SpriteSheet
            {
                Key = key, CellWidth = meta.cell[0], CellHeight = meta.cell[1], texture = tex, ownsTexture = ownsTexture,
            };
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
                    sheet.sprites.Add(anim.Frames[f]);
                    anim.Durations[f] = (a.durations_ms != null && f < a.durations_ms.Length ? a.durations_ms[f] : 100) / 1000f;
                    anim.Length += anim.Durations[f];
                    if (f < a.hit_frame) anim.HitTime += anim.Durations[f];
                }
                sheet.anims[a.name] = anim;
            }
            return sheet;
        }

        /// <summary>스프라이트를 지우고 텍스처를 내려놓는다 (무기 시트를 바꿀 때 메모리를 돌려받으려고).</summary>
        public void Release()
        {
            foreach (var s in sprites)
            {
                if (s == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(s);
                else UnityEngine.Object.DestroyImmediate(s);
            }
            sprites.Clear();
            anims.Clear();
            if (texture != null)
            {
                if (!ownsTexture) Resources.UnloadAsset(texture);
                else if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
                else UnityEngine.Object.DestroyImmediate(texture);
            }
            texture = null;
        }
    }

    /// <summary>그림 시트를 Resources/Art에서 읽고 한 번만 자른다.</summary>
    public static class ArtLibrary
    {
        const string HeroDir = "Art/Hero";
        const string HeroWeaponDir = "Art/Hero/Weapons";
        const string MonsterDir = "Art/Monsters";
        const string BossDir = "Art/Bosses";

        static readonly Dictionary<string, SpriteSheet> Cache = new Dictionary<string, SpriteSheet>();
        static SheetMeta heroMeta, monsterMeta, bossMeta;
        static string heroWeaponPath;

        /// <summary>기본 칼을 든 용사 (장착한 무기가 없을 때).</summary>
        public static SpriteSheet Hero()
        {
            heroMeta = heroMeta ?? LoadMeta(HeroDir + "/hero_v2_anim");
            return Load(HeroDir, "hero_v2_anim_sheet.png", heroMeta);
        }

        /// <summary>
        /// 장착한 무기를 든 용사 (D78·D81, Tools/pixel/gear_v1.py). 칸 배치·동작은 기본 시트와 같아서 메타데이터를 같이 쓴다.
        /// 무기 시트는 한 장만 캐시에 두고, 다른 무기로 바뀌면 앞의 시트를 내려놓는다 (24장을 다 들고 있지 않게).
        /// 그림이 없으면 경고만 남기고 기본 칼 시트를 쓴다.
        /// </summary>
        public static SpriteSheet Hero(int weaponIndex)
        {
            if (weaponIndex < 0 || EquipmentCatalog.SlotOf(weaponIndex) != EquipSlot.Weapon) return Hero();
            heroMeta = heroMeta ?? LoadMeta(HeroDir + "/hero_v2_anim");
            string file = $"hero_v2_{EquipmentCatalog.GradeKey(EquipmentCatalog.GradeOf(weaponIndex))}_{EquipmentCatalog.StepOf(weaponIndex)}_sheet.png";
            string path = HeroWeaponDir + "/" + System.IO.Path.GetFileNameWithoutExtension(file);
            if (Cache.TryGetValue(path, out var sheet)) return sheet;
            // 새 시트를 다 만든 뒤에만 앞의 무기 시트를 내려놓는다 (만들다 실패해도 지금 그림을 지우지 않게)
            sheet = LoadWeaponSheet(path);
            KeepOnlyWeaponSheet(sheet != null ? path : null);
            if (sheet == null) return Hero();
            Cache[path] = sheet;
            return sheet;
        }

        /// <summary>캐시에 둔 무기 시트를 keep 하나만 남기고 내려놓는다 (keep이 null이면 모두).</summary>
        static void KeepOnlyWeaponSheet(string keep)
        {
            if (heroWeaponPath != null && heroWeaponPath != keep && Cache.TryGetValue(heroWeaponPath, out var old))
            {
                Cache.Remove(heroWeaponPath);
                old.Release();
            }
            heroWeaponPath = keep;
        }

        /// <summary>
        /// PNG 그대로 넣은 무기 시트(.bytes, ProjectSetup.ArtCopies의 asBytes — 앱 크기를 줄이려고)를 풀어 자른다.
        /// 파일이 없거나, 풀리지 않거나, 기본 시트의 칸 배치보다 작으면 경고만 남기고 null (부르는 쪽이 기본 칼 그림을 씀).
        /// </summary>
        static SpriteSheet LoadWeaponSheet(string path)
        {
            var png = Resources.Load<TextAsset>(path);
            if (png == null)
            {
                Debug.LogWarning("[ArtLibrary] 무기를 든 용사 그림 없음: Resources/" + path + ".bytes — 기본 칼 그림을 씀");
                return null;
            }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = path };
            bool decoded = tex.LoadImage(png.bytes, true);
            Resources.UnloadAsset(png);
            int needW = 0, needH = 0;
            foreach (var a in heroMeta.animations)
            {
                needW = Math.Max(needW, a.frames * heroMeta.cell[0]);
                needH = Math.Max(needH, (a.row + 1) * heroMeta.cell[1]);
            }
            if (!decoded || tex.width < needW || tex.height < needH)
            {
                Debug.LogWarning($"[ArtLibrary] 무기를 든 용사 그림을 쓸 수 없음 ({path}: {tex.width}×{tex.height}, 필요 {needW}×{needH}) — 기본 칼 그림을 씀");
                DestroyTexture(tex);
                return null;
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            try
            {
                return SpriteSheet.Create(path, tex, heroMeta, ownsTexture: true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ArtLibrary] 무기를 든 용사 그림을 자르지 못함 ({path}): {ex.Message} — 기본 칼 그림을 씀");
                DestroyTexture(tex);
                return null;
            }
        }

        static void DestroyTexture(Texture2D tex)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(tex);
            else UnityEngine.Object.DestroyImmediate(tex);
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

        /// <summary>칸 배치가 같은 다른 시트로 바꾼다 (장착 무기가 바뀐 용사, D78). 지금 동작·시간·속도는 그대로 이어 간다.</summary>
        public void SwapSheet(SpriteSheet s)
        {
            if (s == null || sheet == s) return;
            sheet = s;
            if (anim == null) return;
            anim = s.Get(anim.Name);
            frame = -1;
            if (anim != null) Apply();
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
