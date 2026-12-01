using System.Text.RegularExpressions;
using QRCoder;

namespace Nightglass.Server;

/// <summary>QR codes for the table screen, so phones can join by pointing their camera at the TV.</summary>
public static partial class QrCodes
{
    [GeneratedRegex("^[A-Za-z]{4}$")]
    private static partial Regex RoomCode();

    /// <param name="publicUrl">Optional fixed site address (Site:PublicUrl); otherwise the address the TV opened.</param>
    public static string JoinUrl(HttpRequest request, string code, string? publicUrl = null)
    {
        var site = string.IsNullOrWhiteSpace(publicUrl)
            ? $"{request.Scheme}://{request.Host}{request.PathBase}"
            : publicUrl.TrimEnd('/');
        return $"{site}/join/{code.ToUpperInvariant()}";
    }

    public static IResult JoinLink(HttpRequest request, string code, string? publicUrl = null)
    {
        if (!RoomCode().IsMatch(code)) return Results.NotFound();
        var url = JoinUrl(request, code, publicUrl);
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(10, "#0b0d17", "#f3ecd6", drawQuietZones: true);
        // A code's image never changes, so a reloading TV needn't regenerate it.
        request.HttpContext.Response.Headers.CacheControl = "public, max-age=3600";
        return Results.Text(svg, "image/svg+xml");
    }
}
