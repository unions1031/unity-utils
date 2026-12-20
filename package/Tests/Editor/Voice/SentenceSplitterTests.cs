// 합성용 문장 나누기 시험입니다.
using NUnit.Framework;
using UnityUtils.Voice;

namespace UnityUtils.Tests.Voice
{
    public sealed class SentenceSplitterTests
    {
        [Test]
        public void SplitsOnSentenceEndsAndNewLines()
        {
            Assert.That(SentenceSplitter.Split("안녕하세요. 반가워요! 잘 지내요?\n네… 좋아요"),
                Is.EqualTo(new[] { "안녕하세요.", "반가워요!", "잘 지내요?", "네…", "좋아요" }));
        }

        [Test]
        public void KeepsNumbersAndDropsEmptyPieces()
        {
            Assert.That(SentenceSplitter.Split("  값은 3.14입니다.  \r\n\r\n  "), Is.EqualTo(new[] { "값은 3.14입니다." }));
            Assert.That(SentenceSplitter.Split(""), Is.Empty);
            Assert.That(SentenceSplitter.Split(null), Is.Empty);
        }
    }
}
