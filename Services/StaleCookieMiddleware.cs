using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Services;

/// <summary>
/// 数据库重置、账号被删除、被停用或被改角色后，浏览器里可能还留着旧的登录 Cookie。
/// 这里在授权之前核对 Cookie 里的用户是否仍存在、仍启用且角色与库里一致；
/// 不一致就清掉登录状态，让 [Authorize] 正常挑战到登录页。
/// 角色必须一起核对：改角色只写数据库，不会动对方浏览器里的 Cookie。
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
                var snapshot = await db.Users
                    .AsNoTracking()
                    .Where(item => item.Id == userId)
                    .Select(item => new { item.Status, item.Role })
                    .FirstOrDefaultAsync(context.RequestAborted);

                // 不比对角色的话，被降权的管理员在 Cookie 过期前（最长 7 天）仍能进所有后台页。
                var cookieRole = context.User.FindFirstValue(ClaimTypes.Role);
                if (snapshot is null ||
                    snapshot.Status != AccountStatus.Active ||
                    !string.Equals(cookieRole, snapshot.Role.ToString(), StringComparison.Ordinal))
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
