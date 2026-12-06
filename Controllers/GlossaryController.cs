using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 术语表：静态术语内容来自 GlossaryCatalog，卡片上的相关实验数与详情页的实验链接
/// 都从数据库里已发布的实验读取，保证标题和入口与实验页一致。
/// </summary>
public class GlossaryController(AppDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? category, CancellationToken cancellationToken)
    {
        var published = await db.Experiments.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published)
            .Select(item => new { item.Id, item.Title, item.Type })
            .ToListAsync(cancellationToken);

        var selected = GlossaryCatalog.Categories.FirstOrDefault(item =>
            string.Equals(item, category, StringComparison.Ordinal));

        var categories = GlossaryCatalog.Categories
            .Select(name => new GlossaryCategoryOption(
                name,
                GlossaryCatalog.Terms.Count(term => term.Category == name)))
            .ToList();

        var terms = GlossaryCatalog.Terms
            .Where(term => selected is null || term.Category == selected)
            .Select(term => new GlossaryCard(
                term,
                published.Count(experiment => term.RelatedTypes.Contains(experiment.Type))))
            .ToList();

        return View(new GlossaryIndexViewModel(selected, categories, terms, GlossaryCatalog.Terms.Count));
    }

    [HttpGet("~/Glossary/Details/{slug}")]
    public async Task<IActionResult> Details(string slug, CancellationToken cancellationToken)
    {
        var term = GlossaryCatalog.Find(slug);
        if (term is null)
        {
            return NotFound();
        }

        var types = term.RelatedTypes.ToArray();
        var related = await db.Experiments.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published && types.Contains(item.Type))
            .OrderBy(item => item.SortOrder)
            .Select(item => new { item.Title, item.Type })
            .ToListAsync(cancellationToken);

        var experiments = related
            .Select(item => new GlossaryRelatedExperiment(item.Title, ExperimentLinks.Resolve(Url, item.Type)))
            .ToList();

        return View(new GlossaryDetailsViewModel(term, experiments, GlossaryCatalog.Terms.Count));
    }

    /// <summary>随机挑一个术语并跳到详情页。</summary>
    [HttpGet]
    public IActionResult Random()
    {
        var term = GlossaryCatalog.Random();
        return RedirectToAction(nameof(Details), new { slug = term.Slug });
    }
}
