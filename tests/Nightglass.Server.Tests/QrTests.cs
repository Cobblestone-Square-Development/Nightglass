using Microsoft.AspNetCore.Http;

namespace Nightglass.Server.Tests;

public class QrTests
{
    private static HttpRequest Request(string scheme, string host)
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = scheme;
        context.Request.Host = new HostString(host);
        return context.Request;
    }

    [Fact]
    public void Join_link_uses_the_address_the_tv_opened() =>
        Assert.Equal("https://play.example.com/join/ABCD", QrCodes.JoinUrl(Request("https", "play.example.com"), "abcd"));

    [Fact]
    public void Configured_public_url_wins_over_a_local_address() =>
        Assert.Equal("https://play.example.com/join/ABCD",
            QrCodes.JoinUrl(Request("http", "192.168.1.20:8080"), "ABCD", "https://play.example.com/"));
}
