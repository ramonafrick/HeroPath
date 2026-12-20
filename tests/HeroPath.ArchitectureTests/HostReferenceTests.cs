using System.Xml.Linq;

namespace HeroPath.ArchitectureTests;

/// <summary>
/// The MAUI host is not part of HeroPath.slnx and its target framework cannot be built everywhere, so its project file is read as text
/// (no assembly is loaded, see the Application Control note in CLAUDE.md).
/// </summary>
public class HostReferenceTests
{
    private static readonly string _root = FindRepositoryRoot();

    private static readonly string[] _allowedMauiReferences =
    [
        "HeroPath.Shared.UI",
        "HeroPath.Modules.Levels.UI",
        "HeroPath.Modules.Game.UI",
    ];

    [Fact]
    public void MauiHost_References_OnlyTheUiProjects()
    {
        var references = ReadProjectReferences(Path.Combine(_root, "src", "Hosts", "HeroPath.Maui", "HeroPath.Maui.csproj"));

        Assert.Equal(_allowedMauiReferences.Order(), references.Order());
    }

    [Fact]
    public void NoOtherSourceProject_References_AHost()
    {
        var violations = Directory.EnumerateFiles(Path.Combine(_root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains(Path.Combine("src", "Hosts") + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(path => ReadProjectReferences(path).Any(name => name is "HeroPath.Maui" or "HeroPath.Web"))
            .Select(path => Path.GetFileName(path))
            .ToList();

        Assert.Empty(violations);
    }

    [Fact]
    public void HostsDoNotReferenceEachOther()
    {
        var hosts = Directory.EnumerateFiles(Path.Combine(_root, "src", "Hosts"), "*.csproj", SearchOption.AllDirectories).ToList();

        Assert.NotEmpty(hosts);
        Assert.All(hosts, path => Assert.DoesNotContain(ReadProjectReferences(path), name => name.StartsWith("HeroPath.Maui", StringComparison.Ordinal) || name.StartsWith("HeroPath.Web", StringComparison.Ordinal)));
    }

    [Fact]
    public void MauiTests_LinkOnlySourceFilesWithoutMauiTypes_AndDoNotReferenceTheHost()
    {
        var projectPath = Path.Combine(_root, "tests", "HeroPath.Maui.Tests", "HeroPath.Maui.Tests.csproj");
        Assert.DoesNotContain(ReadProjectReferences(projectPath), name => name.StartsWith("HeroPath.Maui", StringComparison.Ordinal) || name.StartsWith("HeroPath.Web", StringComparison.Ordinal));

        var linked = XDocument.Load(projectPath).Descendants("Compile")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .Select(include => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(projectPath)!, include.Replace('\\', '/'))))
            .ToList();

        Assert.NotEmpty(linked);
        Assert.All(linked, file =>
        {
            Assert.StartsWith(Path.Combine(_root, "src", "Hosts", "HeroPath.Maui", "Services") + Path.DirectorySeparatorChar, file, StringComparison.Ordinal);
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("Microsoft.Maui", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Android.", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.JSInterop", text, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void MauiSoundScript_IsIdenticalToTheWebSoundScript()
    {
        var web = Path.Combine(_root, "src", "Hosts", "HeroPath.Web", "wwwroot", "js", "sound.js");
        var maui = Path.Combine(_root, "src", "Hosts", "HeroPath.Maui", "wwwroot", "js", "sound.js");

        Assert.True(File.Exists(web), "Missing " + web);
        Assert.True(File.Exists(maui), "Missing " + maui);
        Assert.True(
            Normalise(File.ReadAllText(web)) == Normalise(File.ReadAllText(maui)),
            "The sound script exists once per host and the two copies must stay identical (line endings aside). "
            + "Copy src/Hosts/HeroPath.Web/wwwroot/js/sound.js to src/Hosts/HeroPath.Maui/wwwroot/js/sound.js (or the other way round) after a change.");
    }

    private static string Normalise(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static List<string> ReadProjectReferences(string projectPath) =>
    [
        .. XDocument.Load(projectPath).Descendants("ProjectReference")
            .Select(element => (string?)element.Attribute("Include") ?? string.Empty)
            .Select(include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))
    ];

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "HeroPath.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("HeroPath.slnx not found above " + AppContext.BaseDirectory);
    }
}
