using System.ComponentModel.DataAnnotations;
using MediaBeaver.Server.Services.Settings;
using Microsoft.AspNetCore.Mvc;

namespace MediaBeaver.Server.Controllers;

/// <summary>Reads and saves the settings shown on the Settings page.</summary>
[ApiController]
[Route("api/[controller]")]
public class SettingsController(ISettingsStore store) : ControllerBase
{
    /// <summary>GET api/settings: the current settings. The API key isn't included, only whether one is saved.</summary>
    [HttpGet]
    public Task<SettingsSnapshot> Get(CancellationToken cancellationToken) => store.GetAsync(cancellationToken);

    /// <summary>PUT api/settings: saves the settings. Invalid values return 400 with details per field.</summary>
    [HttpPut]
    public Task<SettingsSnapshot> Put(UpdateSettingsRequest request, CancellationToken cancellationToken) =>
        store.SaveAsync(request.Settings!, request.ApiKey, cancellationToken);

    /// <summary>
    /// GET api/settings/api-key: the saved key, decrypted, for the Show button on the Settings page.
    /// Only called when the user asks to see it, and never cached. Returns null when no key is saved.
    /// </summary>
    [HttpGet("api-key")]
    public async Task<ApiKeyResponse> GetApiKey(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";
        return new ApiKeyResponse(await store.GetApiKeyAsync(cancellationToken));
    }
}

public sealed record ApiKeyResponse(string? ApiKey);

public sealed record UpdateSettingsRequest
{
    [Required]
    public UserSettings? Settings { get; init; }

    /// <summary>Leave out (null) to keep the saved key, send "" to remove it, or send a new key.</summary>
    [StringLength(500)]
    public string? ApiKey { get; init; }
}
