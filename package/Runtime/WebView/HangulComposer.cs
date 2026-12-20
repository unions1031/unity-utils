// 가상 키보드의 두벌식 한글 조합기(자모 입력을 글자 단위 편집으로 바꿈)
using System;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 입력 결과로 커서 앞 글자 몇 개를 지우고 무엇을 넣을지입니다. 조합 중인 글자는 매번 지우고 다시 넣습니다.
    /// </summary>
    public readonly struct TextEdit : IEquatable<TextEdit>
    {
        public TextEdit(int deleteBefore, string insert)
        {
            DeleteBefore = deleteBefore;
            Insert = insert ?? "";
        }

        public int DeleteBefore { get; }
        public string Insert { get; }
        public bool IsEmpty => DeleteBefore == 0 && Insert.Length == 0;

        public bool Equals(TextEdit other) => DeleteBefore == other.DeleteBefore && Insert == other.Insert;
        public override bool Equals(object obj) => obj is TextEdit other && Equals(other);
        public override int GetHashCode() => DeleteBefore * 397 ^ Insert.GetHashCode();
        public override string ToString() => $"-{DeleteBefore} +\"{Insert}\"";
    }

    /// <summary>
    /// 두벌식 한글 조합기입니다. 호환 자모(ㄱ, ㅏ 등)를 넣으면 조합 중인 글자를 바꾸는 <see cref="TextEdit"/>을 돌려줍니다.
    /// 자모가 아닌 글자는 조합을 끝내고 그대로 넣습니다.
    /// </summary>
    public sealed class HangulComposer
    {
        private const string Choseong = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        private const string Jungseong = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
        private const string Jongseong = "\0ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";

        // 겹모음·겹받침: 앞 자모, 뒤 자모, 합친 자모
        private static readonly string[] VowelPairs = { "ㅗㅏㅘ", "ㅗㅐㅙ", "ㅗㅣㅚ", "ㅜㅓㅝ", "ㅜㅔㅞ", "ㅜㅣㅟ", "ㅡㅣㅢ" };
        private static readonly string[] FinalPairs =
            { "ㄱㅅㄳ", "ㄴㅈㄵ", "ㄴㅎㄶ", "ㄹㄱㄺ", "ㄹㅁㄻ", "ㄹㅂㄼ", "ㄹㅅㄽ", "ㄹㅌㄾ", "ㄹㅍㄿ", "ㄹㅎㅀ", "ㅂㅅㅄ" };

        private char _cho, _jung, _jong;

        /// <summary>조합 중인 글자입니다. 없으면 빈 문자열입니다.</summary>
        public string Composing => Render(_cho, _jung, _jong);

        public bool IsComposing => _cho != '\0' || _jung != '\0';

        public static bool IsVowel(char c) => Jungseong.IndexOf(c) >= 0;

        /// <summary>글자 하나를 넣습니다.</summary>
        public TextEdit Input(char c)
        {
            if (IsVowel(c))
                return InputVowel(c);
            if (Choseong.IndexOf(c) >= 0)
                return InputConsonant(c);
            var committed = Commit();
            return new TextEdit(committed.DeleteBefore, committed.Insert + c);
        }

        /// <summary>자모가 아닌 글자를 조합 없이 넣습니다(공백, 영문, 기호 등).</summary>
        public TextEdit InputText(string text)
        {
            Reset();
            return new TextEdit(0, text);
        }

        /// <summary>지우기. 조합 중이면 마지막 자모만 지우고, 아니면 커서 앞 글자 하나를 지웁니다.</summary>
        public TextEdit Backspace()
        {
            if (!IsComposing)
                return new TextEdit(1, "");
            if (_jong != '\0')
                _jong = First(FinalPairs, _jong);
            else if (_jung != '\0')
                _jung = First(VowelPairs, _jung);
            else
                _cho = '\0';
            return new TextEdit(1, Composing);
        }

        /// <summary>조합을 끝냅니다. 화면 글자는 그대로라 지우거나 넣을 것이 없습니다.</summary>
        public TextEdit Commit()
        {
            Reset();
            return new TextEdit(0, "");
        }

        /// <summary>입력칸이 바뀌는 등 조합 상태를 버릴 때 씁니다.</summary>
        public void Reset() => _cho = _jung = _jong = '\0';

        private TextEdit InputConsonant(char c)
        {
            var before = Composing.Length;
            if (_cho != '\0' && _jung != '\0')
            {
                if (_jong == '\0' && Jongseong.IndexOf(c) > 0)
                {
                    _jong = c;
                    return new TextEdit(before, Composing);
                }
                var pair = _jong != '\0' ? Combine(FinalPairs, _jong, c) : '\0';
                if (pair != '\0')
                {
                    _jong = pair;
                    return new TextEdit(before, Composing);
                }
            }
            var committed = Composing;
            Reset();
            _cho = c;
            return new TextEdit(before, committed + Composing);
        }

        private TextEdit InputVowel(char v)
        {
            var before = Composing.Length;
            if (_jong != '\0')
            {
                // 받침이 다음 글자 첫소리로 넘어갑니다(겹받침이면 뒤 자모만).
                var first = First(FinalPairs, _jong);
                var moved = first != '\0' ? Second(FinalPairs, _jong) : _jong;
                _jong = first;
                var committed = Composing;
                Reset();
                _cho = moved;
                _jung = v;
                return new TextEdit(before, committed + Composing);
            }
            if (_jung != '\0')
            {
                var pair = Combine(VowelPairs, _jung, v);
                if (pair != '\0')
                {
                    _jung = pair;
                    return new TextEdit(before, Composing);
                }
                var committed = Composing;
                Reset();
                _jung = v;
                return new TextEdit(before, committed + Composing);
            }
            _jung = v;
            return new TextEdit(before, Composing);
        }

        private static string Render(char cho, char jung, char jong)
        {
            if (cho != '\0' && jung != '\0')
            {
                var code = 0xAC00 + (Choseong.IndexOf(cho) * 21 + Jungseong.IndexOf(jung)) * 28 + (jong == '\0' ? 0 : Jongseong.IndexOf(jong));
                return ((char)code).ToString();
            }
            if (cho != '\0')
                return cho.ToString();
            return jung != '\0' ? jung.ToString() : "";
        }

        private static char Combine(string[] pairs, char a, char b)
        {
            foreach (var p in pairs)
            {
                if (p[0] == a && p[1] == b)
                    return p[2];
            }
            return '\0';
        }

        private static char First(string[] pairs, char combined)
        {
            foreach (var p in pairs)
            {
                if (p[2] == combined)
                    return p[0];
            }
            return '\0';
        }

        private static char Second(string[] pairs, char combined)
        {
            foreach (var p in pairs)
            {
                if (p[2] == combined)
                    return p[1];
            }
            return '\0';
        }
    }
}
