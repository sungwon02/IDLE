using System.Collections.Generic;
using IdleGame.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 처치 보상 연출 (UI v1 다듬기, 비평 5번): 적이 쓰러진 자리에서 엽전 3개(보스는 6개)가 0.12초 동안 튀어 올랐다가
    /// 0.45초 동안 빨라지며 위 원 칸으로 날아간다. 첫 클리어 루비는 보스가 있던 자리에서 루비 칸으로 날아간다.
    /// 첫 개가 닿으면 HUD가 칸을 1px 튀기고 증가량을 띄우며 숫자를 올린다 (HudView.Arrive).
    /// 그림은 늘리거나 돌리지 않고, 위치는 매 프레임 정수 논리 픽셀로 맞춘다 (D44).
    /// </summary>
    public sealed class RewardFx
    {
        const float BurstTime = 0.12f;
        const float FlyTime = 0.45f;
        const float Stagger = 0.04f;

        sealed class Batch
        {
            public bool Ruby;
            public double Amount;
            public bool Arrived;
        }

        sealed class Piece
        {
            public Image Image;
            public bool Ruby;
            public Batch Batch;
            public Vector2 Start;
            public Vector2 Burst;
            public Vector2 Target;
            public float Age;
            public float Delay;
        }

        readonly RectTransform layer;
        readonly RectTransform pieces;
        readonly HudView hud;
        readonly BattleView view;
        readonly List<Piece> active = new List<Piece>();
        readonly Stack<Piece> freeCoins = new Stack<Piece>();
        readonly Stack<Piece> freeRubies = new Stack<Piece>();
        readonly System.Random rng = new System.Random();
        readonly Vector3[] corners = new Vector3[4];
        Vector2 lastKill;
        Batch rubyBatch;
        int rubyBatchFrame = -1;
        bool rubyBatchFromUi;
        /// <summary>바로 다음 루비가 뽑기·합성으로 처음 얻은 장비의 도감 루비다 (GameSession.Gain은 EquipmentGained 바로 뒤에 RubyGained를 낸다).</summary>
        bool uiRubyNext;

        /// <summary>
        /// 뽑기·합성으로 처음 얻은 장비의 도감 루비가 날아오를 자리 (GameRoot가 아래 패널 칸을 넘긴다). 처치와 상관없는 루비라
        /// 적이 쓰러진 자리(또는 아직 처치가 없으면 화면 왼쪽 아래 구석)에서 날지 않게 한다 (2단계 검토 UI F5).
        /// </summary>
        public RectTransform UiSource;

        /// <param name="layer">월드와 같은 좌표(논리 픽셀, 왼쪽 아래 0)를 쓰는 맨 위 UI 층.</param>
        public RewardFx(RectTransform layer, HudView hud, BattleView view)
        {
            this.layer = layer;
            this.hud = hud;
            this.view = view;
            // 엽전·루비는 자기 층 안에 둔다: 피해 숫자(FloatingTexts)는 뜰 때마다 맨 위로 올라가므로 날아오르는 엽전이 숫자를 가리지 않는다.
            // 층은 layer를 꽉 채워서, 왼쪽 아래 기준 좌표가 layer와 같다
            pieces = Ui.Stretch(Ui.Rect(layer, "RewardFx"));
            lastKill = view.HeroHead;   // 처치가 아직 없을 때도 전투 영역 안에서 날아오르게
        }

        /// <summary>날고 있는 개수 (테스트·화면 캡처용).</summary>
        public int Flying => active.Count;

        /// <summary>
        /// 이벤트를 받는다. EnemyKilled는 BattleView보다 먼저 받아야 한다 (BattleView가 같은 이벤트에서 적을 쓰러지는 칸으로 옮기기 전에
        /// 머리 위치를 잡으려고).
        /// </summary>
        public void Handle(GameEvent e)
        {
            // 패널에서 날아오르게 하는 표시는 바로 다음 루비 한 번에만 쓴다 (같은 프레임의 첫 클리어·레벨 루비는 처치 자리에서)
            if (e.Type != GameEventType.RubyGained && e.Type != GameEventType.EquipmentGained) uiRubyNext = false;
            switch (e.Type)
            {
                case GameEventType.EnemyKilled:
                    lastKill = view.EnemyHead;
                    if (e.Amount > 0) Spawn(false, e.Flag ? 6 : 3, lastKill, e.Amount);
                    break;
                case GameEventType.EquipmentGained:
                    // 뽑기·합성으로 얻은 장비 바로 뒤에 오는 도감 루비는 아래 패널에서 날아오른다 (드롭은 처치 자리에서)
                    uiRubyNext = (EquipmentSource)(int)e.Amount2 != EquipmentSource.Drop && UiSource != null;
                    break;
                case GameEventType.RubyGained:
                {
                    bool fromUi = uiRubyNext;
                    uiRubyNext = false;
                    // 한 프레임에 같은 자리에서 루비가 여러 번 들어오면(10회 뽑기의 도감 첫 등록 등) 한 묶음으로 날린다 (화면을 루비로 덮지 않게)
                    if (rubyBatch != null && rubyBatchFrame == Time.frameCount && !rubyBatch.Arrived && rubyBatchFromUi == fromUi)
                    {
                        rubyBatch.Amount += e.Amount;
                    }
                    else
                    {
                        rubyBatch = Spawn(true, 3, fromUi ? CenterOf(UiSource) : lastKill, e.Amount);
                        rubyBatchFrame = Time.frameCount;
                        rubyBatchFromUi = fromUi;
                    }
                    break;
                }
            }
        }

        Batch Spawn(bool ruby, int count, Vector2 from, double amount)
        {
            var batch = new Batch { Ruby = ruby, Amount = amount };
            var target = TargetOf(ruby);
            for (int i = 0; i < count; i++)
            {
                var p = Take(ruby);
                p.Batch = batch;
                p.Age = 0f;
                p.Delay = i * Stagger;
                float angle = (float)(rng.NextDouble() * Mathf.PI);   // 위쪽 반원으로 튄다
                float dist = 6f + (float)rng.NextDouble() * 8f;      // 6~14px
                p.Start = from;
                p.Burst = from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                p.Target = target;
                Place(p, from);
                p.Image.gameObject.SetActive(true);
                p.Image.transform.SetAsLastSibling();
                active.Add(p);
            }
            return batch;
        }

        Piece Take(bool ruby)
        {
            var pool = ruby ? freeRubies : freeCoins;
            if (pool.Count > 0) return pool.Pop();
            var img = UiSkin.Icon(pieces, ruby ? "RubyFx" : "CoinFx", ruby ? "ico_ruby" : "ico_coin");
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return new Piece { Image = img, Ruby = ruby };
        }

        /// <summary>HUD 재화 칸 아이콘의 가운데 (이 층의 좌표).</summary>
        Vector2 TargetOf(bool ruby) => CenterOf(ruby ? hud.RubyIcon : hud.WonIcon);

        /// <summary>UI 칸의 가운데 (이 층의 좌표).</summary>
        Vector2 CenterOf(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            return layer.InverseTransformPoint((corners[0] + corners[2]) * 0.5f);
        }

        public void Tick(float dt)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var p = active[i];
                p.Age += dt;
                Vector2 pos;
                if (p.Age < BurstTime)
                {
                    float t = p.Age / BurstTime;
                    pos = Vector2.Lerp(p.Start, p.Burst, 1f - (1f - t) * (1f - t));
                }
                else
                {
                    float t = (p.Age - BurstTime - p.Delay) / FlyTime;
                    if (t >= 1f)
                    {
                        Arrive(p);
                        active.RemoveAt(i);
                        continue;
                    }
                    pos = t <= 0f ? p.Burst : Vector2.Lerp(p.Burst, p.Target, t * t);   // t²: 점점 빨라진다
                }
                Place(p, pos);
            }
        }

        void Arrive(Piece p)
        {
            if (!p.Batch.Arrived)
            {
                p.Batch.Arrived = true;
                hud.Arrive(p.Ruby, p.Batch.Amount);
            }
            p.Image.gameObject.SetActive(false);
            (p.Ruby ? freeRubies : freeCoins).Push(p);
        }

        static void Place(Piece p, Vector2 pos)
        {
            p.Image.rectTransform.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
        }
    }
}
