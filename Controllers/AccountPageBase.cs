using System.Globalization;
using System.Security.Claims;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 账户相关控制器共用的当前用户读取、Claims 生成和登录票据刷新。
    /// 不是 Controller 本身，避免被 MVC 当作可路由控制器发现。
    /// </summary>
    public abstract class AccountPageBase(AppDbContext db) : Controller
    {
        protected const string DisplayNameClaim = "DisplayName";
        protected const string AvatarVersionClaim = "AvatarVersion";

        protected AppDbContext Db { get; } = db;

        protected int CurrentUserId => int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            CultureInfo.InvariantCulture);

        protected async Task<AppUser> LoadCurrentUserAsync(CancellationToken cancellationToken)
        {
            var user = await Db.Users
                .Include(item => item.Profile)
                .FirstAsync(item => item.Id == CurrentUserId, cancellationToken);

            if (user.Profile is null)
            {
                user.Profile = new UserProfile { UserId = user.Id, DisplayName = user.Account };
                await Db.SaveChangesAsync(cancellationToken);
            }

            return user;
        }

        protected async Task RefreshSignInAsync(AppUser user)
        {
            var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var properties = current.Properties ?? new AuthenticationProperties();
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                CreatePrincipal(user),
                properties);
        }

        protected static ClaimsPrincipal CreatePrincipal(AppUser user)
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
                new(ClaimTypes.Name, user.Account),
                new(ClaimTypes.Role, user.Role.ToString()),
                new(DisplayNameClaim, user.Profile?.DisplayName ?? user.Account),
                new(AvatarVersionClaim, (user.Profile?.AvatarUpdatedAt?.Ticks ?? 0).ToString(CultureInfo.InvariantCulture))
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            return new ClaimsPrincipal(identity);
        }
    }
}