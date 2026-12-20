// 가상 키보드용 웹 스크립트: 입력칸 포커스를 Unity에 알리고, Unity가 보낸 편집을 순서대로 입력칸에 써 넣음
using System;
using System.Text;

namespace UnityUtils.WebView
{
    /// <summary>
    /// 페이지에 넣는 가상 키보드 스크립트입니다. 입력칸 값은 Unity로 보내지 않고(비밀번호 보호), 포커스 여부와 종류(text, password, multiline)만 알립니다.
    /// <para>
    /// 웹뷰 라이브러리에 따라(UWB) 스크립트 실행 순서가 보장되지 않으므로, 편집 명령은 번호를 붙여 페이지의 대기열에 넣고 번호 순서대로 적용합니다.
    /// 설치 스크립트도 <see cref="WebScripts.Shim"/>이 늦게 설치되면 기다렸다가 시작합니다.
    /// </para>
    /// </summary>
    public static class KeyboardScripts
    {
        /// <summary>페이지가 포커스 변화를 알릴 때 부르는 Bridge 명령 이름입니다.</summary>
        public const string FocusCommand = "unityUtils.keyboard";

        private const string QueueName = "window.__unityUtilsKeyboard";
        private const char LineSeparator = (char)0x2028;
        private const char ParagraphSeparator = (char)0x2029;

        public const string Install = @"(function () {
    function init() {
        var u = window.unityUtils;
        if (!u || u._kb) return;
        var types = { text: 1, search: 1, email: 1, url: 1, tel: 1, password: 1 };
        var target = null;
        var sentKind;
        var next = 1;
        function kindOf(el) {
            if (!el || el.disabled || el.readOnly) return null;
            if (el.tagName === 'TEXTAREA') return 'multiline';
            if (el.tagName !== 'INPUT') return null;
            var type = (el.getAttribute('type') || 'text').toLowerCase();
            if (!types[type]) return null;
            return type === 'password' ? 'password' : 'text';
        }
        function send(kind) {
            sentKind = kind;
            u.call('" + FocusCommand + @"', { open: !!kind, kind: kind }).catch(function () { });
        }
        // 포커스가 바뀌거나 페이지를 눌러 커서가 옮겨질 수 있을 때 알립니다. Unity는 이 알림마다 한글 조합을 끝냅니다.
        function report() {
            var el = document.activeElement;
            var kind = kindOf(el);
            target = kind ? el : null;
            if (kind === sentKind && !kind) return;
            send(kind);
        }
        function later() { setTimeout(report, 0); }
        document.addEventListener('focusin', later, true);
        document.addEventListener('focusout', later, true);
        document.addEventListener('mousedown', later, true);
        function setValue(el, value) {
            var proto = el.tagName === 'TEXTAREA' ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
            Object.getOwnPropertyDescriptor(proto, 'value').set.call(el, value);
        }
        function edit(del, text) {
            var el = target;
            if (!el || document.activeElement !== el) return;
            var value = el.value, start = null, end = null;
            try { start = el.selectionStart; end = el.selectionEnd; } catch (e) { }
            if (start === null || start === undefined) start = end = value.length;
            if (start === end) start = Math.max(0, start - del);
            var cut = false;
            if (el.maxLength > 0) {
                var room = el.maxLength - (value.length - (end - start));
                if (text.length > room) { text = text.slice(0, Math.max(0, room)); cut = true; }
            }
            if (start !== end || text) {
                setValue(el, value.slice(0, start) + text + value.slice(end));
                try { el.setSelectionRange(start + text.length, start + text.length); } catch (e) { }
                var init = { bubbles: true, inputType: text ? 'insertText' : 'deleteContentBackward', data: text || null };
                var event;
                try { event = new InputEvent('input', init); } catch (e) { event = new Event('input', { bubbles: true }); }
                el.dispatchEvent(event);
            }
            // 글자가 잘리면 Unity의 조합 상태와 입력칸이 어긋나므로 조합을 끝내게 알립니다.
            if (cut) send(kindOf(el));
        }
        function key(el, type) {
            return el.dispatchEvent(new KeyboardEvent(type, { key: 'Enter', code: 'Enter', keyCode: 13, which: 13, bubbles: true, cancelable: true }));
        }
        function enter() {
            var el = target;
            if (!el || document.activeElement !== el) return;
            if (el.tagName === 'TEXTAREA') { edit(0, '\n'); return; }
            var go = key(el, 'keydown');
            key(el, 'keypress');
            key(el, 'keyup');
            el.dispatchEvent(new Event('change', { bubbles: true }));
            if (go && el.form) {
                if (el.form.requestSubmit) el.form.requestSubmit(); else el.form.submit();
            }
        }
        function blur() {
            var el = document.activeElement;
            if (el && el.blur) el.blur();
        }
        function flush() {
            var queue = " + QueueName + @" || [];
            queue.sort(function (a, b) { return a[0] - b[0]; });
            while (queue.length && queue[0][0] <= next) {
                var item = queue.shift();
                if (item[0] < next) continue;
                next++;
                if (item[1] === 'edit') edit(item[2], item[3]);
                else if (item[1] === 'enter') enter();
                else if (item[1] === 'blur') blur();
            }
        }
        u._kb = { flush: flush };
        report();
        flush();
    }
    if (window.unityUtils) init();
    else window.addEventListener('unityutilsready', init);
}());";

        /// <summary>커서 앞 글자 deleteBefore개를 지우고 text를 넣는 스크립트입니다. seq는 페이지마다 1부터 하나씩 올립니다.</summary>
        public static string Edit(int seq, int deleteBefore, string text)
        {
            if (deleteBefore < 0)
                throw new ArgumentOutOfRangeException(nameof(deleteBefore));
            return Command(seq, "'edit'," + deleteBefore + "," + Quote(text ?? ""));
        }

        /// <summary>Enter(여러 줄 칸은 줄바꿈, 한 줄 칸은 Enter 키 이벤트와 폼 제출)입니다.</summary>
        public static string Enter(int seq) => Command(seq, "'enter'");

        /// <summary>입력칸 포커스를 뺍니다.</summary>
        public static string Blur(int seq) => Command(seq, "'blur'");

        private static string Command(int seq, string args)
        {
            if (seq < 1)
                throw new ArgumentOutOfRangeException(nameof(seq));
            return "(" + QueueName + "=" + QueueName + "||[]).push([" + seq + "," + args + "]);" +
                   "window.unityUtils&&window.unityUtils._kb&&window.unityUtils._kb.flush();";
        }

        // 자바스크립트 문자열 리터럴로 바꿉니다.
        internal static string Quote(string value)
        {
            var script = new StringBuilder("\"");
            foreach (var character in value)
            {
                switch (character)
                {
                    case '\\': script.Append("\\\\"); break;
                    case '"': script.Append("\\\""); break;
                    case '\n': script.Append("\\n"); break;
                    case '\r': script.Append("\\r"); break;
                    case '\t': script.Append("\\t"); break;
                    case '<': script.Append("\\u003c"); break;
                    case LineSeparator: script.Append("\\u2028"); break;
                    case ParagraphSeparator: script.Append("\\u2029"); break;
                    default:
                        if (character < 0x20)
                            script.Append("\\u").Append(((int)character).ToString("x4"));
                        else
                            script.Append(character);
                        break;
                }
            }
            return script.Append('"').ToString();
        }
    }
}
