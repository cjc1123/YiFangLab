using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers
{
    /// <summary>
    /// 个人空间：资料卡、记录/笔记/收藏三项统计和最近五条实验记录，
    /// 以及记录、笔记、收藏三个独立列表页；数据全部按当前登录用户过滤。
    /// </summary>
    public class PersonalSpaceController(AppDbContext db) : AccountPageBase(db)
    {
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var user = await LoadCurrentUserAsync(cancellationToken);
            var profile = user.Profile!;

            var recordCount = await Db.ExperimentRecords.CountAsync(item => item.UserId == userId, cancellationToken);
            var noteCount = await Db.ExperimentNotes.CountAsync(item => item.AuthorId == userId, cancellationToken);
            var bookmarkCount = await Db.ExperimentBookmarks.CountAsync(item => item.UserId == userId, cancellationToken);

            var recent = await (from record in Db.ExperimentRecords.AsNoTracking()
                                join experiment in Db.Experiments.AsNoTracking()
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
        public async Task<IActionResult> Records(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from record in Db.ExperimentRecords.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
                                  on record.ExperimentId equals experiment.Id
                              where record.UserId == userId
                              orderby record.CreatedAt descending
                              select new { Record = record, experiment.Title })
                .Take(50)
                .ToListAsync(cancellationToken);

            var summaries = rows
                .Select(item => RecordSummaryFactory.Create(item.Record, item.Title))
                .ToList();

            return View(summaries);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Notes(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from note in Db.ExperimentNotes.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
                                  on note.ExperimentId equals experiment.Id
                              where note.AuthorId == userId && note.Status == ContentStatus.Visible
                              orderby note.UpdatedAt descending
                              select new
                              {
                                  note.Id,
                                  ExperimentTitle = experiment.Title,
                                  experiment.Type,
                                  NoteTitle = note.Title,
                                  note.Summary,
                                  note.UpdatedAt
                              })
                .Take(50)
                .ToListAsync(cancellationToken);

            var notes = rows
                .Select(item => new PersonalNoteItem(
                    item.Id,
                    item.ExperimentTitle,
                    item.NoteTitle,
                    item.Summary,
                    item.UpdatedAt,
                    ExperimentLinks.Resolve(Url, item.Type)))
                .ToList();

            return View(notes);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Bookmarks(CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;
            var rows = await (from bookmark in Db.ExperimentBookmarks.AsNoTracking()
                              join experiment in Db.Experiments.AsNoTracking()
                                  on bookmark.ExperimentId equals experiment.Id
                              where bookmark.UserId == userId
                              orderby bookmark.CreatedAt descending
                              select new
                              {
                                  experiment.Title,
                                  experiment.Type,
                                  bookmark.CreatedAt
                              })
                .ToListAsync(cancellationToken);

            var bookmarks = rows
                .Select(item => new PersonalBookmarkItem(
                    item.Title,
                    item.CreatedAt,
                    ExperimentLinks.Resolve(Url, item.Type)))
                .ToList();

            return View(bookmarks);
        }
    }
}