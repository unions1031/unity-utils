// 가상 키보드 웹 스크립트가 편집 내용을 안전한 자바스크립트로, 번호 붙은 대기열 명령으로 만드는지 검증합니다.
using System;
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class KeyboardScriptsTests
    {
        private const string Push = "(window.__unityUtilsKeyboard=window.__unityUtilsKeyboard||[]).push(";
        private const string Flush = "window.unityUtils&&window.unityUtils._kb&&window.unityUtils._kb.flush();";

        [Test]
        public void EditQuotesTextSafely()
        {
            var script = KeyboardScripts.Edit(3, 1, "한\"</script>\\\n" + (char)0x2028);
            Assert.That(script, Is.EqualTo(Push + "[3,'edit',1,\"한\\\"\\u003c/script>\\\\\\n\\u2028\"]);" + Flush));
        }

        [Test]
        public void EnterAndBlurAreQueuedInOrder()
        {
            Assert.That(KeyboardScripts.Enter(4), Is.EqualTo(Push + "[4,'enter']);" + Flush));
            Assert.That(KeyboardScripts.Blur(5), Is.EqualTo(Push + "[5,'blur']);" + Flush));
        }

        [Test]
        public void RejectsBadNumbers()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => KeyboardScripts.Edit(1, -1, "a"));
            Assert.Throws<ArgumentOutOfRangeException>(() => KeyboardScripts.Edit(0, 0, "a"));
        }

        [Test]
        public void InstallUsesFocusCommandAndNeverSendsValues()
        {
            StringAssert.Contains("'" + KeyboardScripts.FocusCommand + "'", KeyboardScripts.Install);
            StringAssert.DoesNotContain("value:", KeyboardScripts.Install, "입력칸 값은 Unity로 보내지 않습니다.");
            StringAssert.DoesNotContain("number:", KeyboardScripts.Install, "숫자 칸은 값 설정이 입력 중간값을 지우므로 대상에서 뺍니다.");
        }
    }
}
