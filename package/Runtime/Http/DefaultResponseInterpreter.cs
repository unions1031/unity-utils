// 해석 없이 HTTP 상태 코드만으로 성공을 판단하는 기본 응답 해석기입니다.
namespace UnityUtils.Http
{
    /// <summary>상태 코드가 2xx이면 성공으로 보고 본문은 해석하지 않습니다.</summary>
    public sealed class DefaultResponseInterpreter : IResponseInterpreter
    {
        /// <summary>공용 인스턴스입니다.</summary>
        public static DefaultResponseInterpreter Instance { get; } = new DefaultResponseInterpreter();

        /// <summary>응답의 상태 코드로 성공 여부만 정합니다.</summary>
        public ApiResult Interpret(HttpResponse response)
        {
            return new ApiResult(response, response.IsSuccess);
        }
    }
}
