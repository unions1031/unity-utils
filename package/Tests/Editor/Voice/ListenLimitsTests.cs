// 듣기 자동 종료 시간 규칙 시험(무발화 30초, 말끝 무음 2초, 최대 발화는 말 시작 기준 60초)
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class ListenLimitsTests
    {
        [Test]
        public void DefaultsMatchOtherEngine()
        {
            Assert.That(ListenLimits.DefaultNoSpeechSeconds, Is.EqualTo(30f));
            Assert.That(ListenLimits.DefaultEndSilenceSeconds, Is.EqualTo(2f));
            Assert.That(ListenLimits.DefaultMaxSpeechSeconds, Is.EqualTo(60f));
        }

        [Test]
        public void NoSpeechEndsAtLimit()
        {
            Assert.That(ListenLimits.IsOver(29.9, ListenLimits.NoSpeech, 30f, 60f), Is.False);
            Assert.That(ListenLimits.IsOver(30.0, ListenLimits.NoSpeech, 30f, 60f), Is.True);
        }

        [Test]
        public void NoSpeechLimitStopsCountingOnceSpeechStarts()
        {
            // 29초에 말을 시작하면 30초가 지나도 계속 듣습니다.
            Assert.That(ListenLimits.IsOver(35.0, 29.0, 30f, 60f), Is.False);
        }

        [Test]
        public void MaxSpeechCountsFromSpeechStart()
        {
            // 10초 기다린 뒤 말하면 듣기 시작부터 30초·69.9초에도 계속이고 말 시작 60초(70초)에 끝납니다.
            Assert.That(ListenLimits.IsOver(30.0, 10.0, 30f, 60f), Is.False);
            Assert.That(ListenLimits.IsOver(69.9, 10.0, 30f, 60f), Is.False);
            Assert.That(ListenLimits.IsOver(70.0, 10.0, 30f, 60f), Is.True);
        }

        [Test]
        public void InvalidSecondsFallBackToDefault()
        {
            Assert.That(ListenLimits.IsValidSeconds(2f), Is.True);
            Assert.That(ListenLimits.OrDefault(2f, 30f), Is.EqualTo(2f));
            foreach (var bad in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
            {
                Assert.That(ListenLimits.IsValidSeconds(bad), Is.False, bad.ToString());
                Assert.That(ListenLimits.OrDefault(bad, 30f), Is.EqualTo(30f), bad.ToString());
            }
        }

        [Test]
        public void RecognizerCapCoversWaitPlusSpeech()
        {
            // 인식기의 절대 상한은 무발화 끝에 말을 시작해도 최대 발화를 다 말할 수 있는 길이입니다.
            Assert.That(ListenLimits.RecognizerCap(30f, 60f), Is.EqualTo(90f));
        }
    }
}
