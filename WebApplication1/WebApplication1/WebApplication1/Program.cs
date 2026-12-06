using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Middleware;
using WebApplication1.Models;
using WebApplication1.Services;
using WebApplication1.Services.Reports;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

builder.Services.AddControllersWithViews();
builder.Services.AddScoped<FileStorageService>();
builder.Services.AddScoped<IReportRepository, EfReportRepository>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddAntiforgery(options => options.HeaderName = "X-CSRF-TOKEN");
var databaseProvider = builder.Configuration["Database:Provider"];
var databaseConnection = builder.Configuration.GetConnectionString("VetClinic");
builder.Services.AddDbContext<VetClinicDbContext>(options =>
{
    // SQLite стартира веднага; SQL Server може да се избере през настройка.
    if (string.Equals(databaseProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(databaseConnection);
    }
    else
    {
        options.UseSqlite(databaseConnection);
    }
});

var dataProtectionPath = Path.Combine(builder.Environment.ContentRootPath, "Data", "DataProtectionKeys");
Directory.CreateDirectory(dataProtectionPath);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
    })
    .AddEntityFrameworkStores<VetClinicDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    var db = services.GetRequiredService<VetClinicDbContext>();
    await db.Database.EnsureCreatedAsync();
    await DatabaseSchemaUpdater.ApplyAsync(db);
    await SeedData.InitializeAsync(services, app.Environment.IsDevelopment(), app.Configuration);
}

// Грешките към сайта показват страницата 500, без да разкриват подробности.
app.UseExceptionHandler("/Errors/500");
app.UseWhen(
    context => context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase),
    api => api.UseStatusCodePages(async statusContext =>
    {
        var response = statusContext.HttpContext.Response;
        var status = response.StatusCode;
        response.ContentType = "application/problem+json";
        await response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = status,
            Title = status == StatusCodes.Status404NotFound ? "The requested resource was not found." : "The request could not be completed."
        });
    }));
app.UseStatusCodePagesWithReExecute("/Errors/{0}");
app.UseMiddleware<ExceptionFileLoggingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllers();

// Файловете се показват само през защитен контролер, не директно от wwwroot.

app.Run();
