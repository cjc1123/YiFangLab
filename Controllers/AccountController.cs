using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    public class AccountController(
        AppDbContext db,
        IPasswordHasher<AppUser> passwordHasher) : Controller
    {
        private const string DisplayNameClaim = "DisplayName";
        private const string AvatarVersionClaim = "AvatarVersion";

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction(nameof(Index));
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
            var user = await db.Users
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
                await db.SaveChangesAsync(cancellationToken);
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
                return RedirectToAction(nameof(Index));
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
            if (await db.Users.AnyAsync(item => item.Account == account, cancellationToken))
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
            db.Users.Add(user);

            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.Entry(user).State = EntityState.Detached;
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

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var user = await LoadCurrentUserAsync(cancellationToken);
            var profile = user.Profile!;

            var recordCount = await db.ExperimentRecords.CountAsync(item => item.UserId == userId, cancellationToken);
            var noteCount = await db.ExperimentNotes.CountAsync(item => item.AuthorId == userId, cancellationToken);
            var bookmarkCount = await db.ExperimentBookmarks.CountAsync(item => item.UserId == userId, cancellationToken);

            var recent = await (from record in db.ExperimentRecords.AsNoTracking()
                                join experiment in db.Experiments.AsNoTracking()
                                    on record.ExperimentId equals experiment.Id
                                where record.UserId == userId
                                orderby record.CreatedAt descending
                                select new { Record = record, experiment.Title })
                .Take(5)
                .ToListAsync(cancellationToken);

            var summaries = recent
                .Select(item => RecordSummaryFactory.Create(item.Record, item.Title))
                .ToList();

            return View(new PersonalSpaceViewModel(
                user,
                profile,
                recordCount,
                noteCount,
                bookmarkCount,
                summaries));
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profile(CancellationToken cancellationToken)
        {
            var user = await LoadCurrentUserAsync(cancellationToken);
            return View(ToViewModel(user));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model, CancellationToken cancellationToken)
        {
            var user = await LoadCurrentUserAsync(cancellationToken);
            var profile = user.Profile!;

            model.UserId = user.Id;
            model.Account = user.Account;
            model.CreatedAt = user.CreatedAt;
            model.HasAvatar = profile.AvatarData is { Length: > 0 };
            model.AvatarUpdatedAt = profile.AvatarUpdatedAt;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (model.Avatar is { Length: > 0 })
            {
                var uploaded = await AvatarUpload.TryReadAsync(model.Avatar, cancellationToken);
                if (uploaded is null)
                {
                    ModelState.AddModelError(nameof(model.Avatar), "头像需为 1MB 以内的 JPEG、PNG 或 WebP 图片");
                    return View(model);
                }

                profile.AvatarData = uploaded.Value.Data;
                profile.AvatarContentType = uploaded.Value.ContentType;
                profile.AvatarUpdatedAt = DateTime.UtcNow;
            }

            profile.DisplayName = model.DisplayName.Trim();
            profile.College = Clean(model.College);
            profile.Major = Clean(model.Major);
            profile.Grade = Clean(model.Grade);
            profile.Bio = Clean(model.Bio);

            await db.SaveChangesAsync(cancellationToken);
            await RefreshSignInAsync(user);

            TempData["ProfileSaved"] = "资料已保存";
            return RedirectToAction(nameof(Profile));
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Avatar(int id, CancellationToken cancellationToken)
        {
            var avatar = await db.UserProfiles
                .AsNoTracking()
                .Where(item => item.UserId == id)
                .Select(item => new { item.AvatarData, item.AvatarContentType, item.AvatarUpdatedAt })
                .FirstOrDefaultAsync(cancellationToken);

            if (avatar?.AvatarData is not { Length: > 0 } data || avatar.AvatarUpdatedAt is null)
            {
                return NotFound();
            }

            var lastModified = avatar.AvatarUpdatedAt.Value;
            var tag = $"\"{lastModified.Ticks}\"";
            if (Request.Headers.IfNoneMatch == tag)
            {
                return StatusCode(StatusCodes.Status304NotModified);
            }

            Response.Headers.ETag = tag;
            Response.Headers.CacheControl = "private,max-age=300";
            Response.Headers.LastModified = lastModified.ToString("R", CultureInfo.InvariantCulture);
            return File(data, avatar.AvatarContentType ?? "application/octet-stream");
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Avatar(IFormFile? file, CancellationToken cancellationToken)
        {
            if (file is null || file.Length == 0)
            {
                return BadRequest(new { ok = false, message = "请选择头像文件" });
            }

            var uploaded = await AvatarUpload.TryReadAsync(file, cancellationToken);
            if (uploaded is null)
            {
                return BadRequest(new { ok = false, message = "头像需为 1MB 以内的 JPEG、PNG 或 WebP 图片" });
            }

            var user = await LoadCurrentUserAsync(cancellationToken);
            var profile = user.Profile!;
            var updatedAt = DateTime.UtcNow;

            profile.AvatarData = uploaded.Value.Data;
            profile.AvatarContentType = uploaded.Value.ContentType;
            profile.AvatarUpdatedAt = updatedAt;

            await db.SaveChangesAsync(cancellationToken);
            await RefreshSignInAsync(user);

            var url = Url.Action(nameof(Avatar), new { id = user.Id, v = updatedAt.Ticks });
            return Json(new { ok = true, url });
        }

        private int CurrentUserId => int.Parse(
            User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            CultureInfo.InvariantCulture);

        private async Task<AppUser> LoadCurrentUserAsync(CancellationToken cancellationToken)
        {
            var user = await db.Users
                .Include(item => item.Profile)
                .FirstAsync(item => item.Id == CurrentUserId, cancellationToken);

            if (user.Profile is null)
            {
                user.Profile = new UserProfile { UserId = user.Id, DisplayName = user.Account };
                await db.SaveChangesAsync(cancellationToken);
            }

            return user;
        }

        private static ProfileViewModel ToViewModel(AppUser user)
        {
            var profile = user.Profile!;
            return new ProfileViewModel
            {
                UserId = user.Id,
                Account = user.Account,
                CreatedAt = user.CreatedAt,
                DisplayName = profile.DisplayName,
                College = profile.College,
                Major = profile.Major,
                Grade = profile.Grade,
                Bio = profile.Bio,
                HasAvatar = profile.AvatarData is { Length: > 0 },
                AvatarUpdatedAt = profile.AvatarUpdatedAt
            };
        }

        private static string? Clean(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();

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

        private async Task RefreshSignInAsync(AppUser user)
        {
            var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var properties = current.Properties ?? new AuthenticationProperties();
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                CreatePrincipal(user),
                properties);
        }

        private static ClaimsPrincipal CreatePrincipal(AppUser user)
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

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }
    }
}