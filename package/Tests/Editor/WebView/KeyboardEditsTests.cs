// 시스템 키보드 글자 변화 → 편집 명령 계산 시험(덧붙이기, 지우기, 한글 조합으로 끝 글자가 바뀜, 이모지)
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class KeyboardEditsTests
    {
        [TestCase("", "a", 0, "a")]
        [TestCase("ab", "abc", 0, "c")]
        [TestCase("abc", "ab", 1, "")]
        [TestCase("abc", "", 3, "")]
        [TestCase("ㅎ", "하", 1, "하")]
        [TestCase("하", "한", 1, "한")]
        [TestCase("안녕", "안녕하", 0, "하")]
        [TestCase("abc", "axc", 2, "xc")]
        public void DiffGivesDeleteCountAndInsertedText(string before, string after, int deleteBefore, string insert)
        {
            Assert.That(KeyboardEdits.Diff(before, after, out var actualDelete, out var actualInsert), Is.True);
            Assert.That(actualDelete, Is.EqualTo(deleteBefore));
            Assert.That(actualInsert, Is.EqualTo(insert));
        }

        [Test]
        public void SameTextIsNoChange()
        {
            Assert.That(KeyboardEdits.Diff("가나", "가나", out _, out _), Is.False);
            Assert.That(KeyboardEdits.Diff(null, "", out _, out _), Is.False);
            // 반쪽짜리 대리 문자로 끝나는 같은 글자도 바뀐 것이 아닙니다.
            Assert.That(KeyboardEdits.Diff("a\uD83D", "a\uD83D", out _, out _), Is.False);
        }

        [Test]
        public void SurrogatePairIsRewrittenWhole()
        {
            // 두 이모지는 앞쪽 절반(U+D83D)이 같습니다.
            Assert.That(KeyboardEdits.Diff("a😀", "a😁", out var deleteBefore, out var insert), Is.True);
            Assert.That(deleteBefore, Is.EqualTo(2));
            Assert.That(insert, Is.EqualTo("😁"));
        }
    }
}
