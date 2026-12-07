using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 学习笔记 CRUD：公开笔记列表、详情、新建、编辑和软删除。
/// 公开笔记所有人可读，私有笔记只有作者和管理员可见；正文按纯文本换行展示。
/// </summary>
public class NoteController(AppDbContext db) : Controller
{
    private int? CurrentUserId => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    [HttpGet]
    public async Task<IActionResult> Index(int? experimentId, CancellationToken cancellationToken)
    {
        var experiments = await LoadExperimentOptionsAsync(cancellationToken);

        // 查询串里的实验不存在或未发布时，退回"全部"。
        if (experimentId is int requested && experiments.All(item => item.Id != requested))
        {
            experimentId = null;
        }

        var publicNotes = db.ExperimentNotes.AsNoTracking()
            .Where(item => item.Visibility == NoteVisibility.Public && item.Status == ContentStatus.Visible);

        var counts = await publicNotes
            .GroupBy(item => item.ExperimentId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(item => item.Key, item => item.Count, cancellationToken);

        var query = publicNotes;
        if (experimentId is int filterId)
        {
            query = query.Where(item => item.ExperimentId == filterId);
        }

        var rows = await (from note in query
                          join experiment in db.Experiments.AsNoTracking()
                              on note.ExperimentId equals experiment.Id
                          join author in db.Users.AsNoTracking()
                              on note.AuthorId equals author.Id
                          join profile in db.UserProfiles.AsNoTracking()
                              on author.Id equals profile.UserId into profiles
                          from profile in profiles.DefaultIfEmpty()
                          orderby note.UpdatedAt descending
                          select new
                          {
                              note.Id,
                              note.Title,
                              note.Summary,
                              note.AuthorId,
                              note.UpdatedAt,
                              ExperimentTitle = experiment.Title,
                              AuthorName = profile != null ? profile.DisplayName : author.Account,
                              HasAvatar = profile != null && profile.AvatarUpdatedAt != null
                          })
            .ToListAsync(cancellationToken);

        var notes = rows
            .Select(item => new NoteListItem(
                item.Id,
                item.Title,
                item.Summary,
                item.ExperimentTitle,
                item.AuthorId,
                item.AuthorName,
                item.HasAvatar,
                item.UpdatedAt))
            .ToList();

        return View(new NoteIndexViewModel
        {
            ExperimentId = experimentId,
            Experiments = experiments,
            ExperimentCounts = counts,
            Notes = notes,
            IsAuthenticated = User.Identity?.IsAuthenticated == true
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var row = await (from note in db.ExperimentNotes.AsNoTracking()
                         join experiment in db.Experiments.AsNoTracking()
                             on note.ExperimentId equals experiment.Id
                         join author in db.Users.AsNoTracking()
                             on note.AuthorId equals author.Id
                         join profile in db.UserProfiles.AsNoTracking()
                             on author.Id equals profile.UserId into profiles
                         from profile in profiles.DefaultIfEmpty()
                         where note.Id == id
                         select new
                         {
                             Note = note,
                             ExperimentTitle = experiment.Title,
                             experiment.Type,
                             AuthorName = profile != null ? profile.DisplayName : author.Account,
                             HasAvatar = profile != null && profile.AvatarUpdatedAt != null
                         })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return NotFound();
        }

        var userId = CurrentUserId;
        var isAdmin = User.IsInRole("Admin");
        var isAuthor = userId == row.Note.AuthorId;

        // 隐藏的笔记只对管理员可见；私有笔记只对作者和管理员可见。
        if (row.Note.Status == ContentStatus.Hidden && !isAdmin)
        {
            return NotFound();
        }

        if (row.Note.Visibility == NoteVisibility.Private && !isAuthor && !isAdmin)
        {
            return NotFound();
        }

        var visible = row.Note.Status == ContentStatus.Visible;

        return View(new NoteDetailsViewModel(
            row.Note.Id,
            row.Note.Title,
            row.Note.Summary,
            row.Note.Body,
            row.ExperimentTitle,
            ExperimentLinks.Resolve(Url, row.Type),
            row.Note.AuthorId,
            row.AuthorName,
            row.HasAvatar,
            row.Note.Visibility,
            row.Note.Status,
            row.Note.CreatedAt,
            row.Note.UpdatedAt,
            CanEdit: visible && isAuthor,
            CanDelete: visible && (isAuthor || isAdmin)));
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Create(int? experimentId, CancellationToken cancellationToken)
    {
        var experiments = await LoadExperimentOptionsAsync(cancellationToken);
        var preselected = experimentId is int requested && experiments.Any(item => item.Id == requested)
            ? requested
            : experiments.FirstOrDefault()?.Id ?? 0;

        return View(new NoteFormViewModel
        {
            ExperimentId = preselected,
            Experiments = experiments,
            Visibility = NoteVisibility.Public
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(NoteFormViewModel input, CancellationToken cancellationToken)
    {
        await PrepareFormAsync(input, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var note = new ExperimentNote
        {
            ExperimentId = input.ExperimentId,
            AuthorId = CurrentUserId!.Value,
            Title = input.Title.Trim(),
            Summary = input.Summary.Trim(),
            Body = input.Body.Trim(),
            Visibility = input.Visibility,
            Status = ContentStatus.Visible,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.ExperimentNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        TempData["NoteFlash"] = "笔记已保存。";
        return RedirectToAction(nameof(Details), new { id = note.Id });
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var note = await db.ExperimentNotes
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (note is null || note.Status != ContentStatus.Visible || note.AuthorId != CurrentUserId)
        {
            return NotFound();
        }

        var experiments = await LoadExperimentOptionsAsync(cancellationToken);
        if (experiments.All(item => item.Id != note.ExperimentId))
        {
            // 笔记可能挂在已下线的实验上，补一个选项，避免编辑时悄悄换实验。
            var current = await db.Experiments.AsNoTracking()
                .Where(item => item.Id == note.ExperimentId)
                .Select(item => new NoteExperimentOption(item.Id, item.Title, item.Type))
                .FirstOrDefaultAsync(cancellationToken);

            if (current is not null)
            {
                experiments = experiments.Append(current).ToList();
            }
        }

        return View(new NoteFormViewModel
        {
            Id = note.Id,
            ExperimentId = note.ExperimentId,
            Title = note.Title,
            Summary = note.Summary,
            Body = note.Body,
            Visibility = note.Visibility,
            Experiments = experiments
        });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, NoteFormViewModel input, CancellationToken cancellationToken)
    {
        var note = await db.ExperimentNotes
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (note is null || note.Status != ContentStatus.Visible || note.AuthorId != CurrentUserId)
        {
            return NotFound();
        }

        input.Id = id;
        await PrepareFormAsync(input, cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        note.ExperimentId = input.ExperimentId;
        note.Title = input.Title.Trim();
        note.Summary = input.Summary.Trim();
        note.Body = input.Body.Trim();
        note.Visibility = input.Visibility;
        note.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        TempData["NoteFlash"] = "笔记已更新。";
        return RedirectToAction(nameof(Details), new { id = note.Id });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var note = await db.ExperimentNotes
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (note is null || note.Status == ContentStatus.Hidden)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole("Admin");
        if (note.AuthorId != CurrentUserId && !isAdmin)
        {
            return NotFound();
        }

        note.Status = ContentStatus.Hidden;
        note.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        TempData["NoteFlash"] = "笔记已删除。";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IReadOnlyList<NoteExperimentOption>> LoadExperimentOptionsAsync(CancellationToken cancellationToken)
    {
        return await db.Experiments
            .AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .OrderBy(item => item.SortOrder)
            .Select(item => new NoteExperimentOption(item.Id, item.Title, item.Type))
            .ToListAsync(cancellationToken);
    }

    private async Task PrepareFormAsync(NoteFormViewModel input, CancellationToken cancellationToken)
    {
        input.Experiments = await LoadExperimentOptionsAsync(cancellationToken);

        if (input.ExperimentId > 0 && input.Experiments.All(item => item.Id != input.ExperimentId))
        {
            ModelState.AddModelError(
                nameof(NoteFormViewModel.ExperimentId),
                "请选择一个已开放的实验");
        }
    }
}
