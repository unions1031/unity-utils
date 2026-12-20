// 인스펙터에 넣은 기본 주소·시간 제한·공통 헤더로 ApiClient를 만들어 주는 컴포넌트입니다.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityUtils.Http
{
    /// <summary>
    /// 장면에 놓고 기본 주소를 넣으면 <see cref="Client"/>로 <see cref="ApiClient"/>를 씁니다(전송은 <see cref="Http.Default"/>).
    /// 인증 토큰처럼 장면 파일에 남기면 안 되는 값은 인스펙터 대신 실행 중에 <see cref="ApiClient.SetDefaultHeader"/>로 넣습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ApiClientSettings : MonoBehaviour
    {
        [Serializable]
        public struct Header
        {
            public string name;
            public string value;
        }

        [Tooltip("쿼리 없는 절대 http(s) 주소. 예: https://example.com/api/")]
        [SerializeField] private string baseUrl = "https://example.com/";

        [Tooltip("요청 제한 시간(초)")]
        [Min(0.1f)]
        [SerializeField] private float timeoutSeconds = 30f;

        [Tooltip("모든 요청에 붙일 헤더. 장면 파일에 저장되므로 비밀 값은 넣지 않습니다.")]
        [SerializeField] private List<Header> headers = new List<Header>();

        private ApiClient _client;

        /// <summary>인스펙터 값으로 처음 쓸 때 만든 클라이언트입니다. 이후 인스펙터 값을 바꿔도 반영되지 않습니다.</summary>
        public ApiClient Client => _client ??= Create();

        private ApiClient Create()
        {
            var client = new ApiClient(Http.Default, baseUrl) { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            foreach (var header in headers)
            {
                if (!string.IsNullOrEmpty(header.name)) client.SetDefaultHeader(header.name, header.value ?? "");
            }
            return client;
        }
    }
}
