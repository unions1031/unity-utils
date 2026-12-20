// 데스크톱 런처 버튼을 끌어 옮기는 입력을 받아 런처에 넘기는 부품(런처가 버튼에 붙여 둔다)
using UnityEngine;
using UnityEngine.EventSystems;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 데스크톱(화면 캔버스) 런처 버튼에 붙습니다. 왼쪽 버튼으로 끌기 기준 거리(EventSystem의 pixelDragThreshold)를 넘게 끌면
    /// 런처가 버튼을 옮기고(<see cref="WebViewLauncher.ScreenLauncherGap"/>), 그 뒤에 떼는 것은 클릭으로 치지 않습니다.
    /// 기준 거리 안에서 떼면 평소처럼 클릭입니다. <see cref="WebViewLauncher"/>가 켜질 때 붙여 두며, 이 컴포넌트를 지우면 끌기만 없어집니다.
    /// 클릭과 끌기의 판정은 <see cref="LauncherDragGesture"/>에 있습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LauncherDragHandle : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IPointerUpHandler, IEndDragHandler
    {
        private const int DefaultDragThreshold = 10;

        [Tooltip("비우면 부모에서 찾습니다.")]
        [SerializeField] private WebViewLauncher launcher;

        private readonly LauncherDragGesture _gesture = new LauncherDragGesture();

        public void OnPointerDown(PointerEventData eventData)
        {
            // 새 누름은 앞 누름을 대신합니다(입력 모듈이 뗌 없이 포인터를 버린 뒤에도 다음 클릭·끌기가 되게).
            if (IsLeft(eventData) && _gesture.Press(eventData.pointerId))
                EndDrag();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!IsLeft(eventData) || !_gesture.StartDrag(eventData.pointerId))
                return;
            if (!Begin())
            {
                _gesture.AbortDrag();
                return;
            }
            // 끈 뒤에 떼는 것이 클릭으로 처리되지 않게 합니다(끌기 부품과 버튼이 같은 오브젝트라 입력 모듈이 스스로 취소하지 않습니다).
            eventData.eligibleForClick = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (IsLeft(eventData) && _gesture.IsDragging(eventData.pointerId))
                launcher.DragLauncher(eventData.position - eventData.pressPosition);
        }

        // 입력 모듈은 뗄 때 뗌, 클릭, 끌기 끝 순서로 같은 프레임에 보냅니다. 끌기였으면 뗀 자리를 마지막으로 반영합니다.
        // 받은 누름인데 제자리에서 뗀 것이 아니면(끌기, 버려진 누름, 앞서 누른 다른 포인터) 뒤따르는 클릭을 런처가 무시하게 합니다.
        // 받은 적 없는 누름(이 부품이 꺼져 있을 때 누름)의 클릭은 건드리지 않습니다.
        public void OnPointerUp(PointerEventData eventData)
        {
            if (!IsLeft(eventData))
                return;
            var move = eventData.position - eventData.pressPosition;
            var release = _gesture.Release(eventData.pointerId, move.x, move.y, DragThreshold(eventData));
            // 누른 다음 프레임에 기준 거리 넘게 옮기며 뗀 경우입니다. 입력 모듈은 뗌을 끌기보다 먼저 처리해 끌기 시작 없이 클릭을 보냅니다.
            // 끌 수 없는 상태면 평소 클릭 그대로 둡니다.
            if (release == LauncherRelease.Flick && !Begin())
                return;
            if (release == LauncherRelease.Flick || release == LauncherRelease.DragEnd)
            {
                launcher.DragLauncher(move);
                launcher.EndLauncherDrag();
            }
            if (!LauncherDragGesture.AllowsClick(release) && FindLauncher())
                launcher.SuppressLauncherClick();
        }

        // 뗌에서 이미 끝냈으면 할 일이 없습니다. 뗌 없이 끌기 끝만 온 경우에 끝냅니다.
        public void OnEndDrag(PointerEventData eventData)
        {
            if (IsLeft(eventData) && _gesture.IsDragging(eventData.pointerId) && _gesture.Cancel())
                EndDrag();
        }

        // 버튼이 숨은 것이면 누름을 버리고, 다시 보인 뒤에 오는 그 누름의 뗌은 무시합니다(딸린 클릭도 가림).
        // 이 부품만 꺼진 것(끌기를 끔)이면 뗌을 받지 못하므로 기억을 모두 지웁니다. 버튼의 클릭은 평소대로입니다.
        private void OnDisable()
        {
            if (enabled ? _gesture.Cancel() : _gesture.Forget())
                EndDrag();
        }

        private static bool IsLeft(PointerEventData eventData) => eventData.button == PointerEventData.InputButton.Left;

        // 입력 모듈과 같은 기준입니다. 앱이 이 누름의 기준 거리 사용을 껐으면(useDragThreshold) 조금만 움직여도 끌기입니다.
        private static float DragThreshold(PointerEventData eventData)
        {
            if (!eventData.useDragThreshold)
                return 0f;
            return EventSystem.current != null ? EventSystem.current.pixelDragThreshold : DefaultDragThreshold;
        }

        private bool FindLauncher()
        {
            if (launcher == null)
                launcher = GetComponentInParent<WebViewLauncher>(true);
            return launcher != null;
        }

        private bool Begin() => FindLauncher() && launcher.BeginLauncherDrag();

        private void EndDrag()
        {
            if (launcher != null)
                launcher.EndLauncherDrag();
        }
    }
}
