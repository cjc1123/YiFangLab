using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 全站搜索：分组结果、输入时的标题建议，以及供 Ajax 局部刷新的结果 partial。
/// 数据库查询一律用 EF.Functions.Like 加参数化模式，避免把用户输入拼进 SQL。
/// </summary>
public class SearchController(AppDbContext db) : Controller
{
    private const int MaxQueryLength = 50;
    private const int GroupHitLimit = 20;
    private const int SuggestLimit = 5;

    private static readonly (ExperimentType Type, string Label)[] ExperimentTypeLabels =
    [
        (ExperimentType.LinearFit, "线性拟合"),
        (ExperimentType.TrainTestSplit, "训练集与测试集"),
        (ExperimentType.DecisionTreeSingleFeature, "单特征决策树"),
        (ExperimentType.DecisionTreeTwoFeatures, "双特征决策树")
    ];

    [HttpGet]
    public async Task<IActionResult> Index(string? q, CancellationToken cancellationToken)
    {
        var query = NormalizeQuery(q);
        var model = query.Length == 0
            ? EmptyModel()
            : await BuildResultsAsync(query, cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Results(string? q, CancellationToken cancellationToken)
    {
        var query = NormalizeQuery(q);
        var model = query.Length == 0
            ? EmptyModel()
            : await BuildResultsAsync(query, cancellationToken);
        return PartialView("_Results", model);
    }

    /// <summary>输入框下方的标题建议，最多 5 条，在各内容类型之间轮流取。</summary>
    [HttpGet]
    public async Task<IActionResult> Suggest(string? q, CancellationToken cancellationToken)
    {
        var query = NormalizeQuery(q);
        if (query.Length == 0)
        {
            return Json(new { ok = true, items = Array.Empty<object>() });
        }

        var pattern = LikePattern(query);
        var buckets = new List<IReadOnlyList<SearchSuggestion>>();

        var experiments = await db.Experiments.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published
                && (EF.Functions.Like(item.Title, pattern) || EF.Functions.Like(item.Summary ?? "", pattern)))
            .OrderBy(item => item.SortOrder)
            .Take(SuggestLimit)
            .Select(item => new { item.Title, item.Type })
            .ToListAsync(cancellationToken);

        buckets.Add(experiments
            .Select(item => new SearchSuggestion(item.Title, ExperimentLinks.Resolve(Url, item.Type), "实验"))
            .ToList());

        var datasets = await db.Datasets.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published && EF.Functions.Like(item.Name, pattern))
            .OrderBy(item => item.Id)
            .Take(SuggestLimit)
            .Select(item => new { item.Id, item.Name })
            .ToListAsync(cancellationToken);

        buckets.Add(datasets
            .Select(item => new SearchSuggestion(
                item.Name,
                Url.Action("Details", "Dataset", new { id = item.Id }) ?? $"/Dataset/Details/{item.Id}",
                "数据集"))
            .ToList());

        var notes = await db.ExperimentNotes.AsNoTracking()
            .Where(item => item.Visibility == NoteVisibility.Public
                && item.Status == ContentStatus.Visible
                && EF.Functions.Like(item.Title, pattern))
            .OrderByDescending(item => item.UpdatedAt)
            .Take(SuggestLimit)
            .Select(item => new { item.Id, item.Title })
            .ToListAsync(cancellationToken);

        buckets.Add(notes
            .Select(item => new SearchSuggestion(
                item.Title,
                Url.Action("Details", "Note", new { id = item.Id }) ?? $"/Note/Details/{item.Id}",
                "笔记"))
            .ToList());

        var terms = GlossaryCatalog.Terms
            .Where(term => ContainsQuery(term.Term, query)
                || ContainsQuery(term.English, query)
                || ContainsQuery(term.Summary, query))
            .Take(SuggestLimit)
            .Select(term => new SearchSuggestion(
                term.Term,
                Url.Action("Details", "Glossary", new { slug = term.Slug }) ?? $"/Glossary/Details/{term.Slug}",
                "术语"))
            .ToList();

        buckets.Add(terms);

        var items = new List<SearchSuggestion>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var round = 0; items.Count < SuggestLimit; round++)
        {
            var added = false;
            foreach (var bucket in buckets)
            {
                if (round >= bucket.Count || items.Count >= SuggestLimit)
                {
                    continue;
                }

                var candidate = bucket[round];
                if (seen.Add(candidate.Title))
                {
                    items.Add(candidate);
                }

                added = true;
            }

            if (!added)
            {
                break;
            }
        }

        return Json(new { ok = true, items });
    }

    private async Task<SearchPageViewModel> BuildResultsAsync(string query, CancellationToken cancellationToken)
    {
        var pattern = LikePattern(query);
        var matchedTypes = MatchExperimentTypes(query);
        var groups = new List<SearchGroup>();

        var experimentQuery = db.Experiments.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published
                && (EF.Functions.Like(item.Title, pattern)
                    || EF.Functions.Like(item.Summary ?? "", pattern)
                    || matchedTypes.Contains(item.Type)));

        var experimentTotal = await experimentQuery.CountAsync(cancellationToken);
        if (experimentTotal > 0)
        {
            var rows = await experimentQuery
                .OrderBy(item => item.SortOrder)
                .Take(GroupHitLimit)
                .Select(item => new { item.Title, item.Summary, item.Type })
                .ToListAsync(cancellationToken);

            var hits = rows.Select(row =>
            {
                var summary = row.Summary ?? "进入实验页面，拖动参数看看指标怎么变化。";
                return new SearchHit(
                    row.Title,
                    summary,
                    ExperimentLinks.Resolve(Url, row.Type),
                    "实验",
                    null,
                    SearchHighlighter.Split(row.Title, query),
                    SearchHighlighter.Split(summary, query));
            }).ToList();

            groups.Add(new SearchGroup("experiments", "实验", "四个可以动手操作的实验页面。", experimentTotal, hits));
        }

        var datasetQuery = db.Datasets.AsNoTracking()
            .Where(item => item.Status == PublishStatus.Published
                && (EF.Functions.Like(item.Name, pattern)
                    || EF.Functions.Like(item.FieldDescription ?? "", pattern)));

        var datasetTotal = await datasetQuery.CountAsync(cancellationToken);
        if (datasetTotal > 0)
        {
            var rows = await datasetQuery
                .OrderBy(item => item.Id)
                .Take(GroupHitLimit)
                .Select(item => new { item.Id, item.Name, item.Version, item.FieldDescription, item.RecordCount })
                .ToListAsync(cancellationToken);

            var hits = rows.Select(row =>
            {
                var description = row.FieldDescription ?? "数据集页面列出了字段说明和来源。";
                return new SearchHit(
                    row.Name,
                    description,
                    Url.Action("Details", "Dataset", new { id = row.Id }) ?? $"/Dataset/Details/{row.Id}",
                    $"版本 {row.Version} · {row.RecordCount} 条记录",
                    null,
                    SearchHighlighter.Split(row.Name, query),
                    SearchHighlighter.Split(description, query));
            }).ToList();

            groups.Add(new SearchGroup("datasets", "数据集", "实验使用的数据文件和字段说明。", datasetTotal, hits));
        }

        var noteQuery = from note in db.ExperimentNotes.AsNoTracking()
                        join experiment in db.Experiments.AsNoTracking()
                            on note.ExperimentId equals experiment.Id
                        join author in db.Users.AsNoTracking()
                            on note.AuthorId equals author.Id
                        join profile in db.UserProfiles.AsNoTracking()
                            on author.Id equals profile.UserId into profiles
                        from profile in profiles.DefaultIfEmpty()
                        where note.Visibility == NoteVisibility.Public
                            && note.Status == ContentStatus.Visible
                            && (EF.Functions.Like(note.Title, pattern)
                                || EF.Functions.Like(note.Summary, pattern)
                                || EF.Functions.Like(note.Body, pattern)
                                || matchedTypes.Contains(experiment.Type))
                        select new
                        {
                            note.Id,
                            note.Title,
                            note.Summary,
                            note.Body,
                            note.UpdatedAt,
                            ExperimentTitle = experiment.Title,
                            AuthorName = profile != null ? profile.DisplayName : author.Account
                        };

        var noteTotal = await noteQuery.CountAsync(cancellationToken);
        if (noteTotal > 0)
        {
            var rows = await noteQuery
                .OrderByDescending(item => item.UpdatedAt)
                .Take(GroupHitLimit)
                .ToListAsync(cancellationToken);

            var hits = rows.Select(row =>
            {
                var summary = row.Summary ?? "";
                var body = row.Body ?? "";
                var snippet = ContainsQuery(summary, query)
                    ? SearchHighlighter.Excerpt(summary, query, 110)
                    : SearchHighlighter.Excerpt(body, query, 110);
                if (string.IsNullOrWhiteSpace(snippet))
                {
                    snippet = "打开笔记看看正文。";
                }

                return new SearchHit(
                    row.Title,
                    snippet,
                    Url.Action("Details", "Note", new { id = row.Id }) ?? $"/Note/Details/{row.Id}",
                    $"{row.AuthorName} · {row.ExperimentTitle}",
                    row.UpdatedAt,
                    SearchHighlighter.Split(row.Title, query),
                    SearchHighlighter.Split(snippet, query));
            }).ToList();

            groups.Add(new SearchGroup("notes", "公开笔记", "同学们公开的学习笔记。", noteTotal, hits));
        }

        var commentQuery = from comment in db.ExperimentComments.AsNoTracking()
                           join experiment in db.Experiments.AsNoTracking()
                               on comment.ExperimentId equals experiment.Id
                           join author in db.Users.AsNoTracking()
                               on comment.AuthorId equals author.Id
                           join profile in db.UserProfiles.AsNoTracking()
                               on author.Id equals profile.UserId into profiles
                           from profile in profiles.DefaultIfEmpty()
                           where comment.Status == ContentStatus.Visible
                               && EF.Functions.Like(comment.Body, pattern)
                           select new
                           {
                               comment.Id,
                               comment.Body,
                               comment.CreatedAt,
                               comment.ExperimentId,
                               ExperimentTitle = experiment.Title,
                               AuthorName = profile != null ? profile.DisplayName : author.Account
                           };

        var commentTotal = await commentQuery.CountAsync(cancellationToken);
        if (commentTotal > 0)
        {
            var rows = await commentQuery
                .OrderByDescending(item => item.CreatedAt)
                .Take(GroupHitLimit)
                .ToListAsync(cancellationToken);

            var hits = rows.Select(row =>
            {
                var body = row.Body ?? "";
                var snippet = SearchHighlighter.Excerpt(body, query, 110);
                if (string.IsNullOrWhiteSpace(snippet))
                {
                    snippet = "打开讨论串看看上下文。";
                }

                var threadUrl = Url.Action("Experiment", "Discussion", new { id = row.ExperimentId })
                    ?? $"/Discussion/Experiment/{row.ExperimentId}";

                return new SearchHit(
                    $"{row.ExperimentTitle}的讨论",
                    snippet,
                    $"{threadUrl}#comment-{row.Id}",
                    $"{row.AuthorName} · 讨论",
                    row.CreatedAt,
                    SearchHighlighter.Split(row.ExperimentTitle, query),
                    SearchHighlighter.Split(snippet, query));
            }).ToList();

            groups.Add(new SearchGroup("comments", "讨论", "讨论区里与关键词有关的发言。", commentTotal, hits));
        }

        var terms = GlossaryCatalog.Terms
            .Where(term => ContainsQuery(term.Term, query)
                || ContainsQuery(term.English, query)
                || ContainsQuery(term.Summary, query))
            .ToList();

        if (terms.Count > 0)
        {
            var hits = terms.Select(term => new SearchHit(
                term.Term,
                term.Summary,
                Url.Action("Details", "Glossary", new { slug = term.Slug }) ?? $"/Glossary/Details/{term.Slug}",
                $"术语 · {term.English}",
                null,
                SearchHighlighter.Split(term.Term, query),
                SearchHighlighter.Split(term.Summary, query))).ToList();

            groups.Add(new SearchGroup("glossary", "术语", "实验里用到的概念和指标。", terms.Count, hits));
        }

        return new SearchPageViewModel(
            query,
            true,
            groups.Sum(group => group.Total),
            groups);
    }

    private static SearchPageViewModel EmptyModel() =>
        new(string.Empty, false, 0, []);

    private static string NormalizeQuery(string? value)
    {
        var query = (value ?? string.Empty).Trim();
        return query.Length <= MaxQueryLength ? query : query[..MaxQueryLength];
    }

    private static string LikePattern(string query) => $"%{EscapeLike(query)}%";

    /// <summary>SQL Server 的 LIKE 里 %、_、[ 是通配符，用户输入按字面匹配。</summary>
    private static string EscapeLike(string value) => value
        .Replace("[", "[[]", StringComparison.Ordinal)
        .Replace("%", "[%]", StringComparison.Ordinal)
        .Replace("_", "[_]", StringComparison.Ordinal);

    private static bool ContainsQuery(string? text, string query) =>
        !string.IsNullOrEmpty(text) && text.Contains(query, StringComparison.CurrentCultureIgnoreCase);

    private static List<ExperimentType> MatchExperimentTypes(string query) =>
        ExperimentTypeLabels
            .Where(item => item.Label.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            .Select(item => item.Type)
            .Distinct()
            .ToList();
}
