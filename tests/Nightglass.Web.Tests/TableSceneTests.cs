namespace Nightglass.Web.Tests;

/// <summary>The 3D table (wwwroot/scene, built from scene/): its pages, bundle and stand-in model are in place and
/// work under the production content security policy.</summary>
public class TableSceneTests
{
    private static string Wwwroot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Nightglass.slnx"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "src", "Nightglass.Web", "wwwroot");
    }

    [Theory]
    [InlineData("scene/table.html")]
    [InlineData("scene/table.css")]
    [InlineData("scene/table-scene.js")]
    [InlineData("scene/standin.glb")]
    [InlineData("scene/role.html")]
    [InlineData("scene/role.js")]
    public void Scene_files_are_built(string path) =>
        Assert.True(File.Exists(Path.Combine(Wwwroot(), path)), $"{path} is missing (run `npm run build` in scene/)");

    [Fact]
    public void Scene_pages_use_no_inline_scripts()
    {
        // The production CSP is script-src 'self': every script must be a file.
        foreach (var page in new[] { "scene/table.html", "scene/role.html" })
        {
            var html = File.ReadAllText(Path.Combine(Wwwroot(), page));
            Assert.DoesNotMatch(@"<script(?![^>]*\ssrc=)[^>]*>", html);
        }
    }
}
