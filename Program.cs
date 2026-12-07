using System.Data.Common;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using YiFangLab.Data;
using YiFangLab.Models;
using YiFangLab.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddSingleton<LinearFitDatasetReader>();
builder.Services.AddSingleton<PungencyDatasetReader>();
builder.Services.AddSingleton<DatasetRecordCounter>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        // Fetch-based endpoints expect a status code, not a redirect to the login HTML.
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }

            context.Response.Redirect(context.RedirectUri);
            return Task.CompletedTask;
        };
        // 已登录但角色不足时返回 403，而不是把用户送回登录页（登录页会让人误以为掉线）。
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "text/plain; charset=utf-8";
            return context.Response.WriteAsync("当前账号没有访问该页面的权限。");
        };
    });
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();

var app = builder.Build();

// Reset scripts call this mode to rebuild the database without starting the web server.
if (args.Contains("--init-db", StringComparer.OrdinalIgnoreCase))
{
    using var initScope = app.Services.CreateScope();
    var initDb = initScope.ServiceProvider.GetRequiredService<AppDbContext>();
    await initDb.Database.MigrateAsync();
    await SeedData.InitializeAsync(initDb, app.Environment.ContentRootFileProvider);
    Console.WriteLine("数据库已初始化");
    return;
}

// 非开发环境不自动迁移：全新部署漏建库会让每个查询都抛 "Invalid object name"，整站 500。
// 这里在启动阶段就检测，把问题挡在监听端口之前；初始化统一走 --init-db，不自动改生产库。
if (!app.Environment.IsDevelopment())
{
    using var probeScope = app.Services.CreateScope();
    var probeDb = probeScope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        // 用原始连接探测：库不存在时 OpenAsync 抛 SqlException，表缺失时下面的标量查询返回 0。
        // 不走 EF 查询，避免把探测阶段的异常刷成一屏日志。
        await using var connection = probeDb.Database.GetDbConnection();
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT CASE WHEN OBJECT_ID(N'[Users]') IS NULL THEN 0 ELSE 1 END";
        var hasUsers = await command.ExecuteScalarAsync() as int?;
        if (hasUsers != 1)
        {
            throw new InvalidOperationException("数据库里没有 Users 表，迁移尚未执行。");
        }
    }
    catch (Exception exception) when (exception is DbException or InvalidOperationException or TimeoutException)
    {
        Console.Error.WriteLine("数据库不可用，站点没有启动。");
        Console.Error.WriteLine("原因：" + exception.Message);
        Console.Error.WriteLine("请确认连接串指向的数据库已创建并完成迁移。");
        Console.Error.WriteLine("初始化方式：dotnet YiFangLab.dll --init-db（或 dotnet run -- --init-db）。");
        // 启动失败必须给非 0 退出码，编排器才能区分「没起来」和「正常结束」；
        // 用 Environment.ExitCode 而不是带值的 return，避免逼着其它路径也返回值。
        Console.Error.Flush();
        Environment.ExitCode = 1;
        return;
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Local development applies pending migrations and reference data on start so a fresh clone just runs.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await SeedData.InitializeAsync(db, app.Environment.ContentRootFileProvider);
}

app.UseHttpsRedirection();

// 4xx / 5xx 且没有响应体时改写为中文状态码页（未知路由、NotFound() 等），状态码保持不变。
// 放在 UseRouting 之前，改写后的请求会重新走一遍路由与授权。
app.UseStatusCodePagesWithReExecute("/Home/StatusCodePage/{0}");

app.UseRouting();

app.UseAuthentication();
app.UseMiddleware<StaleCookieMiddleware>();
app.UseAuthorization();

app.MapStaticAssets();

// VERIFY 清单里的简写路由：/Notes、/Bookmarks 指向个人空间的笔记与收藏列表。
app.MapControllerRoute(
    name: "notes-alias",
    pattern: "Notes",
    defaults: new { controller = "PersonalSpace", action = "Notes" });

app.MapControllerRoute(
    name: "bookmarks-alias",
    pattern: "Bookmarks",
    defaults: new { controller = "PersonalSpace", action = "Bookmarks" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();