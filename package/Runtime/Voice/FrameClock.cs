// 한 프레임 안에서는 처음 읽은 시각을 그대로 돌려주는 시계입니다(같은 프레임의 판단이 컴포넌트마다 어긋나지 않게).
namespace UnityUtils.Voice
{
    // 실제 시각은 프레임 안에서도 흐르므로, 같은 알림(예: 여러 컴포넌트의 일시 정지)을 받은 컴포넌트가
    // 2초 같은 경계 양쪽에서 읽으면 서로 다른 답을 얻습니다. 프레임 번호가 같으면 처음 읽은 시각 하나로 판단하게 합니다. 메인 스레드에서 씁니다.
    internal sealed class FrameClock
    {
        private bool _started;
        private int _frame;
        private double _time;

        public double Now(int frame, double realtime)
        {
            if (!_started || frame != _frame)
            {
                _started = true;
                _frame = frame;
                _time = realtime;
            }

            return _time;
        }
    }
}
