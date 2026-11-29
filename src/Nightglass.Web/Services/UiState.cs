using Nightglass.Engine;

namespace Nightglass.Web.Services;

/// <summary>App-wide UI state that isn't game state: which role panel is open.</summary>
public sealed class UiState
{
    public RoleId? InspectedRole { get; private set; }
    public event Action? Changed;

    public void Inspect(RoleId role)
    {
        InspectedRole = role;
        Changed?.Invoke();
    }

    public void Close()
    {
        InspectedRole = null;
        Changed?.Invoke();
    }
}
