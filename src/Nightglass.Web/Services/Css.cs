using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace Nightglass.Web.Services;

/// <summary>Numbers for inline styles: always a "." decimal point, whatever the phone's language.</summary>
public static class Css
{
    public static string Num(double v, string format = "0.##") => v.ToString(format, CultureInfo.InvariantCulture);

    public static string Pct(double v) => Num(v) + "%";

    /// <summary>Where a seat sits on an ellipse (in % of the box), starting at the top and going clockwise.</summary>
    public static (double X, double Y) Ellipse(int seat, int count, double cx, double cy, double rx, double ry)
    {
        var angle = -Math.PI / 2 + 2 * Math.PI * seat / count;
        return (cx + rx * Math.Cos(angle), cy + ry * Math.Sin(angle));
    }

    /// <summary>"nightglass.example" or "192.168.1.5:5099": the site address people type to join.</summary>
    public static string Authority(this NavigationManager nav) => new Uri(nav.BaseUri).Authority;
}
