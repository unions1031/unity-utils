// 웹 페이지 shim과 안전한 응답 전달 스크립트를 제공합니다.
using System;
using System.Text;

namespace UnityUtils.WebView
{
    public static class WebScripts
    {
        public const string Shim = @"(function () {
    if (window.unityUtils) return;
    var nextId = 0;
    var pending = Object.create(null);
    var handlers = Object.create(null);
    var queue = [];
    var transport = null;
    var api = {
        call: function (name, payload) {
            return new Promise(function (resolve, reject) {
                var id = String(++nextId);
                pending[id] = { resolve: resolve, reject: reject };
                var text = JSON.stringify({ id: id, name: name, payload: payload });
                if (transport) transport(text);
                else queue.push(text);
            });
        },
        on: function (event, handler) {
            var list = handlers[event] || (handlers[event] = []);
            list.push(handler);
            return function () {
                var index = list.indexOf(handler);
                if (index !== -1) list.splice(index, 1);
            };
        },
        _receive: function (text) {
            var message;
            try { message = JSON.parse(text); }
            catch (e) { return; }
            if (!message || typeof message !== 'object') return;
            if (typeof message.event === 'string') {
                var list = handlers[message.event];
                if (!list) return;
                list = list.slice();
                for (var i = 0; i < list.length; i++) {
                    try { list[i](message.payload); }
                    catch (e) { }
                }
                return;
            }
            var entry = pending[message.id];
            if (!entry) return;
            delete pending[message.id];
            if (message.ok) entry.resolve(message.result);
            else {
                var error = new Error(message.error && message.error.message);
                error.code = message.error && message.error.code;
                entry.reject(error);
            }
        },
        _post: function (text) {
            if (typeof text !== 'string') return;
            if (transport) transport(text);
            else queue.push(text);
        },
        _setTransport: function (fn) {
            transport = fn;
            if (!transport) return;
            while (queue.length) transport(queue.shift());
        }
    };
    window.unityUtils = api;
    if (window.dispatchEvent) window.dispatchEvent(new Event('unityutilsready'));
}());";

        /// <summary>
        /// 스크립트 여러 개를 넘긴 순서대로 실행하는 스크립트 하나로 묶습니다. 하나가 예외를 던져도 다음 것은 실행합니다.
        /// 실행 순서를 보장하지 않는 웹뷰 라이브러리에서 같은 프레임에 보낸 스크립트의 순서를 지키는 데 씁니다.
        /// 문법이 틀린 스크립트가 하나라도 있으면 묶음 전체가 실행되지 않습니다.
        /// 둘 이상을 묶으면 스크립트마다 블록 안에서 실행되므로, 맨 바깥의 let·const는 다른 스크립트에서 보이지 않습니다(전역으로 둘 값은 window에 넣으세요).
        /// </summary>
        public static string Batch(System.Collections.Generic.IReadOnlyList<string> scripts)
        {
            if (scripts == null)
                throw new ArgumentNullException(nameof(scripts));
            if (scripts.Count == 1)
                return scripts[0];
            var batch = new StringBuilder();
            foreach (var script in scripts)
            {
                // 줄 끝 주석으로 끝나는 스크립트가 닫는 괄호를 삼키지 않게 줄을 바꿉니다.
                batch.Append("try{\n").Append(script).Append("\n}catch(e){console.error(e);}\n");
            }
            return batch.ToString();
        }

        public static string Deliver(string json)
        {
            if (json == null)
                throw new ArgumentNullException(nameof(json));

            var script = new StringBuilder("window.unityUtils&&window.unityUtils._receive(\"");
            foreach (var character in json)
            {
                switch (character)
                {
                    case '\\': script.Append("\\\\"); break;
                    case '"': script.Append("\\\""); break;
                    case '\n': script.Append("\\n"); break;
                    case '\r': script.Append("\\r"); break;
                    case '\t': script.Append("\\t"); break;
                    case '<': script.Append("\\u003c"); break;
                    case '\u2028': script.Append("\\u2028"); break;
                    case '\u2029': script.Append("\\u2029"); break;
                    default:
                        if (character < 0x20)
                            script.Append("\\u").Append(((int)character).ToString("x4"));
                        else
                            script.Append(character);
                        break;
                }
            }
            return script.Append("\");").ToString();
        }
    }
}
