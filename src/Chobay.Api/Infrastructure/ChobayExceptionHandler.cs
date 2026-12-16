using Chobay.Api.Auth;
using Chobay.Api.Repositories;
using Chobay.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Chobay.Api.Infrastructure;

/// <summary>
/// Bắt DomainException ngay trong user-code trước khi exception đi qua ExceptionHandlerMiddleware của framework
/// (giúp Visual Studio F5 với "Just My Code" không dừng báo "Exception User-Unhandled" cho lỗi nghiệp vụ 4xx).
/// </summary>
public class DomainExceptionMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (DomainException d)
        {
            if (!http.Response.HasStarted)
            {
                http.Response.StatusCode = ChobayExceptionHandler.StatusFor(d.Code);
                var problemDetails = http.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = http.Response.StatusCode,
                        Title = d.Message,
                        Extensions = { ["code"] = d.Code },
                    },
                    Exception = d,
                });
            }
        }
    }
}

/// <summary>
/// Chặn ngay các JWT còn hạn của tài khoản vừa bị Admin khoá (IsLocked = true) trước khi đi vào Authorization/Controllers.
/// </summary>
public class LockedUserMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var users = http.RequestServices.GetRequiredService<IUserRepository>();
            if (await users.IsLockedAsync(http.User.GetUserId(), http.RequestAborted))
            {
                http.Response.StatusCode = StatusCodes.Status403Forbidden;
                var problemDetails = http.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "Tài khoản đã bị khoá",
                        Extensions = { ["code"] = "auth.locked" },
                    },
                });
                return;
            }
        }

        await next(http);
    }
}

/// <summary>
/// Chuyển exception thành ProblemDetails thống nhất (RFC 9457), phân biệt rõ lỗi client (4xx) và lỗi server (5xx):
///   DomainException       → 4xx, kèm "code" để client/test biết chính xác lý do
///   NotImplementedException → 501, thông báo chức năng chưa được triển khai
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
               || code.EndsWith(".not_active") || code.EndsWith("not_payable") || code.EndsWith(".order_expired")
               || code.EndsWith(".price_changed") || code.EndsWith(".already_effective")
               || code.EndsWith(".image_required") || code.EndsWith(".items_changed") => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    };
}
