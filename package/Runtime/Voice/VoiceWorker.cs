// 네이티브 엔진 호출을 순서대로 처리하는 전용 작업 스레드입니다.
using System;
using System.Collections.Concurrent;
using System.Threading;

namespace UnityUtils.Voice
{
    // 엔진 핸들은 이 스레드 하나에서만 씁니다.
    internal sealed class VoiceWorker
    {
        private readonly BlockingCollection<Action> _queue = new BlockingCollection<Action>();
        private readonly Thread _thread;

        public VoiceWorker(string name)
        {
            _thread = new Thread(Run) { IsBackground = true, Name = name };
            _thread.Start();
        }

        public void Post(Action action)
        {
            try
            {
                _queue.Add(action);
            }
            catch (InvalidOperationException)
            {
                // 이미 닫힌 뒤의 작업은 버립니다.
            }
        }

        // 남은 작업을 처리하고 끝내도록 알린 뒤 최대 wait만큼 기다립니다.
        public bool Complete(TimeSpan wait)
        {
            _queue.CompleteAdding();
            return Thread.CurrentThread == _thread || _thread.Join(wait);
        }

        private void Run()
        {
            foreach (var action in _queue.GetConsumingEnumerable())
            {
                try
                {
                    action();
                }
                catch (Exception)
                {
                    // 작업은 스스로 오류를 넘깁니다. 여기까지 온 예외로 스레드가 죽지 않게 합니다.
                }
            }
        }
    }
}
