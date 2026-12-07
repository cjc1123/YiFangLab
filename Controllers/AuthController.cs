using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 账户入口：登录、注册和注销。使用自建 Cookie 认证与 PasswordHasher 校验密码，
    /// 支持 returnUrl 回跳、重复账号提示和停用账号拦截；注册成功后自动登录。
    /// </summary>
    public class AuthController(
        AppDbContext db,
        IPasswordHasher<AppUser> passwordHasher) : AccountPageBase(db)
    {
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "PersonalSpace");
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var account = model.Account.Trim();
            var user = await Db.Users
                .Include(item => item.Profile)
                .FirstOrDefaultAsync(item => item.Account == account, cancellationToken);

            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "账号或密码不正确");
                return View(model);
            }

            var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, model.Password);
            if (verification == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "账号或密码不正确");
                return View(model);
            }

            if (user.Status == AccountStatus.Disabled)
            {
                ModelState.AddModelError(string.Empty, "该账号已被停用，请联系管理员");
                return View(model);
            }

            if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = passwordHasher.HashPassword(user, model.Password);
                await Db.SaveChangesAsync(cancellationToken);
            }

            await SignInAsync(user, model.RememberMe);
            return RedirectToLocal(model.ReturnUrl);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "PersonalSpace");
            }

            return View(new RegisterViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var account = model.Account.Trim();
            if (await Db.Users.AnyAsync(item => item.Account == account, cancellationToken))
            {
                ModelState.AddModelError(nameof(model.Account), "该账号已被注册");
                return View(model);
            }

            var user = new AppUser
            {
                Account = account,
                PasswordHash = "",
                Role = UserRole.Student,
                Status = AccountStatus.Active,
                Profile = new UserProfile { DisplayName = model.DisplayName.Trim() }
            };
            user.PasswordHash = passwordHasher.HashPassword(user, model.Password);
            Db.Users.Add(user);

            try
            {
                await Db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                Db.Entry(user).State = EntityState.Detached;
                ModelState.AddModelError(nameof(model.Account), "该账号已被注册");
                return View(model);
            }

            await SignInAsync(user, isPersistent: false);
            return RedirectToLocal(model.ReturnUrl);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        private async Task SignInAsync(AppUser user, bool isPersistent)
        {
            var properties = new AuthenticationProperties { IsPersistent = isPersistent };
            if (isPersistent)
            {
                properties.ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7);
            }

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                CreatePrincipal(user),
                properties);
        }

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Index", "PersonalSpace");
        }
    }
}