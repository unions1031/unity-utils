// 한 프레임에 함께 들어온 글자와 글쇠를 나눠, 조합이 끝난 글자를 그 조합을 끝낸 글쇠(Enter 등)보다 먼저 보내게 하는 순서 정리
using System;
using System.Collections.Generic;

namespace UnityUtils.WebView
{
    /// <summary>한 프레임에 웹 엔진으로 보낼 키보드 입력입니다.</summary>
    public readonly struct KeyFrame<TKey>
    {
        public KeyFrame(TKey[] down, TKey[] up, string text)
        {
            Down = down ?? Array.Empty<TKey>();
            Up = up ?? Array.Empty<TKey>();
            Text = text ?? string.Empty;
        }

        public TKey[] Down { get; }
        public TKey[] Up { get; }
        public string Text { get; }
        public bool IsEmpty => Down.Length == 0 && Up.Length == 0 && Text.Length == 0;
    }

    /// <summary>
    /// 웹 엔진은 한 묶음 안에서 글쇠를 글자보다 먼저 처리합니다. 한글을 조합하는 중에 Enter를 누르면 마지막 글자와 Enter가 같은 프레임에 와서
    /// 페이지가 마지막 글자 없이 Enter를 받습니다. 이때 글자를 먼저 보내고 Enter는 다음 프레임에 보냅니다.
    /// 프레임마다 <see cref="Next"/>를 한 번 부르고, 돌려받은 것을 보냅니다.
    /// </summary>
    public sealed class TextBeforeKeys<TKey>
    {
        private readonly Func<TKey, bool> _endsText;
        private readonly Queue<KeyFrame<TKey>> _queue = new Queue<KeyFrame<TKey>>();

        /// <param name="endsText">글자를 만들지 않고 조합을 끝내는 글쇠(Enter, Tab, 방향키 등)이면 참</param>
        public TextBeforeKeys(Func<TKey, bool> endsText)
        {
            _endsText = endsText ?? throw new ArgumentNullException(nameof(endsText));
        }

        /// <summary>이번 프레임에 읽은 입력을 넣고, 이번 프레임에 보낼 입력을 받습니다. 밀린 것이 있으면 온 차례대로 프레임마다 하나씩 나옵니다.</summary>
        public KeyFrame<TKey> Next(TKey[] down, TKey[] up, string text)
        {
            Add(new KeyFrame<TKey>(down, up, text));
            return _queue.Count > 0 ? _queue.Dequeue() : new KeyFrame<TKey>(null, null, null);
        }

        /// <summary>밀린 입력을 버립니다(입력을 시작하거나 멈출 때).</summary>
        public void Clear() => _queue.Clear();

        private void Add(KeyFrame<TKey> input)
        {
            if (input.IsEmpty)
                return;
            var length = LeadingTextLength(input.Text);
            var later = length > 0 ? Array.FindAll(input.Down, k => _endsText(k)) : Array.Empty<TKey>();
            if (later.Length == 0)
            {
                _queue.Enqueue(input);
                return;
            }
            // 미룬 글쇠의 뗌은 누름보다 앞서지 않게 같이 미룹니다.
            _queue.Enqueue(new KeyFrame<TKey>(
                Array.FindAll(input.Down, k => !_endsText(k)),
                Array.FindAll(input.Up, k => Array.IndexOf(later, k) < 0),
                input.Text.Substring(0, length)));
            _queue.Enqueue(new KeyFrame<TKey>(
                later,
                Array.FindAll(input.Up, k => Array.IndexOf(later, k) >= 0),
                input.Text.Substring(length)));
        }

        // 글쇠보다 먼저 온 것이 확실한 글자의 길이. 제어 문자(Enter의 \r 등) 앞의 글자이거나, 입력기가 넣은 글자(ASCII 밖)가 있을 때입니다.
        // ASCII 글자만 있고 제어 문자가 없으면(방향키와 a를 같은 프레임에 누름) 앞뒤를 알 수 없어 그대로 둡니다.
        private static int LeadingTextLength(string text)
        {
            var composed = false;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] < ' ' || text[i] == '\u007f')
                    return i;
                composed |= text[i] > '\u007f';
            }
            return composed ? text.Length : 0;
        }
    }
}
