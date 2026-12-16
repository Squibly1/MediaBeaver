using System.Text.Json.Serialization;
using MediaBeaver.Server.Data;
using MediaBeaver.Server.Services.Identify;
using MediaBeaver.Server.Services.Organise;
using MediaBeaver.Server.Services.Llm;
using MediaBeaver.Server.Services.Settings;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    // Enums travel as names ("Medium"), not numbers, so the React app can use readable values
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// LLM client (provider chosen by the "Llm:Provider" setting)
builder.Services.AddLlmClient(builder.Configuration);
// SQLite database (%LOCALAPPDATA%\MediaBeaver\mediabeaver.db unless "ConnectionStrings:MediaBeaver" is set)
builder.Services.AddMediaBeaverDatabase(builder.Configuration);
// User settings from the Settings page, kept in the database (API key encrypted)
builder.Services.AddSettingsStore(builder.Configuration);
// Remembers what the LLM identified, so each file is only sent once
builder.Services.AddScoped<IdentifiedTrackStore>();
// Identifies music files with the LLM, using the prompts and connection from Settings
builder.Services.AddScoped<TrackIdentifier>();
// Copies or moves identified files into the new library and writes their tags
builder.Services.AddScoped<LibraryOrganiser>();
// OpenAPI document at /openapi/v1.json (Development only)
builder.Services.AddOpenApi();

var app = builder.Build();

// Create or upgrade the database (and import the old settings.json once) before serving requests
await app.Services.InitializeDatabaseAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Serve the built React app (npm run build outputs to wwwroot)
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();

// An unknown /api address is a 404, not the React page (which would confuse the client with HTML)
app.Map("/api/{**path}", () => Results.NotFound());

// Any non-API route falls through to React so client-side routing works
app.MapFallbackToFile("index.html");

await app.RunAsync();

// Lets the test project start the app in memory (WebApplicationFactory<Program>)
public partial class Program;
