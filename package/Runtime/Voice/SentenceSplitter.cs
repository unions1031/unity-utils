// 합성할 글을 문장 단위로 나눕니다.
using System.Collections.Generic;
using System.Text;

namespace UnityUtils.Voice
{
    /// <summary>글을 문장으로 나눕니다. 첫 소리를 빨리 내고 문장 사이에서 취소할 수 있게 하려는 것입니다.</summary>
    public static class SentenceSplitter
    {
        /// <summary>마침표·물음표·느낌표·말줄임표 뒤 공백과 줄바꿈에서 나눕니다. 빈 문장은 뺍니다.</summary>
        public static IReadOnlyList<string> Split(string text)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(text))
                return result;

            var current = new StringBuilder();
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '\n' || c == '\r')
                {
                    Flush(current, result);
                    continue;
                }

                current.Append(c);
                if (IsEnd(c) && (i + 1 == text.Length || char.IsWhiteSpace(text[i + 1])))
                    Flush(current, result);
            }

            Flush(current, result);
            return result;
        }

        private static bool IsEnd(char c) => c == '.' || c == '?' || c == '!' || c == '…' || c == '。' || c == '？' || c == '！';

        private static void Flush(StringBuilder current, List<string> result)
        {
            var sentence = current.ToString().Trim();
            current.Clear();
            if (sentence.Length > 0)
                result.Add(sentence);
        }
    }
}
