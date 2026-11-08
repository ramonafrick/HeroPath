using System.Text.RegularExpressions;

namespace HeroPath.ArchitectureTests;

/// <summary>
/// Static safety checks for the GitHub Actions workflows: no script injection, pinned actions, minimal permissions.
/// Reads the YAML as text, nothing is executed.
/// </summary>
public partial class WorkflowSafetyTests
{
    private static readonly string _workflowDirectory = Path.Combine(FindRepositoryRoot(), ".github", "workflows");

    public static TheoryData<string> Workflows => [.. WorkflowFiles()];

    [Fact]
    public void Workflows_ExistAndAndroidIsAmongThem() =>
        Assert.Contains("android.yml", WorkflowFiles());

    [Theory]
    [MemberData(nameof(Workflows))]
    public void Workflow_DoesNotUsePullRequestTarget(string file) =>
        Assert.DoesNotContain("pull_request_target", ReadCode(file));

    [Theory]
    [MemberData(nameof(Workflows))]
    public void Workflow_PinsEveryActionToACommitSha(string file)
    {
        var unpinned = UsesRegex().Matches(ReadCode(file))
            .Select(match => match.Groups["ref"].Value)
            .Where(reference => !reference.StartsWith("./", StringComparison.Ordinal) && !ShaRegex().IsMatch(reference))
            .ToList();

        Assert.True(unpinned.Count == 0, $"{file}: pin to a 40-character commit SHA: {string.Join(", ", unpinned)}");
    }

    [Theory]
    [MemberData(nameof(Workflows))]
    public void Workflow_DeclaresPermissionsAtTheTop(string file) =>
        Assert.Matches(TopLevelPermissionsRegex(), ReadCode(file));

    [Theory]
    [MemberData(nameof(Workflows))]
    public void Workflow_DoesNotInterpolateUntrustedValuesIntoScripts(string file)
    {
        var offending = RunBlocks(file)
            .SelectMany(block => ExpressionRegex().Matches(block).Select(match => match.Value))
            .Where(expression => !expression.Contains("github.run_number", StringComparison.Ordinal) && IsUntrusted(expression))
            .ToList();

        Assert.True(offending.Count == 0, $"{file}: pass these through env instead of run: {string.Join(", ", offending)}");
    }

    [Fact]
    public void AndroidWorkflow_UsesTheDocumentedTriggers()
    {
        var text = ReadCode("android.yml");

        Assert.Contains("workflow_dispatch", text);
        Assert.Contains("prerelease_tag", text);
        Assert.Contains("android-v*", text);
    }

    [Fact]
    public void AndroidWorkflow_KeepsSecretsOutOfScriptsAndTheKeystoreOutOfTheWorkspace()
    {
        var runLines = RunBlocks("android.yml").SelectMany(block => block.Split('\n')).ToList();

        Assert.DoesNotContain(runLines, line => line.Contains("secrets.", StringComparison.Ordinal));

        var keystoreLines = runLines.Where(line => line.Contains("keystore", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.DoesNotContain(keystoreLines, line => line.Contains("workspace", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(keystoreLines, line => line.Contains("RUNNER_TEMP", StringComparison.Ordinal));

        var text = ReadCode("android.yml");
        Assert.Matches(CleanupAlwaysRegex(), text);
        Assert.DoesNotContain("echo $", text);
        Assert.DoesNotContain("-storepass", text);
    }

    [Fact]
    public void AndroidWorkflow_GrantsWriteAccessOnlyToTheReleaseJob()
    {
        var text = ReadCode("android.yml");
        var releaseStart = text.IndexOf("\n  release:", StringComparison.Ordinal);

        Assert.True(releaseStart > 0, "Job release not found.");
        Assert.DoesNotContain("contents: write", text[..releaseStart]);
        Assert.Contains("contents: write", text[releaseStart..]);
    }

    private static string[] WorkflowFiles() =>
        [.. Directory.EnumerateFiles(_workflowDirectory, "*.yml").Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    private static bool IsUntrusted(string expression) =>
        expression.Contains("github.event", StringComparison.Ordinal)
        || expression.Contains("inputs.", StringComparison.Ordinal)
        || expression.Contains("github.ref", StringComparison.Ordinal)
        || expression.Contains("github.head_ref", StringComparison.Ordinal)
        || expression.Contains("secrets.", StringComparison.Ordinal)
        || expression.Contains("steps.", StringComparison.Ordinal)
        || expression.Contains("needs.", StringComparison.Ordinal);

    private static string ReadCode(string file) =>
        string.Join('\n', File.ReadAllLines(Path.Combine(_workflowDirectory, file)).Where(line => !line.TrimStart().StartsWith('#')));

    private static IEnumerable<string> RunBlocks(string file)
    {
        var lines = File.ReadAllLines(Path.Combine(_workflowDirectory, file));
        for (var index = 0; index < lines.Length; index++)
        {
            var match = RunKeyRegex().Match(lines[index]);
            if (!match.Success)
            {
                continue;
            }

            var indent = match.Groups["indent"].Value.Length;
            var inline = match.Groups["value"].Value.Trim();
            var block = new List<string>();
            if (inline is not ("|" or ">" or "|-" or ">-" or "|+" or ">+" or ""))
            {
                block.Add(inline);
            }

            while (index + 1 < lines.Length && (lines[index + 1].Trim().Length == 0 || LeadingSpaces(lines[index + 1]) > indent))
            {
                block.Add(lines[++index]);
            }

            yield return string.Join('\n', block.Where(line => !line.TrimStart().StartsWith('#')));
        }
    }

    private static int LeadingSpaces(string line) => line.Length - line.TrimStart(' ').Length;

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "HeroPath.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("HeroPath.slnx not found above " + AppContext.BaseDirectory);
    }

    [GeneratedRegex(@"^(?<indent>\s*(?:-\s+)?)run:\s*(?<value>.*)$")]
    private static partial Regex RunKeyRegex();

    [GeneratedRegex(@"\$\{\{.*?\}\}")]
    private static partial Regex ExpressionRegex();

    [GeneratedRegex(@"^\s*-?\s*uses:\s*(?<ref>\S+)", RegexOptions.Multiline)]
    private static partial Regex UsesRegex();

    [GeneratedRegex(@"@[0-9a-f]{40}$")]
    private static partial Regex ShaRegex();

    [GeneratedRegex(@"^permissions:\s*$", RegexOptions.Multiline)]
    private static partial Regex TopLevelPermissionsRegex();

    [GeneratedRegex(@"- name: Delete the decoded keystore\s*\n\s*if: always\(\)")]
    private static partial Regex CleanupAlwaysRegex();
}
