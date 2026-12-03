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
        foreach (var path in RoleModels.All.SelectMany(RoleModels.Paths))
            Assert.True(File.Exists(Path.Combine(root, path)), $"{path} is missing");

        var listed = RoleModels.All.SelectMany(RoleModels.Paths).Select(Path.GetFileName).ToHashSet();
        foreach (var file in Directory.GetFiles(Path.Combine(root, "models"), "*.glb"))
            Assert.Contains(Path.GetFileName(file), listed);
    }

    [Fact]
    public void Every_role_has_a_card_picture_for_each_look_and_no_picture_is_left_over()
    {
        var root = Wwwroot();
        var roles = Enum.GetValues<RoleId>();
        foreach (var path in roles.SelectMany(CardArt.Paths))
            Assert.True(File.Exists(Path.Combine(root, path)), $"{path} is missing");

        var listed = roles.SelectMany(CardArt.Paths).Select(Path.GetFileName).ToHashSet();
        foreach (var file in Directory.GetFiles(Path.Combine(root, "cards")))
            Assert.Contains(Path.GetFileName(file), listed);
    }

    [Fact]
    public void A_seat_gets_the_same_villager_look_on_its_card_as_at_the_table()
    {
        Assert.Equal("cards/villager.webp", CardArt.Path(RoleId.Villager, 0));
        Assert.Equal("cards/villager-2.webp", CardArt.Path(RoleId.Villager, 1));
        Assert.Equal("cards/villager.webp", CardArt.Path(RoleId.Villager, 2));
        Assert.Equal("cards/nightwatch.webp", CardArt.Path(RoleId.NightWatch, 5));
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
    public void Villagers_take_turns_between_two_looks_by_seat()
    {
        Assert.Equal("models/villager.glb", RoleModels.Path(RoleId.Villager, 0));
        Assert.Equal("models/villager-2.glb", RoleModels.Path(RoleId.Villager, 1));
        Assert.Equal("models/villager.glb", RoleModels.Path(RoleId.Villager, 2));
        Assert.Equal("models/seer.glb", RoleModels.Path(RoleId.Seer, 1));      // one look: every seat the same
    }

    [Fact]
    public void Every_role_has_a_model()
    {
        Assert.Empty(Enum.GetValues<RoleId>().Where(r => !RoleModels.Has(r)));
    }
}
