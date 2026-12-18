using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 꾹 누르기 반복 시각 (비평 6번): 0.35초 뒤 첫 반복, 그 뒤 0.12초마다, 누른 지 1.5초가 지나면 0.06초마다.
    /// 프레임이 끊겨도 몰아서 누르지 않게 한 프레임에 최대 max번만 반복하고 밀린 것은 버린다.
    /// </summary>
    public struct RepeatSchedule
    {
        public const float FirstDelay = 0.35f;
        public const float SlowInterval = 0.12f;
        public const float FastAfter = 1.5f;
        public const float FastInterval = 0.06f;

        float held;
        float next;

        public void Reset()
        {
            held = 0f;
            next = FirstDelay;
        }

        /// <summary>dt만큼 더 누르고 있었을 때 이번에 반복할 횟수.</summary>
        public int Advance(float dt, int max = 2)
        {
            held += dt;
            int n = 0;
            while (held >= next && n < max)
            {
                n++;
                next += Interval(next);
            }
            if (held >= next) next = held + Interval(held);
            return n;
        }

        static float Interval(float at) => at < FastAfter ? SlowInterval : FastInterval;
    }

    /// <summary>
    /// 꾹 누르면 연속으로 누른다 (강화 버튼, 비평 6번). 못 누르게 되거나, 손가락이 버튼을 벗어나거나, 목록이 움직이면
    /// (UpgradePanel이 ScrollRect.onValueChanged에서 Stop) 멈춘다. 반복이 한 번이라도 일어났으면 손을 뗄 때의 클릭은 버린다
    /// (버튼의 onClick에서 ConsumeClick으로 확인). IBeginDragHandler는 달지 않는다 — 달면 목록 스크롤을 가로챈다.
    /// </summary>
    public sealed class HoldRepeat : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Selectable target;
        UnityAction action;
        RepeatSchedule schedule;
        bool holding;
        bool repeated;
        bool suppressClick;

        /// <summary>지금 꾹 눌러 반복하는 중 (연출을 3번에 1번만 보여 주려고).</summary>
        public bool Repeating => holding && repeated;

        /// <summary>새로 누를 때 (연출 횟수 세기를 처음부터 하려고).</summary>
        public event System.Action Pressed;

        public void Init(Selectable selectable, UnityAction onRepeat)
        {
            target = selectable;
            action = onRepeat;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            holding = true;
            repeated = false;
            suppressClick = false;
            schedule.Reset();
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            Stop();
        }

        public void OnPointerExit(PointerEventData e) => Stop();

        /// <summary>반복을 멈춘다. 이미 반복했으면 뒤따르는 클릭은 버린다.</summary>
        public void Stop()
        {
            if (holding && repeated) suppressClick = true;
            holding = false;
        }

        /// <summary>버튼 클릭 처리 앞에서 부른다: 꾹 눌러 반복한 뒤의 클릭이면 true (그 클릭은 버림).</summary>
        public bool ConsumeClick()
        {
            bool s = suppressClick;
            suppressClick = false;
            return s;
        }

        void Update()
        {
            if (!holding) return;
            if (target == null || !target.IsInteractable())
            {
                Stop();
                return;
            }
            int n = schedule.Advance(Time.unscaledDeltaTime);
            for (int i = 0; i < n; i++)
            {
                action?.Invoke();
                repeated = true;
            }
        }

        void OnDisable()
        {
            holding = false;
            repeated = false;
            suppressClick = false;
        }
    }
}
