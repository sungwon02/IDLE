using UnityEngine;
using UnityEngine.UI;

namespace IdleGame.Presentation
{
    /// <summary>
    /// 눌린 버튼 그림(btn_*_down, UI v1 다듬기)은 면이 2px 내려가 있다. 그 그림이 보이는 동안 버튼 안 글씨·아이콘 칸도 2px 내려서
    /// 버튼이 실제로 눌린 것처럼 보이게 한다.
    /// 포인터 이벤트를 따로 세지 않고 "지금 눌린 그림이 보이는가"로 정한다: Selectable은 누른 채 손가락을 밖으로 밀어도
    /// 눌린 그림을 유지하고, 누른 채 못 누르게 되거나 포커스를 잃으면 그림을 되돌리므로, 그림과 글씨가 늘 같이 움직인다.
    /// </summary>
    public sealed class PressShift : MonoBehaviour
    {
        const float Depth = 2f;

        Selectable target;
        RectTransform content;
        bool shifted;

        public void Init(Selectable selectable, RectTransform contentRect)
        {
            target = selectable;
            content = contentRect;
        }

        void LateUpdate()
        {
            var img = target != null ? target.image : null;
            var pressed = target != null ? target.spriteState.pressedSprite : null;
            bool want = img != null && pressed != null && pressed != img.sprite && img.overrideSprite == pressed;
            if (want == shifted || content == null) return;
            shifted = want;
            content.anchoredPosition = new Vector2(0, want ? -Depth : 0);
        }

        void OnDisable()
        {
            if (shifted && content != null) content.anchoredPosition = Vector2.zero;
            shifted = false;
        }
    }
}
