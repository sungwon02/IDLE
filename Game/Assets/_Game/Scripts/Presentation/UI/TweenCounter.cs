using UnityEngine;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 재화 칸에 보이는 숫자 (UI v1 다듬기, 비평 5번 "획득 연출").
    /// 늘어난 값은 날아간 재화가 칸에 닿을 때(Release) — 날아오는 연출이 없으면 최대 0.7초 뒤 — 0.3초 동안 이전 값에서 새 값으로 올라간다.
    /// 줄어든 값(강화에 씀)은 바로 맞춘다 (쓴 만큼 바로 보이게).
    /// </summary>
    public sealed class TweenCounter
    {
        public const float RiseTime = 0.3f;
        public const float MaxWait = 0.7f;

        double shown;
        double from;
        double to;
        float t = 1f;
        float wait;
        bool init;

        /// <summary>지금 보여 줄 값.</summary>
        public double Shown => shown;

        /// <summary>실제 값을 알려 준다 (0.1초마다 화면을 고칠 때).</summary>
        public void SetTarget(double actual)
        {
            if (!init || actual <= shown)
            {
                shown = from = to = actual;
                t = 1f;
                wait = 0f;
                init = true;
                return;
            }
            if (actual == to) return;
            to = actual;
            if (t < 1f)
            {
                from = shown;   // 올라가는 중에 또 늘면 지금 보이는 값에서 다시 올라간다 (숫자가 뒤로 가지 않게)
                t = 0f;
            }
            else if (wait <= 0f)
            {
                wait = MaxWait; // 날아오는 재화를 기다린다
            }
        }

        /// <summary>날아간 재화가 칸에 닿았다: 기다리던 값을 지금부터 올린다.</summary>
        public void Release()
        {
            if (to <= shown) return;
            wait = 0f;
            from = shown;
            t = 0f;
        }

        /// <returns>보이는 값이 바뀌었으면 true.</returns>
        public bool Tick(float dt)
        {
            if (wait > 0f)
            {
                wait -= dt;
                if (wait > 0f) return false;
                wait = 0f;
                from = shown;
                t = 0f;
            }
            if (t >= 1f) return false;
            t = Mathf.Min(1f, t + dt / RiseTime);
            shown = t >= 1f ? to : from + (to - from) * t;
            return true;
        }
    }
}
