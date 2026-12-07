using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 资料与头像：编辑昵称、学院、专业、年级和简介，上传头像并输出头像文件。
    /// 头像限制 1MB 的 JPEG/PNG/WebP，按文件头魔数校验后存 varbinary(max)；输出带 ETag 和缓存头。
    /// </summary>
    public class ProfileController(AppDbContext db) : AccountPageBase(db)
    {
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var user = await LoadCurrentUserAsync(cancellationToken);
            return View(ToViewModel(user));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(ProfileViewModel model, CancellationToken cancellationToken)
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
                    ModelState.AddModelError(nameof(model.Avatar), "头像需为 1MB 以内、能正常打开的 JPEG、PNG 或 WebP 图片");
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

            await Db.SaveChangesAsync(cancellationToken);
            await RefreshSignInAsync(user);

            TempData["ProfileSaved"] = "资料已保存";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Avatar(int id, CancellationToken cancellationToken)
        {
            var avatar = await Db.UserProfiles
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
                return BadRequest(new { ok = false, message = "头像需为 1MB 以内、能正常打开的 JPEG、PNG 或 WebP 图片" });
            }

            var user = await LoadCurrentUserAsync(cancellationToken);
            var profile = user.Profile!;
            var updatedAt = DateTime.UtcNow;

            profile.AvatarData = uploaded.Value.Data;
            profile.AvatarContentType = uploaded.Value.ContentType;
            profile.AvatarUpdatedAt = updatedAt;

            await Db.SaveChangesAsync(cancellationToken);
            await RefreshSignInAsync(user);

            var url = Url.Action(nameof(Avatar), new { id = user.Id, v = updatedAt.Ticks });
            return Json(new { ok = true, url });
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
    }
}