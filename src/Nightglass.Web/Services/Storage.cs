using System.Text.Json;
using Microsoft.JSInterop;

namespace Nightglass.Web.Services;

/// <summary>localStorage for the rejoin token (one session per browser) and the last name used.</summary>
public sealed class Storage(IJSRuntime js)
{
    private const string SessionKey = "nightglass.session";
    private const string NameKey = "nightglass.name";
    private const string OwnerKeyKey = "nightglass.ownerKey";
    private const string ScreenOwnerKey = "nightglass.screenOwner";
    private const string IsTvKey = "nightglass.isTv";

    public async Task<Session?> LoadSession()
    {
        var json = await js.InvokeAsync<string?>("localStorage.getItem", SessionKey);
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<Session>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public Task SaveSession(Session session) =>
        js.InvokeVoidAsync("localStorage.setItem", SessionKey, JsonSerializer.Serialize(session)).AsTask();

    public Task ClearSession() => js.InvokeVoidAsync("localStorage.removeItem", SessionKey).AsTask();

    public async Task<string> LoadName() => await js.InvokeAsync<string?>("localStorage.getItem", NameKey) ?? "";

    public Task SaveName(string name) => js.InvokeVoidAsync("localStorage.setItem", NameKey, name).AsTask();

    /// <summary>This phone's secret for pairing TVs (it hosts; TVs follow). Created on first use.</summary>
    public async Task<string> OwnerKey()
    {
        var key = await js.InvokeAsync<string?>("localStorage.getItem", OwnerKeyKey);
        if (!string.IsNullOrEmpty(key)) return key;
        return await RotateOwnerKey();
    }

    /// <summary>New secret, so TVs paired to the old one (even offline ones) stop following this phone.</summary>
    public async Task<string> RotateOwnerKey()
    {
        var key = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        await js.InvokeVoidAsync("localStorage.setItem", OwnerKeyKey, key);
        return key;
    }

    /// <summary>On a TV: the owner id it was paired to.</summary>
    public Task<string?> LoadScreenOwner() => js.InvokeAsync<string?>("localStorage.getItem", ScreenOwnerKey).AsTask();

    public Task SaveScreenOwner(string? ownerId) => ownerId is null
        ? js.InvokeVoidAsync("localStorage.removeItem", ScreenOwnerKey).AsTask()
        : js.InvokeVoidAsync("localStorage.setItem", ScreenOwnerKey, ownerId).AsTask();

    /// <summary>This device is used as a TV, so opening the app goes straight to /tv.</summary>
    public async Task<bool> IsTv() => await js.InvokeAsync<string?>("localStorage.getItem", IsTvKey) == "1";

    public Task SetIsTv(bool on) => on
        ? js.InvokeVoidAsync("localStorage.setItem", IsTvKey, "1").AsTask()
        : js.InvokeVoidAsync("localStorage.removeItem", IsTvKey).AsTask();
}
