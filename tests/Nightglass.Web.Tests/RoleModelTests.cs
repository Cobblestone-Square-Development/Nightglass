using Bunit;
using Nightglass.Engine;
using Nightglass.Web.Components;
using Nightglass.Web.Services;

namespace Nightglass.Web.Tests;

/// <summary>The 3D role models: the list of roles with a model matches the files built from art/, and the
/// component keeps the role's icon as its fallback.</summary>
public class RoleModelTests
{
    private static string Wwwroot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Nightglass.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "Nightglass.Web", "wwwroot");
    }

    [Fact]
    public void Every_listed_model_exists_and_every_model_file_is_listed()
    {
        var root = Wwwroot();
        foreach (var role in RoleModels.All)
            Assert.True(File.Exists(Path.Combine(root, RoleModels.Path(role))), $"{RoleModels.Path(role)} is missing");

        var listed = RoleModels.All.Select(r => Path.GetFileName(RoleModels.Path(r))).ToHashSet();
        foreach (var file in Directory.GetFiles(Path.Combine(root, "models"), "*.glb"))
            Assert.Contains(Path.GetFileName(file), listed);
    }

    [Fact]
    public void A_role_with_a_model_gets_a_canvas_and_keeps_its_icon()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.Render<RoleModel>(p => p.Add(x => x.Role, RoleId.Seer));
        Assert.NotNull(cut.Find("svg.role-icon"));
        Assert.NotNull(cut.Find("canvas.role-model-canvas"));
    }

    [Fact]
    public void A_role_without_a_model_shows_only_its_icon()
    {
        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var role = Enum.GetValues<RoleId>().First(r => !RoleModels.Has(r));
        var cut = ctx.Render<RoleModel>(p => p.Add(x => x.Role, role));
        Assert.NotNull(cut.Find("svg.role-icon"));
        Assert.Empty(cut.FindAll("canvas"));
    }
}
