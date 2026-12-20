// 시스템 키보드의 글자 전체가 바뀐 것을 "커서 앞 몇 글자 지우고 무엇을 넣기"로 바꾸는 순수 계산
namespace UnityUtils.WebView
{
    /// <summary>
    /// 시스템 키보드는 지금까지 친 글자 전체만 알려 줍니다. 이전 값과 견주어 <see cref="KeyboardScripts.Edit"/>에 넘길 값을 구합니다.
    /// 글자는 끝에서만 바뀐다고 봅니다(가운데를 고치면 바뀐 자리부터 끝까지 다시 씁니다).
    /// </summary>
    public static class KeyboardEdits
    {
        /// <summary>바뀐 것이 없으면 false입니다.</summary>
        public static bool Diff(string before, string after, out int deleteBefore, out string insert)
        {
            before = before ?? string.Empty;
            after = after ?? string.Empty;
            var same = 0;
            var max = before.Length < after.Length ? before.Length : after.Length;
            while (same < max && before[same] == after[same])
                same++;
            if (same == before.Length && same == after.Length)
            {
                deleteBefore = 0;
                insert = string.Empty;
                return false;
            }
            // 대리 쌍(이모지 등)의 앞쪽 절반만 같으면 그 글자는 통째로 다시 씁니다.
            if (same > 0 && char.IsHighSurrogate(before[same - 1]))
                same--;
            deleteBefore = before.Length - same;
            insert = after.Substring(same);
            return deleteBefore > 0 || insert.Length > 0;
        }
    }
}
