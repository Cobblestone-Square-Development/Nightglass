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

    [Fact]
    public async Task Production_lets_three_js_load_the_textures_inside_the_role_models()
    {
        using var client = factory.WithWebHostBuilder(b => b.UseEnvironment("Production")).CreateClient();

        var response = await client.GetAsync("/health");

        var csp = string.Join(";", response.Headers.GetValues("Content-Security-Policy"));
        // GLTFLoader turns a .glb's embedded pictures into blob: URLs and fetches them (Chrome, Firefox);
        // without blob: in connect-src the figures are drawn uncoloured.
        var connect = csp.Split(';').Select(d => d.Trim()).Single(d => d.StartsWith("connect-src "));
        Assert.Contains("blob:", connect.Split(' '));
    }
}
