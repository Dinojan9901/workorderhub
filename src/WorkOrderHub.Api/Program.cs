var builder = WebApplication.CreateBuilder(args);

// 1. Register services (the DI container: like Spring beans).
builder.Services.AddControllers();
builder.Services.AddProblemDetails();   // errors use the standard RFC 9457 JSON shape
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();

var app = builder.Build();

// 2. Middleware: runs top to bottom for every request (like app.use(...) in Express).
app.UseExceptionHandler();              // an unhandled exception becomes a clean 500, no stack trace
app.UseStatusCodePages();               // an empty 404 or 405 gets a problem details body
app.UseHttpsRedirection();

// 3. Endpoints.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                   // GET /openapi/v1.json
}

app.MapHealthChecks("/health");
app.MapControllers();

app.Run();
