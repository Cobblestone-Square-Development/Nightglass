using System.Text.Json;
using Microsoft.JSInterop;

namespace Nightglass.Web.Services;

/// <summary>localStorage for the rejoin token (one session per browser) and the last name used.</summary>
public sealed class Storage(IJSRuntime js)
{
    private const string SessionKey = "nightglass.session";
    private const string NameKey = "nightglass.name";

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
}
