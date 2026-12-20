// 음성 세션이 쓰는 인식·합성 엔진 계약과 묶음입니다.
using System;

namespace UnityUtils.Voice
{
    /// <summary>스트리밍 음성 인식 엔진입니다. 모든 호출은 세션의 작업 스레드 하나에서 옵니다.</summary>
    public interface ISpeechRecognizerEngine : IDisposable
    {
        /// <summary>새 발화를 시작합니다. 이전 상태를 지웁니다.</summary>
        void Begin();

        /// <summary>소리 조각(모노, -1~1)을 넣고 가능한 만큼 인식합니다.</summary>
        void Accept(float[] samples, int count, int sampleRate);

        /// <summary>지금까지 인식한 글자입니다.</summary>
        string Text { get; }

        /// <summary>말 끝을 감지했으면 참입니다.</summary>
        bool IsEndpoint { get; }

        /// <summary>입력을 끝내고 남은 소리를 처리해 최종 글자를 돌려줍니다.</summary>
        string Finish();
    }

    /// <summary>음성 합성 엔진입니다. 모든 호출은 세션의 작업 스레드 하나에서 옵니다.</summary>
    public interface ISpeechSynthesizerEngine : IDisposable
    {
        /// <summary>합성 결과의 샘플레이트입니다.</summary>
        int SampleRate { get; }

        /// <summary>문장 하나를 합성해 모노 샘플(-1~1)을 돌려줍니다.</summary>
        float[] Synthesize(string text);
    }

    /// <summary>세션이 불러온 엔진 묶음입니다. Dispose하면 두 엔진을 모두 정리합니다.</summary>
    public sealed class VoiceEngines : IDisposable
    {
        /// <summary>엔진 묶음을 만듭니다.</summary>
        public VoiceEngines(ISpeechRecognizerEngine recognizer, ISpeechSynthesizerEngine synthesizer)
        {
            Recognizer = recognizer ?? throw new ArgumentNullException(nameof(recognizer));
            Synthesizer = synthesizer ?? throw new ArgumentNullException(nameof(synthesizer));
        }

        /// <summary>인식 엔진입니다.</summary>
        public ISpeechRecognizerEngine Recognizer { get; }

        /// <summary>합성 엔진입니다.</summary>
        public ISpeechSynthesizerEngine Synthesizer { get; }

        /// <inheritdoc />
        public void Dispose()
        {
            Recognizer.Dispose();
            Synthesizer.Dispose();
        }
    }
}
