using Microsoft.EntityFrameworkCore;
using Procurement.Business;
using Procurement.Data.Context;
using Procurement.Data.Repositories;
using Procurement.Data.Seed;
using Microsoft.AspNetCore.Authentication.JwtBearer;   
using Microsoft.Identity.Web;
using Procurement.Web.Api;
using Procurement.Web.Api.Auth;
using Procurement.Web.ErrorHandling;

// Load .env (searched upward from the working directory) into environment variables,
// before the builder reads configuration. Real environment variables take precedence.
DotNetEnv.Env.NoClobber().TraversePath().Load();

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

// Repositories and IUnitOfWork (Procurement.Data/Repositories).
builder.Services.AddRepositories();

// Business services (Procurement.Business/Services).
builder.Services.AddBusinessServices();

builder.Services.AddControllersWithViews();

// Every unhandled exception, for the API and the pages: ErrorHandling/GlobalExceptionHandler.cs.
builder.Services.AddGlobalExceptionHandler();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

// JSON API under /api/*: our own JWT login (scheme ApiJwt), token service, ProblemDetails.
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
app.UseWhen(context => !ApiAuth.IsApiRequest(context), pages =>
{
    pages.UseStatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}");
});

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

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
