// 데스크톱 런처 버튼의 누름 하나가 클릭인지 끌기인지 가르는 상태(엔진과 무관)
namespace UnityUtils.WebView
{
    /// <summary>누른 포인터를 뗄 때의 판정입니다.</summary>
    public enum LauncherRelease
    {
        /// <summary>받았다가 버린 누름의 뗌입니다(버튼이 숨으며 취소됨, 새 누름이 대신함). 옮기지 않고, 딸린 클릭도 받지 않습니다.</summary>
        Ignore,

        /// <summary>받은 적 없는 누름의 뗌입니다(이 부품이 꺼져 있을 때 누름 등). 옮기지 않고, 버튼의 클릭을 그대로 둡니다.</summary>
        Untracked,

        /// <summary>클릭입니다. 버튼의 클릭을 그대로 둡니다.</summary>
        Click,

        /// <summary>끌기 시작 알림 없이 기준 거리 이상 옮겨 뗐습니다. 뗀 자리로 옮기고 클릭은 막습니다.</summary>
        Flick,

        /// <summary>끌던 포인터를 뗐습니다. 뗀 자리를 마지막으로 반영하고 클릭은 막습니다.</summary>
        DragEnd
    }

    /// <summary>
    /// 런처 버튼의 누름 하나를 따라갑니다. UI 입력 모듈은 누름, 끌기 시작(기준 거리를 넘은 뒤), 끌기, 뗌, 클릭, 끌기 끝 순서로 알리는데,
    /// 누른 다음 프레임에 옮기며 떼면 끌기 시작 없이 클릭을 보내고, 모듈이 꺼지면 뗌과 끌기 끝을 보내지 않습니다.
    /// 그런 경우에도 판정이 어긋나지 않게 가장 최근 누름 하나만 받고, 새 누름은 앞 누름을 대신합니다.
    /// </summary>
    public sealed class LauncherDragGesture
    {
        private const int NoPointer = int.MinValue;

        private int _pointer = NoPointer;
        private int _dropped = NoPointer;
        private bool _dragging;

        /// <summary>새 누름입니다. 앞 누름을 대신하며, 앞 누름이 끄는 중이었으면 참을 돌려줍니다(끌기를 끝내야 함).</summary>
        public bool Press(int pointer)
        {
            var wasDragging = _dragging;
            Drop();
            if (_dropped == pointer)
                _dropped = NoPointer;
            _pointer = pointer;
            _dragging = false;
            return wasDragging;
        }

        /// <summary>끌기 시작 알림입니다. 지금 누름의 포인터이고 아직 끄는 중이 아니면 끄는 중으로 바꾸고 참을 돌려줍니다.</summary>
        public bool StartDrag(int pointer)
        {
            if (pointer != _pointer || _pointer == NoPointer || _dragging)
                return false;
            _dragging = true;
            return true;
        }

        /// <summary>시작한 끌기를 받지 않기로 했을 때(끌기를 꺼 둠 등) 되돌립니다. 누름은 그대로입니다.</summary>
        public void AbortDrag() => _dragging = false;

        /// <summary>이 포인터가 끄는 중이면 참입니다.</summary>
        public bool IsDragging(int pointer) => _dragging && pointer == _pointer;

        /// <summary>
        /// 뗌 알림입니다. <paramref name="moveX"/>·<paramref name="moveY"/>는 누른 자리에서 뗀 자리까지의 화면 픽셀,
        /// <paramref name="threshold"/>는 끌기 기준 거리입니다. 움직이지 않았으면 기준이 0이어도 클릭이고, 기준과 같은 거리부터 끌기입니다.
        /// 이 누름은 여기서 끝납니다.
        /// </summary>
        public LauncherRelease Release(int pointer, float moveX, float moveY, float threshold)
        {
            if (pointer == NoPointer)
                return LauncherRelease.Untracked;
            if (pointer == _dropped)
            {
                _dropped = NoPointer;
                return LauncherRelease.Ignore;
            }
            if (pointer != _pointer)
                return LauncherRelease.Untracked;
            var wasDragging = _dragging;
            _pointer = NoPointer;
            _dragging = false;
            if (wasDragging)
                return LauncherRelease.DragEnd;
            var moved = moveX * moveX + moveY * moveY;
            return moved > 0f && moved >= threshold * threshold ? LauncherRelease.Flick : LauncherRelease.Click;
        }

        /// <summary>
        /// 이 뗌에 딸려 오는 버튼 클릭으로 패널을 열어도 되면 참입니다. 받은 누름 가운데서는 지금 누름을 제자리(기준 거리 안)에서 뗀 것만 클릭입니다.
        /// 버려진 누름이나 앞서 누른 다른 포인터의 뗌(<see cref="LauncherRelease.Ignore"/>)에 딸린 클릭은 받지 않습니다.
        /// 받은 적 없는 누름(<see cref="LauncherRelease.Untracked"/>)은 버튼에 맡깁니다.
        /// </summary>
        public static bool AllowsClick(LauncherRelease release) => release == LauncherRelease.Click || release == LauncherRelease.Untracked;

        /// <summary>누름을 버립니다(버튼이 숨음 등). 끄는 중이었으면 참을 돌려줍니다. 뒤늦게 오는 그 누름의 뗌은 한 번 무시됩니다.</summary>
        public bool Cancel()
        {
            var wasDragging = _dragging;
            Drop();
            _dragging = false;
            return wasDragging;
        }

        /// <summary>
        /// 알림을 더 받지 못하게 될 때(부품이 꺼짐) 누름과 버린 누름의 기억을 모두 지웁니다. 끄는 중이었으면 참을 돌려줍니다.
        /// 그 뒤에 오는 뗌은 받은 적 없는 누름으로 봅니다.
        /// </summary>
        public bool Forget()
        {
            var wasDragging = _dragging;
            _pointer = NoPointer;
            _dropped = NoPointer;
            _dragging = false;
            return wasDragging;
        }

        // 지금 누름을 버린 누름으로 옮깁니다(가장 최근 하나만 기억).
        private void Drop()
        {
            if (_pointer != NoPointer)
                _dropped = _pointer;
            _pointer = NoPointer;
        }
    }
}
