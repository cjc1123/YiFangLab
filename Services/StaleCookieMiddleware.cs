using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>
/// 数据库重置或账号被删除后，浏览器里可能还留着旧的登录 Cookie。
/// 这里在授权之前核对 Cookie 里的用户是否仍存在且启用；失效就清掉登录状态，
/// 让 [Authorize] 正常挑战到登录页，避免后续写库触发外键错误。
/// </summary>
public sealed class StaleCookieMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        var controller = context.GetRouteData().Values["controller"] as string;

        // 只检查 MVC 控制器请求；静态资源没有 controller 路由值，不必查库。
        // 跳过 Auth：登录/注册/注销要能在旧 Cookie 存在时正常完成。
        if (!string.IsNullOrEmpty(controller) &&
            !controller.Equals("Auth", StringComparison.OrdinalIgnoreCase) &&
            context.User.Identity?.IsAuthenticated == true)
        {
            var idText = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(idText, out var userId))
            {
                await SignOutAsync(context);
            }
            else
            {
                var status = await db.Users
                    .AsNoTracking()
                    .Where(item => item.Id == userId)
                    .Select(item => (AccountStatus?)item.Status)
                    .FirstOrDefaultAsync(context.RequestAborted);

                if (status != AccountStatus.Active)
                {
                    await SignOutAsync(context);
                }
            }
        }

        await next(context);
    }

    private static async Task SignOutAsync(HttpContext context)
    {
        await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        context.User = new ClaimsPrincipal(new ClaimsIdentity());
    }
}
