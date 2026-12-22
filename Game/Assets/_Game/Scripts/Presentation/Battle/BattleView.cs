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

        readonly BattleBackground background;
        float scroll;

        readonly Unit hero;
        /// <summary>용사 그림에 그려 넣은 무기 (장착 무기 번호, 없으면 -1 — D78).</summary>
        int heroWeapon;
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

            background = new BattleBackground(root, layout, chapters);

            hero = new Unit("Hero", root, 10) { X = HeroX, Y = layout.GroundY };
            heroWeapon = session.Equipment.Equipped(EquipSlot.Weapon);
            hero.Anim.SetSheet(ArtLibrary.Hero(heroWeapon));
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
            background.Destroy();
            Object.Destroy(root.gameObject);
        }

        // ------------------------------------------------------------ 이벤트

        public void Handle(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.TravelStarted:
                    PrepareEnemy(e.Flag);
                    if (e.Flag) banner.Show($"보스 등장! {EnemyName}", new Color32(255, 110, 110, 255), 1.2f);
                    break;
                case GameEventType.EnemySpawned:
                    enemy.X = EngageX(enemy);
                    enemy.Anim.Play("idle");
                    if (e.Flag) Shake(BossShake);
                    break;
                case GameEventType.HeroAttacked:
                    enemy.Flash = FlashTime;
                    if (!enemy.Anim.IsPlaying("attack")) enemy.Anim.Play("hit", 1f, true);
                    // 피해 숫자 (UI v1 다듬기): 일반 14 · 치명타 20(금색 + "!"), 처음 0.07초는 더 크게, 연속 타격은 좌우를 번갈아
                    if (e.Flag)
                    {
                        floats.Spawn(KoreanNumberFormatter.Format(e.Amount) + "!", EnemyHead + new Vector2(NextSide(ref hitSide), 2),
                            new Color32(255, 196, 48, 255), 20, life: 0.9f, rise: 34f, pop: 6);
                        Shake(CritShake);
                    }
                    else
                    {
                        floats.Spawn(KoreanNumberFormatter.Format(e.Amount), EnemyHead + new Vector2(NextSide(ref hitSide), 2), Color.white, 14,
                            life: 0.9f, rise: 24f, pop: 4);
                    }
                    break;
                case GameEventType.EnemyAttacked:
                    hero.Flash = FlashTime;
                    floats.Spawn(KoreanNumberFormatter.Format(e.Amount), HeroHead + new Vector2(NextSide(ref hurtSide) - 10, -6),
                        new Color32(255, 110, 110, 255), 12, life: 0.7f, pop: 4);
                    break;
                case GameEventType.EnemyKilled:
                    // 얻은 원은 엽전이 위 원 칸으로 날아가 칸 옆에 증가량으로 뜬다 (RewardFx·HudView). 획득 숫자는 HUD 한 곳에만
                    StartDying();
                    break;
                case GameEventType.LevelUp:
                    // 바로 띄우지 않고 모은다 (FlushLevelUp): 한 프레임에 여러 번 오르면 마지막 레벨만,
                    // 같은 프레임에 스테이지를 깨면 클리어 배너 둘째 줄로 (떠오르는 글씨가 배너를 덮지 않게)
                    pendingLevel = Mathf.Max(pendingLevel, e.Int);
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
                    string levelLine = pendingLevel > 0 ? $"\n<size=12>레벨 업! Lv.{pendingLevel}</size>" : "";
                    pendingLevel = 0;
                    banner.Show($"{StageMath.Label(session.Config, e.Int)} 클리어!{reward}{levelLine}", new Color32(255, 230, 120, 255), 1.8f);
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
            StepShake();
            FlushLevelUp();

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
            background.Place(scroll);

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
            // 장착 무기가 바뀌면 그 무기를 든 시트로 (지금 동작은 그대로 이어 감)
            int weapon = session.Equipment.Equipped(EquipSlot.Weapon);
            if (weapon != heroWeapon)
            {
                heroWeapon = weapon;
                hero.Anim.SwapSheet(ArtLibrary.Hero(weapon));
            }
            var sheet = hero.Anim.Sheet;
            switch (b.Phase)
            {
                case BattlePhase.Travel:
                    hero.Anim.Play("run");
                    break;
                case BattlePhase.Fight:
                {
                    var attack = sheet.Get("attack");
                    if (attack == null) break;   // 그림에 공격 동작이 없으면 서 있기만 (예외로 화면 갱신이 멈추지 않게)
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

        /// <summary>연속으로 뜨는 숫자가 겹치지 않게 좌우 8px을 번갈아 쓴다.</summary>
        static float NextSide(ref int side)
        {
            side = -side;
            return side * 8f;
        }

        // ------------------------------------------------------------ 흔들림 (치명타·보스 등장): 한 프레임씩 정수 논리 픽셀로 움직였다 돌아온다

        static readonly Vector2Int[] CritShake = { new Vector2Int(1, 0), new Vector2Int(-1, 0), Vector2Int.zero };
        static readonly Vector2Int[] BossShake = { new Vector2Int(0, -2), new Vector2Int(0, 1), Vector2Int.zero };

        Vector2Int[] shake;
        int shakeStep;
        int hitSide = 1;
        int hurtSide = 1;
        int pendingLevel;

        /// <summary>
        /// 이번 프레임 이벤트를 다 받은 뒤(GameRoot가 Handle을 모두 부른 다음 Tick) 레벨 업 글씨를 한 번만 띄운다.
        /// 같은 프레임에 스테이지를 깼으면 StageCleared가 이미 배너 둘째 줄로 가져갔다.
        /// </summary>
        void FlushLevelUp()
        {
            if (pendingLevel <= 0) return;
            floats.Spawn("레벨 업! Lv." + pendingLevel, HeroHead + new Vector2(0, 16), new Color32(120, 230, 255, 255), 18, life: 1.6f,
                rise: 28f);
            pendingLevel = 0;
        }

        void Shake(Vector2Int[] steps)
        {
            shake = steps;
            shakeStep = 0;
        }

        void StepShake()
        {
            if (shake == null) return;
            var o = shake[shakeStep++];
            root.localPosition = new Vector3(o.x / (float)ScreenLayout.Ppu, o.y / (float)ScreenLayout.Ppu, 0f);
            if (shakeStep >= shake.Length) shake = null;
        }

        // ------------------------------------------------------------ 배경 (챕터 그림 3겹, 없으면 임시 땅 — BattleBackground)

        void RefreshBackground(bool force)
        {
            int chapter = StageMath.Chapter(session.Config, session.Player.CurrentStage);
            background.Show(chapter);
        }
    }
}
