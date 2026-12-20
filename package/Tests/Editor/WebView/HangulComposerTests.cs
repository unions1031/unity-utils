// 가상 키보드 두벌식 한글 조합기가 만드는 편집 결과를 검증합니다.
using System.Text;
using NUnit.Framework;
using UnityUtils.WebView;

namespace UnityUtils.Tests.WebView
{
    public sealed class HangulComposerTests
    {
        private HangulComposer _composer;
        private StringBuilder _text;

        [SetUp]
        public void SetUp()
        {
            _composer = new HangulComposer();
            _text = new StringBuilder();
        }

        // 키를 차례로 누르고 입력칸 글자를 돌려줍니다. '<'는 지우기, ' '는 공백입니다.
        private string Type(string keys)
        {
            foreach (var key in keys)
            {
                var edit = key == '<' ? _composer.Backspace() : key == ' ' ? _composer.InputText(" ") : _composer.Input(key);
                Apply(edit);
            }
            return _text.ToString();
        }

        private void Apply(TextEdit edit)
        {
            var delete = System.Math.Min(edit.DeleteBefore, _text.Length);
            _text.Remove(_text.Length - delete, delete);
            _text.Append(edit.Insert);
        }

        [TestCase("ㅎㅏㄴㄱㅡㄹ", "한글")]
        [TestCase("ㅇㅏㄴㄴㅕㅇㅎㅏㅅㅔㅇㅛ", "안녕하세요")]
        [TestCase("ㄷㅏㄹㄱ", "닭")]
        [TestCase("ㄷㅏㄹㄱㅇㅣ", "닭이")]
        [TestCase("ㄷㅏㄹㄱㅏ", "달가")]
        [TestCase("ㄱㅗㅏ", "과")]
        [TestCase("ㅇㅜㅣ", "위")]
        [TestCase("ㅇㅡㅣㅅㅏ", "의사")]
        [TestCase("ㄱㄱ", "ㄱㄱ")]
        [TestCase("ㅏㅏ", "ㅏㅏ")]
        [TestCase("ㅗㅏ", "ㅘ")]
        [TestCase("ㄲㅏㄸ", "까ㄸ")]
        [TestCase("ㅂㅏㅂ ㅁㅓㄱㅇㅓ", "밥 먹어")]
        public void ComposesSyllables(string keys, string expected)
        {
            Assert.That(Type(keys), Is.EqualTo(expected));
        }

        [TestCase("ㅎㅏㄴ<", "하")]
        [TestCase("ㅎㅏㄴ<<", "ㅎ")]
        [TestCase("ㅎㅏㄴ<<<", "")]
        [TestCase("ㄷㅏㄹㄱ<", "달")]
        [TestCase("ㄱㅗㅏ<", "고")]
        [TestCase("ㅗㅏ<", "ㅗ")]
        public void BackspaceRemovesLastJamo(string keys, string expected)
        {
            Assert.That(Type(keys), Is.EqualTo(expected));
        }

        [Test]
        public void BackspaceWithoutCompositionDeletesOneCharacter()
        {
            Type("ㅎㅏㄴ ");
            Assert.That(_composer.IsComposing, Is.False);
            Assert.That(_composer.Backspace(), Is.EqualTo(new TextEdit(1, "")));
        }

        [Test]
        public void NonJamoCommitsComposition()
        {
            Assert.That(Type("ㄱㅏ"), Is.EqualTo("가"));
            Assert.That(_composer.Input('a'), Is.EqualTo(new TextEdit(0, "a")));
            Assert.That(_composer.IsComposing, Is.False);
        }

        [Test]
        public void EditReplacesOnlyComposingSyllable()
        {
            Type("ㄱㅏ");
            Assert.That(_composer.Input('ㄴ'), Is.EqualTo(new TextEdit(1, "간")));
            Assert.That(_composer.Input('ㅏ'), Is.EqualTo(new TextEdit(1, "가나")));
            Assert.That(_composer.Composing, Is.EqualTo("나"));
        }

        [Test]
        public void CommitAndResetEndComposition()
        {
            Type("ㄱ");
            Assert.That(_composer.Commit().IsEmpty, Is.True);
            Assert.That(_composer.IsComposing, Is.False);
            Assert.That(_composer.Input('ㅏ'), Is.EqualTo(new TextEdit(0, "ㅏ")));
        }
    }
}
