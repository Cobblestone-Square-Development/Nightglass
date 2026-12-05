using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Nightglass.Server.Tests;

/// <summary>The security headers a deployed server sends (they're off in Development).</summary>
public class SecurityHeaderTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Production_lets_the_room_page_frame_its_own_3d_table()
    {
        using var client = factory.WithWebHostBuilder(b => b.UseEnvironment("Production")).CreateClient();

        var response = await client.GetAsync("/health");

        var csp = string.Join(";", response.Headers.GetValues("Content-Security-Policy"));
        // The room page shows /scene/table.html in a same-origin iframe; 'none' would leave it blank.
        Assert.Contains("frame-ancestors 'self'", csp);
        Assert.DoesNotContain("frame-ancestors 'none'", csp);
    }
}
