// IVoiceProvider 공개 이름이 설계(design.md 3.4)와 같은지 고정하는 시험입니다.
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class VoiceContractTests
    {
        [Test]
        public void ProviderHasDesignNames()
        {
            var type = typeof(IVoiceProvider);
            Assert.That(type.GetMethod(nameof(IVoiceProvider.InitializeVoice), new[] { typeof(CancellationToken) }).ReturnType, Is.EqualTo(typeof(Task)));
            foreach (var name in new[] { "BeginListening", "EndListening", "Cancel" })
                Assert.That(type.GetMethod(name, Type.EmptyTypes), Is.Not.Null, name);
            Assert.That(type.GetMethod("Speak", new[] { typeof(string) }), Is.Not.Null);
            Assert.That(type.GetProperty("IsReady").PropertyType, Is.EqualTo(typeof(bool)));
            Assert.That(type.GetProperty("State").PropertyType, Is.EqualTo(typeof(VoiceState)));

            var events = type.GetEvents().ToDictionary(e => e.Name, e => e.EventHandlerType);
            Assert.That(events["Initialized"], Is.EqualTo(typeof(Action)));
            Assert.That(events["PartialTranscript"], Is.EqualTo(typeof(Action<string>)));
            Assert.That(events["FinalTranscript"], Is.EqualTo(typeof(Action<string>)));
            Assert.That(events["Error"], Is.EqualTo(typeof(Action<VoiceError>)));
            Assert.That(events["PlaybackFinished"], Is.EqualTo(typeof(Action)));
            Assert.That(events["StateChanged"], Is.EqualTo(typeof(Action<VoiceState>)));
            Assert.That(events.Count, Is.EqualTo(6));
        }

        [Test]
        public void ErrorKeepsCodeAndNeverHasNullMessage()
        {
            var error = new VoiceError(VoiceErrorCode.Busy, null);
            Assert.That(error.Code, Is.EqualTo(VoiceErrorCode.Busy));
            Assert.That(error.Message, Is.Empty);
            Assert.That(new VoiceException(VoiceErrorCode.ModelCorrupt, "x").Code, Is.EqualTo(VoiceErrorCode.ModelCorrupt));
        }

        [TestCase("ko", true)]
        [TestCase("en", true)]
        [TestCase("pt-BR", true)]
        [TestCase("", false)]
        [TestCase(null, false)]
        [TestCase("k", false)]
        [TestCase("ko-", false)]
        [TestCase("es-419", true)]
        [TestCase("ko--en", false)]
        [TestCase("aa-b-c", false)]
        [TestCase("abcdefgh", false)]
        [TestCase("-ko", false)]
        [TestCase("ko\"}", false)]
        [TestCase("한국어", false)]
        public void LanguageCodeShapeIsChecked(string value, bool expected)
        {
            Assert.That(UnityUtils.Voice.Native.SherpaSynthesizer.IsLanguageCode(value), Is.EqualTo(expected));
        }
    }
}
