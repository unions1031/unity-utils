// 응답 해석기가 만든 API 호출 결과를 담습니다.
using System;

namespace UnityUtils.Http
{
    /// <summary>원래 응답과 해석기가 정한 성공 여부, 오류, 값입니다.</summary>
    public sealed class ApiResult
    {
        /// <summary>결과를 생성합니다.</summary>
        public ApiResult(HttpResponse response, bool isSuccess, string errorCode = null, string errorMessage = null, object data = null)
        {
            Response = response ?? throw new ArgumentNullException(nameof(response));
            IsSuccess = isSuccess;
            ErrorCode = errorCode;
            ErrorMessage = errorMessage;
            Data = data;
        }

        /// <summary>받은 HTTP 응답입니다.</summary>
        public HttpResponse Response { get; }

        /// <summary>해석기가 판단한 성공 여부입니다.</summary>
        public bool IsSuccess { get; }

        /// <summary>해석기가 정한 오류 코드이며 없으면 null입니다.</summary>
        public string ErrorCode { get; }

        /// <summary>해석기가 정한 오류 설명이며 없으면 null입니다.</summary>
        public string ErrorMessage { get; }

        /// <summary>해석기가 본문에서 꺼낸 값이며 없으면 null입니다.</summary>
        public object Data { get; }
    }
}
