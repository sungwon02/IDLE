using UnityEngine;
using UnityEngine.EventSystems;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 눌린 순간을 알려 준다. 버튼을 누른 순간 그 줄이 가리키던 장비를 기억해 두었다가, 손을 뗄 때 줄이 다른 장비로 바뀌었으면
    /// 클릭을 버리려고 쓴다 (2단계 검토 UI F7). 같은 오브젝트의 Button도 함께 눌림을 받는다.
    /// </summary>
    public sealed class PointerDownRelay : MonoBehaviour, IPointerDownHandler
    {
        public event System.Action Down;

        public void OnPointerDown(PointerEventData e) => Down?.Invoke();
    }
}
