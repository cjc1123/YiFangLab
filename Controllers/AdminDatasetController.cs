using System.Globalization;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

namespace YiFangLab.Controllers;

/// <summary>
/// 后台数据集与导入：查看数据集、登记新的数据集元数据、上传 CSV 并留档导入批次。
/// 上传成功和失败都会写入 ImportBatches，并把这次操作记进审计日志。
/// </summary>
[Authorize(Roles = "Admin")]
public class AdminDatasetController(
    AppDbContext db,
    IWebHostEnvironment environment,
    DatasetRecordCounter recordCounter) : Controller
{
    /// <summary>上传上限 2 MB。前端 accept 只是提示，服务端仍按长度把关。</summary>
    private const long MaxUploadBytes = 2 * 1024 * 1024;

    private const int BatchPageSize = 20;
    private const string StoredPathWhenNotSaved = "未保存";

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var datasets = await db.Datasets
            .AsNoTracking()
            .OrderBy(dataset => dataset.Id)
            .Select(dataset => new AdminDatasetRow(
                dataset.Id,
                dataset.Name,
                dataset.Version,
                dataset.Category,
                dataset.FilePath,
                dataset.RecordCount,
                dataset.Status,
                dataset.CreatedAt,
                dataset.ImportBatches.Count))
            .ToListAsync(cancellationToken);

        var datasetOptions = datasets
            .Select(dataset => new DatasetOption(dataset.Id, dataset.Name))
            .ToList();

        var recentBatches = await LoadBatchRowsAsync(null, null, 0, 6, cancellationToken);

        var passed = await db.ImportBatches
            .AsNoTracking()
            .CountAsync(batch => batch.Status == ImportStatus.Passed, cancellationToken);
        var failed = await db.ImportBatches
            .AsNoTracking()
            .CountAsync(batch => batch.Status == ImportStatus.Failed, cancellationToken);

        var model = new AdminDatasetIndexViewModel(
            datasets,
            recentBatches,
            datasetOptions,
            new DatasetUploadInput { DatasetId = datasetOptions.FirstOrDefault()?.Id },
            datasets.Count(dataset => dataset.Status == PublishStatus.Published),
            passed,
            failed);

        return View(model);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new DatasetCreateInput());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DatasetCreateInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var name = input.Name.Trim();
        var version = input.Version.Trim();
        var filePath = input.FilePath.Trim();

        // 下载接口会按 FilePath 回传文件内容，所以登记时只接受站点内 Data/Labs 下的 .json 相对路径。
        if (!DatasetPathGuard.IsAllowed(filePath, environment.ContentRootPath))
        {
            ModelState.AddModelError(
                nameof(input.FilePath),
                $"文件路径必须是 {DatasetPathGuard.AllowedFolder} 目录下的 .json 相对路径，例如 {LinearFitDatasetReader.DefaultPath}。");
            return View(input);
        }

        // Name + Version 在数据库上有唯一索引（Data/AppDbContext.cs:73），先查一次给出中文提示。
        var exists = await db.Datasets
            .AsNoTracking()
            .AnyAsync(dataset => dataset.Name == name && dataset.Version == version, cancellationToken);
        if (exists)
        {
            ModelState.AddModelError(nameof(input.Name), "同名同版本的数据集已经存在，请换一个版本号。");
            return View(input);
        }

        var dataset = new Dataset
        {
            Name = name,
            Version = version,
            FilePath = filePath,
            Category = input.Category,
            FieldDescription = string.IsNullOrWhiteSpace(input.FieldDescription)
                ? null
                : input.FieldDescription.Trim(),
            Status = input.Status,
            // 记录数按数据文件里的样本条数算；文件读不出来时先记 0，等上传通过后再回填。
            RecordCount = recordCounter.TryCount(filePath) ?? 0,
            CreatedById = CurrentActorId,
            CreatedAt = DateTime.UtcNow
        };

        db.Datasets.Add(dataset);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (DbConflict.IsUniqueViolation(exception))
        {
            // 并发下另一个请求抢先写入了同名同版本：上面的预查拦不住，这里补中文提示，不 500。
            db.ChangeTracker.Clear();
            ModelState.AddModelError(nameof(input.Name), "同名同版本的数据集已经存在，请换一个版本号。");
            return View(input);
        }

        await AuditLogService.WriteAsync(
            db,
            CurrentActorId,
            "新建数据集",
            "Dataset",
            dataset.Id,
            $"新增数据集「{dataset.Name}」版本 {dataset.Version}，状态 {StatusLabel(dataset.Status)}。",
            cancellationToken);

        TempData["AdminDatasetFlash"] = $"数据集「{dataset.Name}」已创建。";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(
        [Bind(Prefix = "Upload")] DatasetUploadInput? input,
        CancellationToken cancellationToken)
    {
        var actorId = CurrentActorId;

        // 页面表单用 Upload.DatasetId / Upload.File；这里同时兼容直接以 datasetId / file 命名的请求。
        var form = Request.HasFormContentType ? Request.Form : null;

        var datasetId = input?.DatasetId;
        if (datasetId is null &&
            int.TryParse(form?["datasetId"].ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var formDatasetId))
        {
            datasetId = formDatasetId;
        }

        var file = input?.File;
        if (file is null && form is not null)
        {
            file = form.Files["file"];
            if (file is null && form.Files.Count > 0)
            {
                file = form.Files[0];
            }
        }

        if (datasetId is not { } selectedDatasetId)
        {
            await AuditLogService.WriteAsync(
                db,
                actorId,
                "上传数据集失败",
                "Dataset",
                null,
                "上传请求没有指定数据集，未生成导入批次。",
                cancellationToken);

            TempData["AdminDatasetError"] = "请先选择一个数据集，再选择要上传的 CSV 文件。";
            return RedirectToAction(nameof(Index));
        }

        var dataset = await db.Datasets
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == selectedDatasetId, cancellationToken);
        if (dataset is null)
        {
            await AuditLogService.WriteAsync(
                db,
                actorId,
                "上传数据集失败",
                "Dataset",
                selectedDatasetId,
                $"上传请求指向的数据集 {selectedDatasetId} 不存在，未生成导入批次。",
                cancellationToken);

            TempData["AdminDatasetError"] = "选择的数据集不存在，请刷新页面后重试。";
            return RedirectToAction(nameof(Index));
        }

        var fileName = ResolveFileName(file);
        var fileSize = file?.Length ?? 0;

        string? failureReason = null;
        byte[]? content = null;
        var rowCount = 0;

        if (file is null || file.Length == 0)
        {
            failureReason = "没有选择文件，或文件是空的。";
        }
        else if (file.Length > MaxUploadBytes)
        {
            failureReason = string.Create(
                CultureInfo.InvariantCulture,
                $"文件大小 {FormatSize(file.Length)}，超过 2 MB 上限。");
        }
        else if (!string.Equals(Path.GetExtension(fileName), ".csv", StringComparison.OrdinalIgnoreCase))
        {
            var extension = Path.GetExtension(fileName);
            failureReason = string.IsNullOrEmpty(extension)
                ? "只接受 .csv 文件，这个文件没有扩展名。"
                : $"只接受 .csv 文件，当前文件是 {extension}。";
        }
        else
        {
            try
            {
                await using var stream = file.OpenReadStream();
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer, cancellationToken);
                content = buffer.ToArray();

                using var reader = new StreamReader(
                    new MemoryStream(content),
                    Encoding.UTF8,
                    detectEncodingFromByteOrderMarks: true);
                var text = (await reader.ReadToEndAsync(cancellationToken))
                    .Replace("\r\n", "\n")
                    .Replace('\r', '\n');
                var lines = text.Split('\n');

                if (!HasRequiredHeader(lines[0]))
                {
                    failureReason = "第一行表头里没有找到「药材」或「entryId」列，无法确认数据内容。";
                }
                else
                {
                    rowCount = lines
                        .Skip(1)
                        .Count(line => !string.IsNullOrWhiteSpace(line));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                failureReason = "读取上传文件时出错，请重新上传。";
            }
        }

        var storedPath = StoredPathWhenNotSaved;

        if (failureReason is null && content is not null)
        {
            try
            {
                var directory = Path.Combine(environment.ContentRootPath, "App_Data", "imports");
                Directory.CreateDirectory(directory);
                var storedName = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.csv");
                await System.IO.File.WriteAllBytesAsync(
                    Path.Combine(directory, storedName),
                    content,
                    cancellationToken);
                storedPath = $"App_Data/imports/{storedName}";
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                failureReason = "文件通过了校验，但保存到服务器时出错，请稍后重试。";
            }
        }

        var passed = failureReason is null;

        var batch = new ImportBatch
        {
            DatasetId = dataset.Id,
            OriginalFileName = Truncate(fileName, 260),
            StoredPath = Truncate(storedPath, 400),
            FileSize = fileSize,
            UploadedById = actorId,
            ImportedAt = DateTime.UtcNow,
            Status = passed ? ImportStatus.Passed : ImportStatus.Failed,
            RowCount = passed ? rowCount : 0,
            FailureReason = failureReason is null ? null : Truncate(failureReason, 500)
        };

        db.ImportBatches.Add(batch);
        await db.SaveChangesAsync(cancellationToken);

        if (passed)
        {
            // 上传只做校验与留档，不改数据文件；这里把记录数回填成数据文件里的样本条数，
            // 免得前台一直显示登记时留下的 0。
            var tracked = await db.Datasets
                .FirstOrDefaultAsync(item => item.Id == dataset.Id, cancellationToken);
            if (tracked is not null && recordCounter.TryCount(tracked.FilePath) is int recordCount)
            {
                tracked.RecordCount = recordCount;
                await db.SaveChangesAsync(cancellationToken);
            }

            await AuditLogService.WriteAsync(
                db,
                actorId,
                "上传数据集",
                "ImportBatch",
                batch.Id,
                $"向数据集「{dataset.Name}」上传 {batch.OriginalFileName}，识别 {rowCount} 行数据，校验通过。",
                cancellationToken);

            TempData["AdminDatasetFlash"] =
                $"「{batch.OriginalFileName}」已导入，共识别 {rowCount} 行数据。";
        }
        else
        {
            await AuditLogService.WriteAsync(
                db,
                actorId,
                "上传数据集失败",
                "ImportBatch",
                batch.Id,
                $"向数据集「{dataset.Name}」上传 {batch.OriginalFileName} 未通过：{failureReason}",
                cancellationToken);

            TempData["AdminDatasetError"] =
                $"「{batch.OriginalFileName}」没有导入：{failureReason}";
        }

        return RedirectToAction(nameof(Batches));
    }

    [HttpGet]
    public async Task<IActionResult> Batches(
        int? datasetId,
        ImportStatus? status,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        var query = db.ImportBatches.AsNoTracking();
        if (datasetId is not null)
        {
            query = query.Where(batch => batch.DatasetId == datasetId);
        }

        if (status is not null)
        {
            query = query.Where(batch => batch.Status == status);
        }

        var total = await query.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)BatchPageSize));
        var currentPage = Math.Clamp(page, 1, pageCount);

        var batches = await LoadBatchRowsAsync(
            datasetId,
            status,
            (currentPage - 1) * BatchPageSize,
            BatchPageSize,
            cancellationToken);

        var datasetOptions = await db.Datasets
            .AsNoTracking()
            .OrderBy(dataset => dataset.Id)
            .Select(dataset => new DatasetOption(dataset.Id, dataset.Name))
            .ToListAsync(cancellationToken);

        return View(new AdminBatchListViewModel(
            batches,
            datasetOptions,
            datasetId,
            status,
            total,
            currentPage,
            pageCount,
            BatchPageSize));
    }

    [HttpGet]
    public async Task<IActionResult> Batch(int id, CancellationToken cancellationToken)
    {
        var batch = await db.ImportBatches
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (batch is null)
        {
            return NotFound();
        }

        var datasetName = await db.Datasets
            .AsNoTracking()
            .Where(dataset => dataset.Id == batch.DatasetId)
            .Select(dataset => dataset.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? "已删除的数据集";

        var uploader = await LoadActorNameAsync(batch.UploadedById, cancellationToken);

        return View(new AdminBatchDetailsViewModel(
            batch.Id,
            batch.DatasetId,
            datasetName,
            batch.OriginalFileName,
            batch.StoredPath,
            FormatSize(batch.FileSize),
            batch.RowCount,
            batch.Status,
            batch.FailureReason,
            uploader,
            batch.ImportedAt));
    }

    private int? CurrentActorId
    {
        get
        {
            var value = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
                ? id
                : null;
        }
    }

    private async Task<List<AdminImportBatchRow>> LoadBatchRowsAsync(
        int? datasetId,
        ImportStatus? status,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var query = db.ImportBatches.AsNoTracking();
        if (datasetId is not null)
        {
            query = query.Where(batch => batch.DatasetId == datasetId);
        }

        if (status is not null)
        {
            query = query.Where(batch => batch.Status == status);
        }

        var batches = await query
            .OrderByDescending(batch => batch.ImportedAt)
            .ThenByDescending(batch => batch.Id)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        var datasetIds = batches.Select(batch => batch.DatasetId).Distinct().ToList();
        var datasetNames = await db.Datasets
            .AsNoTracking()
            .Where(dataset => datasetIds.Contains(dataset.Id))
            .Select(dataset => new { dataset.Id, dataset.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);

        var uploaderIds = batches
            .Where(batch => batch.UploadedById.HasValue)
            .Select(batch => batch.UploadedById!.Value)
            .Distinct()
            .ToList();
        var uploaderNames = await db.UserProfiles
            .AsNoTracking()
            .Where(profile => uploaderIds.Contains(profile.UserId))
            .Select(profile => new { profile.UserId, profile.DisplayName })
            .ToDictionaryAsync(item => item.UserId, item => item.DisplayName, cancellationToken);

        return batches
            .Select(batch => new AdminImportBatchRow(
                batch.Id,
                batch.DatasetId,
                datasetNames.GetValueOrDefault(batch.DatasetId, "已删除的数据集"),
                batch.OriginalFileName,
                batch.FileSize,
                FormatSize(batch.FileSize),
                batch.RowCount,
                batch.Status,
                batch.FailureReason,
                Summarize(batch.FailureReason, 40),
                batch.StoredPath,
                batch.ImportedAt,
                uploaderNames.GetValueOrDefault(batch.UploadedById ?? 0, "系统")))
            .ToList();
    }

    private async Task<string> LoadActorNameAsync(int? actorId, CancellationToken cancellationToken)
    {
        if (actorId is not { } id)
        {
            return "系统";
        }

        var displayName = await db.UserProfiles
            .AsNoTracking()
            .Where(profile => profile.UserId == id)
            .Select(profile => profile.DisplayName)
            .FirstOrDefaultAsync(cancellationToken);
        if (displayName is not null)
        {
            return displayName;
        }

        var account = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == id)
            .Select(user => user.Account)
            .FirstOrDefaultAsync(cancellationToken);

        return account ?? "已删除账号";
    }

    private static string ResolveFileName(IFormFile? file)
    {
        if (file is null || string.IsNullOrWhiteSpace(file.FileName))
        {
            return "未选择文件";
        }

        var name = Path.GetFileName(file.FileName).Trim();
        return string.IsNullOrEmpty(name) ? "未命名.csv" : name;
    }

    /// <summary>第一行表头里至少要有一列是「药材」或「entryId」。</summary>
    private static bool HasRequiredHeader(string? headerLine)
    {
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            return false;
        }

        var columns = headerLine.TrimStart('\uFEFF').Split(',');
        return columns.Any(column =>
        {
            var name = column.Trim().Trim('"').Trim();
            return name.Contains("药材", StringComparison.Ordinal) ||
                   name.Contains("entryId", StringComparison.OrdinalIgnoreCase);
        });
    }

    private static string FormatSize(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        if (bytes < 1024 * 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0.0} KB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{bytes / (1024.0 * 1024):0.0} MB");
    }

    private static string Summarize(string? text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "—";
        }

        var flat = text.ReplaceLineEndings(" ").Trim();
        return flat.Length <= maxLength ? flat : flat[..maxLength] + "…";
    }

    private static string StatusLabel(PublishStatus status) =>
        status == PublishStatus.Published ? "已发布" : "草稿";

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
