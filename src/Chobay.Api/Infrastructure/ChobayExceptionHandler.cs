using Chobay.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Infrastructure;

/// <summary>
/// Chuyển exception thành ProblemDetails thống nhất (RFC 9457), phân biệt rõ lỗi client (4xx) và lỗi server (5xx):
///   DomainException       → 4xx, kèm "code" để client/test biết chính xác lý do
///   NotImplementedException → 501, nói rõ phần nào chưa làm (giai đoạn TDD)
///   còn lại              → 500, KHÔNG trả chi tiết exception ra ngoài
/// </summary>
public class ChobayExceptionHandler(IProblemDetailsService problemDetails, ILogger<ChobayExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception ex, CancellationToken ct)
    {
        var pd = ex switch
        {
            DomainException d => new ProblemDetails { Status = StatusFor(d.Code), Title = d.Message, Extensions = { ["code"] = d.Code } },
            NotImplementedException n => new ProblemDetails { Status = StatusCodes.Status501NotImplemented, Title = "Chưa implement", Detail = n.Message },
            _ => new ProblemDetails { Status = StatusCodes.Status500InternalServerError, Title = "Lỗi máy chủ" },
        };
        if (pd.Status >= 500) logger.LogError(ex, "Unhandled exception");

        http.Response.StatusCode = pd.Status!.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = pd, Exception = ex });
    }

    /// <summary>Quy ước theo mã lỗi Auth và hậu tố của mã lỗi nghiệp vụ.</summary>
    public static int StatusFor(string code) => code switch
    {
        "auth.invalid_credentials" => StatusCodes.Status401Unauthorized,
        "auth.locked" => StatusCodes.Status403Forbidden,
        "auth.email_taken" => StatusCodes.Status409Conflict,
        _ when code.EndsWith(".not_found") => StatusCodes.Status404NotFound,
        _ when code.EndsWith(".forbidden") || code == "seller.not_verified" => StatusCodes.Status403Forbidden,
        _ when code.EndsWith(".invalid_transition") || code.EndsWith(".insufficient") || code.Contains("duplicate")
               || code.EndsWith(".not_active") || code.EndsWith("not_payable") => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
