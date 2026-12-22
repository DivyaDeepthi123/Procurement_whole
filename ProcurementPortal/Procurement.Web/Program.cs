using Microsoft.EntityFrameworkCore;
using Procurement.Business;
using Procurement.Data.Context;
using Procurement.Data.Repositories;
using Procurement.Data.Seed;
using Procurement.Web.Api;
using Procurement.Web.Api.Auth;
using Procurement.Web.Auth;
using Procurement.Web.ErrorHandling;

DotNetEnv.Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

// Repositories and IUnitOfWork (Procurement.Data/Repositories).
builder.Services.AddRepositories();

builder.Services.AddBusinessServices();

// API endpoints are left out of the pages' link generation: Routing/PagesOnlyLinkGenerationConvention.cs.
// Session: holds the Inventory Admin's purchase cart (in memory, per browser). Cleared on sign-in and sign-out.
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

builder.Services.AddControllersWithViews(options =>
    options.Conventions.Add(new Procurement.Web.Routing.PagesOnlyLinkGenerationConvention())
);

builder.Services.AddGlobalExceptionHandler();

// Pages: sign-in cookie (default scheme). Azure AD bearer tokens stay registered as "Bearer": Auth/PortalAuthSetup.cs.
builder.Services.AddPortalAuthentication(builder.Configuration);

builder.Services.AddApi(builder.Configuration);
builder.Services.AddApiSwagger();

var app = builder.Build();

// Apply migrations and create the SystemAdmin on first run.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var adminOptions = builder.Configuration.GetSection("SeedAdmin").Get<SeedAdminOptions>() ?? new SeedAdminOptions();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    await DbSeeder.SeedAsync(db, adminOptions, logger);
}

// Configure the HTTP request pipeline.

// Every unhandled exception, for the API and the pages: ErrorHandling/GlobalExceptionHandler.cs.
app.UseGlobalExceptionHandler();

// /api/*: empty error responses (unknown URL, wrong method, ...) get a ProblemDetails body.
app.UseApiStatusCodePages();

// Swagger UI at /swagger, Development only (it lists every API endpoint).
if (app.Environment.IsDevelopment())
    app.UseApiSwagger();

// Pages (everything else): unknown URLs and other empty error responses (404, 403, ...) get the friendly error page.
app.UseWhen(
    context => !ApiAuth.IsApiRequest(context),
    pages =>
    {
        pages.UseStatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}");
    }
);

if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

// Authentication must come after routing (so [Authorize] on the endpoint is known) and before authorization.
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();

// Role areas (Admin, Inventory, Manager, Employee) and Identity (login, profile, password).
app.MapControllerRoute(name: "areas", pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
