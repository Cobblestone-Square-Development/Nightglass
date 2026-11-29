using System.Text.RegularExpressions;
using QRCoder;

namespace Nightglass.Server;

/// <summary>QR codes for the table screen, so phones can join by pointing their camera at the TV.</summary>
public static partial class QrCodes
{
    [GeneratedRegex("^[A-Za-z]{4}$")]
    private static partial Regex RoomCode();

    public static IResult JoinLink(HttpRequest request, string code)
    {
        if (!RoomCode().IsMatch(code)) return Results.NotFound();
        var url = $"{request.Scheme}://{request.Host}{request.PathBase}/join/{code.ToUpperInvariant()}";
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        var svg = new SvgQRCode(data).GetGraphic(10, "#0b0d17", "#f3ecd6", drawQuietZones: true);
        return Results.Text(svg, "image/svg+xml");
    }
}
