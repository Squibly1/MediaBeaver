var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
// OpenAPI document at /openapi/v1.json (Development only)
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Serve the built React app (npm run build outputs to wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();

// Any non-API route falls through to React so client-side routing works
app.MapFallbackToFile("index.html");

app.Run();
