// 듣기 자동 종료 시간 규칙입니다(무발화 상한, 말 시작 기준 최대 발화, 엔진과 무관).
namespace UnityUtils.Voice
{
    /// <summary>
    /// 한 번 듣기를 저절로 끝내는 시간 규칙입니다. 시간은 듣기 시작부터 넣은 소리 길이(초)로 잽니다.
    /// 말을 시작하지 않은 채 무발화 상한이 지나면 끝나고, 말을 시작한 뒤에는 그때부터 최대 발화 시간이 지나면 끝납니다.
    /// 기본값은 다른 엔진 구현과 같습니다.
    /// </summary>
    public static class ListenLimits
    {
        /// <summary>말을 시작하지 않았을 때 말 시작 위치로 쓰는 값입니다.</summary>
        public const double NoSpeech = -1;

        /// <summary>말을 시작하지 않은 채 이만큼(초) 지나면 듣기를 끝냅니다.</summary>
        public const float DefaultNoSpeechSeconds = 30f;

        /// <summary>말이 끝난 뒤 이만큼(초) 조용하면 듣기를 끝냅니다.</summary>
        public const float DefaultEndSilenceSeconds = 2f;

        /// <summary>말을 시작한 뒤 이만큼(초) 지나면 듣기를 끝냅니다.</summary>
        public const float DefaultMaxSpeechSeconds = 60f;

        /// <summary>
        /// 듣기를 끝낼 때면 참입니다. <paramref name="heardSeconds"/>는 듣기 시작부터 넣은 소리 길이,
        /// <paramref name="speechStartSeconds"/>는 말을 처음 감지한 위치(없으면 <see cref="NoSpeech"/>)입니다.
        /// </summary>
        public static bool IsOver(double heardSeconds, double speechStartSeconds, float noSpeechSeconds, float maxSpeechSeconds) =>
            speechStartSeconds < 0
                ? heardSeconds >= noSpeechSeconds
                : heardSeconds - speechStartSeconds >= maxSpeechSeconds;

        /// <summary>시간 값으로 쓸 수 있으면(유한한 양수) 참입니다.</summary>
        public static bool IsValidSeconds(float seconds) => seconds > 0f && !float.IsInfinity(seconds);

        /// <summary>쓸 수 있는 시간 값이면 그대로, 0 이하·NaN·무한이면 <paramref name="fallback"/>을 돌려줍니다.</summary>
        public static float OrDefault(float seconds, float fallback) => IsValidSeconds(seconds) ? seconds : fallback;

        /// <summary>인식기 자체의 발화 길이 상한(초)입니다. 무발화 상한 끝에 말을 시작해도 최대 발화를 다 말할 수 있게 둘을 더합니다.</summary>
        public static float RecognizerCap(float noSpeechSeconds, float maxSpeechSeconds) => noSpeechSeconds + maxSpeechSeconds;
    }
}
