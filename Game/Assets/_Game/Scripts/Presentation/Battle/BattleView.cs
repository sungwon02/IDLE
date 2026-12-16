using IdleGame.Core;
using IdleGame.Domain;
using UnityEngine;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 전투 연출 (월드 스프라이트). 규칙은 Domain의 Battle이 정하고, 여기서는 상태·이벤트를 보고 그리기만 한다.
    /// - 이동: 용사는 달리기, 땅이 왼쪽으로 흐르고 다음 적이 오른쪽에서 다가온다.
    /// - 전투: 다음 공격이 맞는 순간에 공격 동작의 판정 프레임이 보이도록 미리 동작을 시작한다.
    /// </summary>
    public sealed class BattleView
    {
        sealed class Unit
        {
            public readonly GameObject Go;
            public readonly SpriteRenderer Renderer;
            public readonly SpriteAnimator Anim;
            public float X;
            public float Y;
            public float Flash;
            public string Species;
            public bool IsBoss;
            public Vector2Int Bounds;

            public Unit(string name, Transform parent, int order)
            {
                Go = new GameObject(name);
                Go.transform.SetParent(parent, false);
                Renderer = Go.AddComponent<SpriteRenderer>();
                Renderer.sortingOrder = order;
                Anim = new SpriteAnimator(Renderer);
            }

            public void Place()
            {
                Go.transform.localPosition = ScreenLayout.ToWorld(X, Y);
                Renderer.color = Flash > 0 ? new Color(1f, 0.45f, 0.45f, 1f) : Color.white;
            }

            public void Show(bool on)
            {
                if (Go.activeSelf != on) Go.SetActive(on);
            }
        }

        const float HeroX = 92f;
        const float Reach = 45f;          // 용사 피벗에서 적의 왼쪽 끝까지
        const float FlashTime = 0.1f;

        readonly GameSession session;
        readonly ScreenLayout layout;
        readonly ChapterArt chapters;
        readonly Transform root;
        readonly FloatingTexts floats;
        readonly Banner banner;
        readonly System.Random visualRandom = new System.Random();

        SpriteRenderer sky;
        SpriteRenderer ground;
        Texture2D skyTex;
        Texture2D groundTex;
        int shownChapter = -1;
        float scroll;

        readonly Unit hero;
        Unit enemy;
        Unit dying;
        float dyingLeft;

        public BattleView(GameSession session, ScreenLayout layout, ChapterArt chapters, Transform parent, FloatingTexts floats,
            Banner banner)
        {
            this.session = session;
            this.layout = layout;
            this.chapters = chapters;
            this.floats = floats;
            this.banner = banner;
            root = new GameObject("Battle").transform;
            root.SetParent(parent, false);

            sky = new GameObject("Sky").AddComponent<SpriteRenderer>();
            sky.transform.SetParent(root, false);
            sky.sortingOrder = -20;
            ground = new GameObject("Ground").AddComponent<SpriteRenderer>();
            ground.transform.SetParent(root, false);
            ground.sortingOrder = -10;

            hero = new Unit("Hero", root, 10) { X = HeroX, Y = layout.GroundY };
            hero.Anim.SetSheet(ArtLibrary.Hero());
            hero.Anim.Play("idle");
            enemy = new Unit("Enemy", root, 5);
            dying = new Unit("EnemyDying", root, 4);
            enemy.Show(false);
            dying.Show(false);

            RefreshBackground(true);
            SyncWithBattle();
        }

        public float GroundY => layout.GroundY;
        public Vector2 HeroHead => new Vector2(hero.X, layout.GroundY + 80);
        public bool EnemyVisible => enemy.Go.activeSelf;
        public bool EnemyIsBoss => enemy.IsBoss;
        public Vector2 EnemyHead => new Vector2(EnemyCenterX(enemy), layout.GroundY + enemy.Bounds.y + 6);
        public string EnemyName => enemy.Species == null ? "" : enemy.IsBoss ? ArtLibrary.BossLabel(enemy.Species) : ArtLibrary.MonsterLabel(enemy.Species);

        public void Destroy()
        {
            Object.Destroy(root.gameObject);
            if (skyTex != null) Object.Destroy(skyTex);
            if (groundTex != null) Object.Destroy(groundTex);
        }

        // ------------------------------------------------------------ 이벤트

        public void Handle(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.TravelStarted:
                    PrepareEnemy(e.Flag);
                    break;
                case GameEventType.EnemySpawned:
                    enemy.X = EngageX(enemy);
                    enemy.Anim.Play("idle");
                    break;
                case GameEventType.HeroAttacked:
                    enemy.Flash = FlashTime;
                    if (!enemy.Anim.IsPlaying("attack")) enemy.Anim.Play("hit", 1f, true);
                    floats.Spawn(KoreanNumberFormatter.Format(e.Amount) + (e.Flag ? "!" : ""), EnemyHead + new Vector2(Jitter(), 2),
                        e.Flag ? new Color32(255, 196, 48, 255) : Color.white, e.Flag ? 17 : 12, rise: e.Flag ? 26f : 20f);
                    break;
                case GameEventType.EnemyAttacked:
                    hero.Flash = FlashTime;
                    floats.Spawn(KoreanNumberFormatter.Format(e.Amount), HeroHead + new Vector2(Jitter() - 10, -6),
                        new Color32(255, 110, 110, 255), 10, life: 0.6f);
                    break;
                case GameEventType.EnemyKilled:
                    floats.Spawn("+" + KoreanNumberFormatter.Format(e.Amount) + "원", EnemyHead + new Vector2(0, 30), Ui.WonColor, 10,
                        life: 1.0f, rise: 10f);
                    StartDying();
                    break;
                case GameEventType.LevelUp:
                    floats.Spawn("레벨 업! Lv." + e.Int, HeroHead + new Vector2(0, 16), new Color32(120, 230, 255, 255), 12, life: 1.4f);
                    break;
                case GameEventType.HeroDied:
                    hero.Anim.Play("death", 1f, true);
                    banner.Show(e.Flag ? "보스 도전 실패: 쓰러짐" : "쓰러짐… 스테이지 처음부터", new Color32(255, 120, 120, 255), 1.8f);
                    break;
                case GameEventType.BossFailed:
                    if (e.Int == (int)BossFailReason.Time) banner.Show("보스 도전 실패: 시간 초과", new Color32(255, 160, 90, 255), 1.6f);
                    break;
                case GameEventType.StageCleared:
                    string reward = e.Amount > 0 ? $"  루비 +{e.Amount:0}" : "";
                    banner.Show($"{StageMath.Label(session.Config, e.Int)} 클리어!{reward}", new Color32(255, 230, 120, 255), 1.8f);
                    break;
                case GameEventType.StageRestarted:
                    enemy.Show(false);
                    dying.Show(false);
                    hero.Anim.Play("idle", 1f, true);
                    break;
            }
        }

        // ------------------------------------------------------------ 매 프레임

        public void Tick(float dt)
        {
            var b = session.Battle;
            RefreshBackground(false);

            // 이동: 땅이 흐르고 적이 다가온다 (적이 서 있는 자리까지 정확히 그 시간에 닿는 속도)
            if (b.Phase == BattlePhase.Travel && enemy.Go.activeSelf)
            {
                float target = EngageX(enemy);
                float start = SpawnX(enemy);
                float duration = Mathf.Max(0.05f, (float)b.PhaseDuration);
                float speed = (start - target) / duration;
                float t = 1f - (float)(b.PhaseRemaining / duration);
                enemy.X = Mathf.Lerp(start, target, Mathf.Clamp01(t));
                scroll += speed * dt;
                if (dying.Go.activeSelf) dying.X -= speed * dt;
            }
            ground.transform.localPosition = ScreenLayout.ToWorld(-Mathf.Repeat(scroll, 32f), layout.BattleBottom);

            TickHero(b, dt);
            TickEnemy(b, dt);

            if (dying.Go.activeSelf)
            {
                dying.Anim.Tick(dt);
                dyingLeft -= dt;
                if (dyingLeft <= 0 || dying.X < -80) dying.Show(false);
                dying.Place();
            }
        }

        void TickHero(Battle b, float dt)
        {
            var sheet = hero.Anim.Sheet;
            switch (b.Phase)
            {
                case BattlePhase.Travel:
                    hero.Anim.Play("run");
                    break;
                case BattlePhase.Fight:
                {
                    var attack = sheet.Get("attack");
                    float interval = (float)session.Stats.AttackInterval;
                    float speed = Mathf.Max(1f, attack.Length / (interval * 0.95f));
                    if (hero.Anim.IsPlaying("attack")) break;
                    if (b.HeroTimeToHit <= attack.HitTime / speed + 0.001f) hero.Anim.Play("attack", speed, true);
                    else hero.Anim.Play("idle");
                    break;
                }
                case BattlePhase.Dead:
                    hero.Anim.Play("death");
                    break;
                default:
                    hero.Anim.Play("idle");
                    break;
            }
            hero.Anim.Tick(dt);
            hero.Flash -= dt;
            hero.Y = layout.GroundY;
            hero.Place();
        }

        void TickEnemy(Battle b, float dt)
        {
            if (!enemy.Go.activeSelf) return;
            if (b.Phase == BattlePhase.Fight && b.Enemy != null)
            {
                var attack = enemy.Anim.Sheet.Get("attack");
                if (!enemy.Anim.IsPlaying("attack") && !enemy.Anim.IsPlaying("hit"))
                {
                    if (b.EnemyTimeToHit <= attack.HitTime + 0.001f) enemy.Anim.Play("attack", 1f, true);
                    else enemy.Anim.Play("idle");
                }
            }
            else if (!enemy.Anim.IsPlaying("hit"))
            {
                enemy.Anim.Play("idle");
            }
            enemy.Anim.Tick(dt);
            enemy.Flash -= dt;
            enemy.Y = layout.GroundY;
            enemy.Place();
        }

        // ------------------------------------------------------------ 적

        void PrepareEnemy(bool boss)
        {
            var ch = chapters.Get(StageMath.Chapter(session.Config, session.Player.CurrentStage));
            SpeciesRef pick = boss ? ch.boss : ch.monsters[visualRandom.Next(ch.monsters.Length)];
            enemy.IsBoss = boss;
            enemy.Species = pick.species;
            enemy.Bounds = ChapterArt.BoundsOf(pick.species);
            enemy.Anim.SetSheet(boss ? ArtLibrary.Boss(pick.species, pick.alt) : ArtLibrary.Monster(pick.species, pick.alt));
            enemy.Anim.Play("idle", 1f, true);
            enemy.Flash = 0;
            enemy.X = SpawnX(enemy);
            enemy.Y = layout.GroundY;
            enemy.Show(true);
            enemy.Place();
        }

        void StartDying()
        {
            // 쓰러지는 적은 따로 두고, 다음 적을 받을 칸을 비운다
            var t = dying;
            dying = enemy;
            enemy = t;
            enemy.Show(false);
            dying.Go.name = "EnemyDying";
            enemy.Go.name = "Enemy";
            dying.Renderer.sortingOrder = 4;
            enemy.Renderer.sortingOrder = 5;
            dying.Flash = 0;
            dying.Anim.Play("death", 1f, true);
            dyingLeft = (dying.Anim.Current?.Length ?? 0.5f) + 0.3f;
        }

        void SyncWithBattle()
        {
            // 불러온 직후 상태에 맞춘다 (보통은 이동 시작)
            var b = session.Battle;
            if (b.Phase == BattlePhase.Travel) PrepareEnemy(b.NextIsBoss);
        }

        float EngageX(Unit u) => HeroX + Reach + u.Bounds.x;

        float SpawnX(Unit u) => layout.Width + u.Bounds.x + 8;

        static float EnemyCenterX(Unit u) => u.X + (u.IsBoss ? 4 : 0);

        float Jitter() => visualRandom.Next(-6, 7);

        // ------------------------------------------------------------ 배경 (임시: 하늘과 땅)

        void RefreshBackground(bool force)
        {
            int chapter = StageMath.Chapter(session.Config, session.Player.CurrentStage);
            if (!force && chapter == shownChapter) return;
            shownChapter = chapter;
            var ch = chapters.Get(chapter);

            if (skyTex != null) Object.Destroy(skyTex);
            if (groundTex != null) Object.Destroy(groundTex);

            int skyHeight = Mathf.CeilToInt(layout.Height - layout.GroundY) + 1;
            skyTex = PixelTextures.Sky(skyHeight, ChapterArt.Hex(ch.skyTop), ChapterArt.Hex(ch.skyBottom));
            sky.sprite = Sprite.Create(skyTex, new Rect(0, 0, 1, skyHeight), Vector2.zero, ScreenLayout.Ppu, 0, SpriteMeshType.FullRect);
            sky.transform.localPosition = ScreenLayout.ToWorld(0, layout.GroundY);
            sky.transform.localScale = new Vector3(Mathf.Ceil(layout.Width) + 2, 1, 1);

            int w = Mathf.CeilToInt(layout.Width) + 64;
            int h = (int)ScreenLayout.GroundHeight;
            groundTex = PixelTextures.Ground(w, h, ChapterArt.Hex(ch.grass), ChapterArt.Hex(ch.ground), ChapterArt.Hex(ch.groundAlt));
            ground.sprite = Sprite.Create(groundTex, new Rect(0, 0, w, h), Vector2.zero, ScreenLayout.Ppu, 0, SpriteMeshType.FullRect);
        }
    }
}
