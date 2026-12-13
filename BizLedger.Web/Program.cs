using System.Security.Claims;
using BizLayer.Interfaces;
using BizLayer.Services;
using BizLayer.Services.Admin;
using DBLayer.Data.Admin;
using DBLayer.Data.Distributor;
using DBLayer.Data.Item;
using DBLayer.Data.Partner;
using DBLayer.Data.Stocks;
using DBLayer.Data.Vendor;
using DBLayer.Common.Base;
using DBLayer.Connection;
using DBLayer.Repositories;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using BizLedger.Web.Services;
using QuestPDF;
using QuestPDF.Drawing;

QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

var builder = WebApplication.CreateBuilder(args);
var fontDirectory = Path.Combine(builder.Environment.WebRootPath, "fonts");
FontManager.RegisterFontFromFile(Path.Combine(fontDirectory, "Sora[wght].ttf"));
FontManager.RegisterFontFromFile(Path.Combine(fontDirectory, "SourceSerif4[opsz,wght].ttf"));

// Hosting (Linux server behind nginx):
// - nginx terminates HTTPS and passes the original scheme / client IP in X-Forwarded-* headers.
//   Only the local proxy (loopback, the default) is trusted.
// - Login cookies and anti-forgery tokens are encrypted with data-protection keys. Without a fixed
//   folder they are regenerated on every restart/deploy and everybody is logged out, so on the server
//   Storage__KeysPath points at a folder outside the release folders. Not set on a dev PC = old behaviour.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});
var keysPath = builder.Configuration["Storage:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
{
    builder.Services.AddDataProtection()
        .SetApplicationName("bizledger-erp")
        .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
}

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddSingleton(BizLayer.Glossary.TermGlossary.FromJsonFile(
    Path.Combine(builder.Environment.WebRootPath, "data", "glossary.json")));

var dbSettings = new DbSettings(builder.Configuration);
builder.Services.AddSingleton(dbSettings);
builder.Services.AddSingleton(new ConnectionFactory(dbSettings.ConnectionString));
builder.Services.AddScoped<BaseAdo>();
builder.Services.AddScoped<DbSession>();
builder.Services.AddScoped<AuthRepository>();
builder.Services.AddScoped<MenuRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddSingleton<MenuAccessCache>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<CompanyRepository>();
builder.Services.AddScoped<ICompanySetupService, CompanySetupService>();
builder.Services.AddScoped<FinancialYearRepository>();
builder.Services.AddScoped<IFinancialYearService, FinancialYearService>();
builder.Services.AddScoped<BranchRepository>();
builder.Services.AddScoped<IBranchContextService, BranchContextService>();
builder.Services.AddScoped<UnitRepository>();
builder.Services.AddScoped<IUnitService, UnitService>();
builder.Services.AddScoped<UserAdminRepository>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();
builder.Services.AddScoped<IAdoAdmin, AdoAdmin>();
builder.Services.AddScoped<IAdoItem, AdoItem>();
builder.Services.AddScoped<IAdoDistributor, AdoDistributor>();
builder.Services.AddScoped<IAdoPartner, AdoPartner>();
builder.Services.AddScoped<IAdoStocks, AdoStocks>();
builder.Services.AddScoped<IAdoVendor, AdoVendor>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<MasterRepository>();
builder.Services.AddScoped<IMasterService, MasterService>();
builder.Services.AddScoped<PartyRepository>();
builder.Services.AddScoped<IPartyService, PartyService>();
builder.Services.AddScoped<ItemRepository>();
builder.Services.AddScoped<IItemService, ItemService>();
builder.Services.AddScoped<IStockEntryService, StockEntryService>();
builder.Services.AddScoped<IDistributorService, DistributorService>();
builder.Services.AddScoped<IPartnerService, PartnerService>();
builder.Services.AddScoped<IVendorService, VendorService>();
builder.Services.AddScoped<BillRepository>();
builder.Services.AddScoped<IBillService, BillService>();
builder.Services.AddScoped<UdharRepository>();
builder.Services.AddScoped<IUdharService, UdharService>();
builder.Services.AddScoped<VoucherRepository>();
builder.Services.AddScoped<IVoucherService, VoucherService>();
builder.Services.AddScoped<FleetRepository>();
builder.Services.AddScoped<IFleetService, FleetService>();
builder.Services.AddScoped<LoanRepository>();
builder.Services.AddScoped<ILoanService, LoanService>();
builder.Services.AddScoped<BankReconciliationRepository>();
builder.Services.AddScoped<IBankReconciliationService, BankReconciliationService>();
builder.Services.AddScoped<ReportRepository>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<GstReportRepository>();
builder.Services.AddScoped<IGstReportService, GstReportService>();
builder.Services.AddScoped<GstConfigurationRepository>();
builder.Services.AddScoped<IGstConfigurationService, GstConfigurationService>();
builder.Services.AddScoped<DashboardRepository>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<AuditRepository>();
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<BrandingRepository>();
builder.Services.AddScoped<IBrandingService, BrandingService>();
builder.Services.AddScoped<PortfolioContentRepository>();
builder.Services.AddScoped<PortfolioMessageRepository>();
builder.Services.AddScoped<ShopExpenseRepository>();
builder.Services.AddScoped<IPortfolioContentService, PortfolioContentService>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "bizledger.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();
builder.Services.AddMemoryCache();

// Compress CSS, JS, JSON, SVG and text (about 60-80% smaller). HTML pages are left out on purpose: they carry
// anti-forgery tokens, and compressing secrets together with user input over HTTPS allows the BREACH attack.
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProvider>();
    options.Providers.Add<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProvider>();
    options.MimeTypes = new[]
    {
        "text/css", "text/javascript", "application/javascript", "application/json", "text/json",
        "image/svg+xml", "text/plain", "application/xml", "text/xml"
    };
});
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.BrotliCompressionProviderOptions>(
    options => options.Level = System.IO.Compression.CompressionLevel.Fastest);
builder.Services.Configure<Microsoft.AspNetCore.ResponseCompression.GzipCompressionProviderOptions>(
    options => options.Level = System.IO.Compression.CompressionLevel.Fastest);

var app = builder.Build();

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    // The public website and the photos uploaded from Admin > Portfolio change without renaming files;
    // "no-cache" makes the browser check for a newer copy each time (an unchanged file is a quick 304).
    OnPrepareResponse = context =>
    {
        var request = context.Context.Request;
        var path = request.Path;
        var headers = context.Context.Response.Headers;
        if (path.StartsWithSegments("/site") || path.StartsWithSegments("/client"))
        {
            headers.CacheControl = "no-cache";
        }
        else if (request.Query.ContainsKey("v"))
        {
            // asp-append-version adds ?v=<file hash>: a changed file gets a new link, so the browser may keep it.
            headers.CacheControl = "public, max-age=31536000, immutable";
        }
        else if (path.StartsWithSegments("/lib") || path.StartsWithSegments("/fonts"))
        {
            // Third-party libraries and fonts only change when the folder is replaced on an upgrade.
            headers.CacheControl = "public, max-age=2592000";
        }
        else
        {
            headers.CacheControl = "no-cache";
        }
    }
});
app.UseMiddleware<LegacyMenuRouteMiddleware>();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

if (app.Configuration.GetValue<bool>("Demo:Enabled"))
{
    app.UseMiddleware<BizLedger.Web.Services.DemoModeMiddleware>();
}

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Party}/{action=Index}/{id?}");

// "/" opens the public business website by default; the live demo sends visitors to the login page instead.
app.MapGet("/", () => Results.Redirect(app.Configuration["Site:HomeRedirect"] ?? "/site/"));

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapFallbackToController("Index", "MenuPlaceholder");

app.Run();
