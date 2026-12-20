// 상위 계층이 서비스별 공통 응답 형식을 해석해 끼우는 자리를 정의합니다.
namespace UnityUtils.Http
{
    /// <summary>HTTP 응답을 성공 여부, 오류, 해석한 값으로 바꾸는 계약입니다.</summary>
    public interface IResponseInterpreter
    {
        /// <summary>받은 응답을 해석합니다. null을 돌려주면 안 됩니다.</summary>
        ApiResult Interpret(HttpResponse response);
    }
}
