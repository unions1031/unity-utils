// UnityWebRequest를 사용해 HTTP 요청을 전송합니다.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace UnityUtils.Http
{
    /// <summary>UnityWebRequest 전송입니다. Unity 메인 스레드에서 호출해야 합니다.</summary>
    public sealed class UnityWebRequestTransport : IHttpTransport
    {
        /// <summary>Unity 메인 스레드에서 요청을 보내고 완료까지 비동기로 기다립니다.</summary>
        public async Task<HttpResponse> SendAsync(HttpRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using (var webRequest = new UnityWebRequest(request.Url, ToVerb(request.Method)))
            {
                webRequest.redirectLimit = request.MaxRedirects;
                webRequest.downloadHandler = new DownloadHandlerBuffer();
                if (request.Body != null)
                {
                    webRequest.uploadHandler = new UploadHandlerRaw(request.Body) { contentType = request.ContentType };
                }
                foreach (var header in request.Headers)
                {
                    webRequest.SetRequestHeader(header.Key, header.Value);
                }
                if (request.ContentType != null)
                {
                    webRequest.SetRequestHeader("Content-Type", request.ContentType);
                }

                var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var operation = webRequest.SendWebRequest();
                operation.completed += _ => completed.TrySetResult(true);
                using (cancellationToken.Register(() => cancelled.TrySetResult(true)))
                {
                    await Task.WhenAny(completed.Task, cancelled.Task);
                    if (cancellationToken.IsCancellationRequested)
                    {
                        webRequest.Abort();
                        throw new OperationCanceledException(cancellationToken);
                    }
                }

                var statusCode = (int)webRequest.responseCode;
                if (webRequest.result == UnityWebRequest.Result.ConnectionError)
                {
                    // 리다이렉트 제한 0은 Unity에서 연결 오류가 될 수 있으나 받은 3xx를 보존합니다.
                    if (request.MaxRedirects != 0 || statusCode < 300 || statusCode > 399)
                    {
                        throw new HttpRequestFailedException(HttpFailureKind.Network, request.Url);
                    }
                }
                if (webRequest.result == UnityWebRequest.Result.DataProcessingError)
                {
                    throw new HttpRequestFailedException(HttpFailureKind.Network, request.Url);
                }
                Dictionary<string, string> headers = webRequest.GetResponseHeaders();
                return new HttpResponse(statusCode, headers, webRequest.downloadHandler.data);
            }
        }

        private static string ToVerb(HttpMethod method)
        {
            switch (method)
            {
                case HttpMethod.Get: return UnityWebRequest.kHttpVerbGET;
                case HttpMethod.Post: return UnityWebRequest.kHttpVerbPOST;
                case HttpMethod.Put: return UnityWebRequest.kHttpVerbPUT;
                case HttpMethod.Patch: return "PATCH";
                case HttpMethod.Delete: return UnityWebRequest.kHttpVerbDELETE;
                default: throw new ArgumentOutOfRangeException(nameof(method));
            }
        }
    }
}
