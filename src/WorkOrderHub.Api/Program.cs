using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;
using WorkOrderHub.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Register services (the DI container: like Spring beans).
builder.Services.AddControllers();
builder.Services.AddProblemDetails();   // errors use the standard RFC 9457 JSON shape
builder.Services.AddExceptionHandler<ApiExceptionHandler>();   // our own exceptions: 400, 404, 409
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();

// Scoped: one DbContext for each HTTP request.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("No database connection string. Run scripts/setup-local-db.ps1 first.")));

// Singleton: the rules never change while the app runs, so one object is enough.
builder.Services.AddSingleton<IWorkOrderStatusRules, WorkOrderStatusRules>();

// Controllers ask for the interface; this list decides which class they get.
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<ITechnicianService, TechnicianService>();
builder.Services.AddScoped<IPartService, PartService>();
builder.Services.AddScoped<IWorkOrderService, WorkOrderService>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddSingleton(TimeProvider.System);   // the real clock; tests use a fixed one

var app = builder.Build();

// 2. Middleware: runs top to bottom for every request (like app.use(...) in Express).
app.UseExceptionHandler();              // an unhandled exception becomes a clean 500, no stack trace
app.UseStatusCodePages();               // an empty 404 or 405 gets a problem details body
app.UseHttpsRedirection();

// 3. Endpoints.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                   // GET /openapi/v1.json
    app.MapScalarApiReference();        // GET /scalar: a page to read and try the API
}

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
