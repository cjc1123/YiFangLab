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