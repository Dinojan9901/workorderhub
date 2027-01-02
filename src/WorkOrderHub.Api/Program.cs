using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using WorkOrderHub.Api.Auth;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;
using WorkOrderHub.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Register services (the DI container: like Spring beans).
builder.Services.AddControllers();
builder.Services.AddProblemDetails();   // errors use the standard RFC 9457 JSON shape
builder.Services.AddExceptionHandler<ApiExceptionHandler>();   // our own exceptions: 400, 401, 403, 404, 409
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerInOpenApi>());

// Scoped: one DbContext for each HTTP request.
builder.Services.AddScoped<AuditInterceptor>();   // writes who changed what, at every save
builder.Services.AddDbContext<AppDbContext>((services, options) => options
    .UseSqlServer(
        builder.Configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("No database connection string. Run scripts/setup-local-db.ps1 first."),
        // A cloud database can be away for a moment, or asleep. Wait a little and try again, at most 6 times.
        sqlServer => sqlServer.EnableRetryOnFailure())
    .AddInterceptors(services.GetRequiredService<AuditInterceptor>()));

// Login: every request brings a signed token, and this checks it.
var jwt = new JwtSettings(builder.Configuration);
builder.Services.AddSingleton(jwt);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;   // keep our short names ("role"), not long XML-style ones
    options.TokenValidationParameters = jwt.ValidationRules;
});

// Closed by default: an endpoint without any label still needs a login. Open ones say AllowAnonymous.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddLoginLimit();   // stops a program that guesses thousands of passwords

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ILoginService, LoginService>();
builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

// Singleton: the rules never change while the app runs, so one object is enough.
builder.Services.AddSingleton<IWorkOrderStatusRules, WorkOrderStatusRules>();

// Controllers ask for the interface; this list decides which class they get.
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<ITechnicianService, TechnicianService>();
builder.Services.AddScoped<IPartService, PartService>();
builder.Services.AddScoped<IWorkOrderService, WorkOrderService>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddSingleton(TimeProvider.System);   // the real clock; tests use a fixed one

var app = builder.Build();

// "dotnet run ... -- seed-users" makes the demo logins and stops. A normal start never changes data.
if (args.Contains("seed-users"))
{
    await DemoUsers.CreateAsync(app.Services, app.Configuration["DemoUsers:Password"]);
    return;
}

// 2. Middleware: runs top to bottom for every request (like app.use(...) in Express).
app.UseExceptionHandler();              // an unhandled exception becomes a clean 500, no stack trace
app.UseStatusCodePages();               // an empty 401, 403 or 404 gets a problem details body
app.UseHttpsRedirection();
app.UseRateLimiter();                   // too many login tries: 429, before any password is checked
app.UseAuthentication();                // who are you? reads the token
app.UseAuthorization();                 // may you do this? if not: 401 or 403

// 3. Endpoints.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();              // GET /openapi/v1.json
    app.MapScalarApiReference().AllowAnonymous();   // GET /scalar: a page to read and try the API
}

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

app.Run();
