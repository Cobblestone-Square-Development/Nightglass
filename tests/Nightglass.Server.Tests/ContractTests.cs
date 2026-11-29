using System.Reflection;
using Nightglass.Contracts;
using Nightglass.Server.Hubs;

namespace Nightglass.Server.Tests;

public class ContractTests
{
    [Fact]
    public void Every_client_hub_method_name_exists_on_the_hub()
    {
        var hubMethods = typeof(GameHub).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).ToHashSet();
        var names = typeof(HubMethods).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string)f.GetRawConstantValue()!).ToList();

        Assert.NotEmpty(names);
        Assert.All(names, n => Assert.Contains(n, hubMethods));
    }
}
