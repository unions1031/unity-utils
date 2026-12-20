// 조합이 끝난 글자를 Enter보다 먼저 보내는 순서 시험(나눔, 뗌의 차례, 밀린 입력, 나누지 않는 경우)
using System;
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class TextBeforeKeysTests
    {
        private TextBeforeKeys<string> _order;

        [SetUp]
        public void SetUp() => _order = new TextBeforeKeys<string>(k => k == "Enter" || k == "Left");

        private static string[] Keys(params string[] keys) => keys;

        private void Expect(KeyFrame<string> frame, string[] down, string[] up, string text)
        {
            Assert.That(frame.Down, Is.EqualTo(down));
            Assert.That(frame.Up, Is.EqualTo(up));
            Assert.That(frame.Text, Is.EqualTo(text));
        }

        [Test]
        public void ComposedTextGoesBeforeEnter()
        {
            Expect(_order.Next(Keys("Enter"), null, "다\r"), Keys(), Keys(), "다");
            Expect(_order.Next(null, null, null), Keys("Enter"), Keys(), "\r");
            Assert.That(_order.Next(null, null, null).IsEmpty, Is.True);
        }

        [Test]
        public void ComposedTextGoesBeforeAKeyWithoutCharacter()
        {
            Expect(_order.Next(Keys("Left"), null, "다"), Keys(), Keys(), "다");
            Expect(_order.Next(null, null, ""), Keys("Left"), Keys(), "");
        }

        [Test]
        public void ReleaseNeverComesBeforeTheDeferredPress()
        {
            // 같은 프레임의 뗌은 미룬 누름과 함께, 다음 프레임의 뗌은 그 뒤에 나갑니다.
            Expect(_order.Next(Keys("Enter"), Keys("Enter", "K"), "다\r"), Keys(), Keys("K"), "다");
            Expect(_order.Next(null, null, null), Keys("Enter"), Keys("Enter"), "\r");

            _order.Next(Keys("Enter"), null, "다\r");
            Expect(_order.Next(null, Keys("Enter"), null), Keys("Enter"), Keys(), "\r");
            Expect(_order.Next(null, null, null), Keys(), Keys("Enter"), "");
        }

        [Test]
        public void InputDuringTheDelayKeepsItsOrder()
        {
            _order.Next(Keys("Enter"), null, "다\r");
            Expect(_order.Next(Keys("A"), null, "a"), Keys("Enter"), Keys(), "\r");
            Expect(_order.Next(null, Keys("A"), null), Keys("A"), Keys(), "a");
            Expect(_order.Next(null, null, null), Keys(), Keys("A"), "");
        }

        [Test]
        public void OtherInputIsNotDelayed()
        {
            Expect(_order.Next(Keys("Enter"), null, "\r"), Keys("Enter"), Keys(), "\r");
            Expect(_order.Next(Keys("Space"), null, "다 "), Keys("Space"), Keys(), "다 ");
            Expect(_order.Next(Keys("Slash"), null, "é"), Keys("Slash"), Keys(), "é");
            Expect(_order.Next(Keys("Left", "A"), null, "a"), Keys("Left", "A"), Keys(), "a");
            Expect(_order.Next(Keys("Enter"), null, "\r가"), Keys("Enter"), Keys(), "\r가");
            Assert.That(_order.Next(null, null, null).IsEmpty, Is.True);
        }

        [Test]
        public void TypedLetterBeforeEnterInOneFrameGoesFirst()
        {
            Expect(_order.Next(Keys("A", "Enter"), null, "a\r"), Keys("A"), Keys(), "a");
            Expect(_order.Next(null, null, null), Keys("Enter"), Keys(), "\r");
        }

        [Test]
        public void ClearDropsDeferredInput()
        {
            _order.Next(Keys("Enter"), null, "다\r");
            _order.Clear();
            Assert.That(_order.Next(null, null, null).IsEmpty, Is.True);
        }

        [Test]
        public void RuleIsRequired() => Assert.Throws<ArgumentNullException>(() => new TextBeforeKeys<string>(null));
    }
}
