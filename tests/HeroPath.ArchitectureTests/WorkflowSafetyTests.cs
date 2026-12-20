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
    public void Workflows_ExistAndBothAndroidWorkflowsAreAmongThem()
    {
        Assert.Contains("android.yml", WorkflowFiles());
        Assert.Contains("android-build.yml", WorkflowFiles());
    }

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
        Assert.Contains("android-v*", text);
        Assert.DoesNotContain("prerelease_tag", text);
        Assert.DoesNotContain("inputs", text);
        Assert.DoesNotContain("pull_request", text);
    }

    [Fact]
    public void AndroidWorkflow_UsesRepositorySecrets_AndNoEnvironment_AndOnlyTheBuildJobReadsThem()
    {
        var text = ReadCode("android.yml");

        Assert.DoesNotContain("environment:", text);
        Assert.Contains("secrets.ANDROID_KEYSTORE_BASE64", Job(text, "build"));
        Assert.Contains("secrets.ANDROID_KEY_ALIAS", Job(text, "build"));
        Assert.Contains("secrets.ANDROID_KEYSTORE_PASSWORD", Job(text, "build"));
        Assert.Equal("ubuntu-latest", Regex.Match(Job(text, "build"), @"(?m)^    runs-on:\s*(\S+)").Groups[1].Value);
    }

    [Fact]
    public void AndroidWorkflow_ChecksTheFinalReleaseTagInAJobThatTheBuildNeeds()
    {
        var text = ReadCode("android.yml");
        var guard = Job(text, "guard");
        var build = Job(text, "build");

        Assert.Matches(@"(?m)^    needs:\s*guard\s*$", build);
        Assert.True(text.IndexOf("\n  guard:", StringComparison.Ordinal) < text.IndexOf("\n  build:", StringComparison.Ordinal), "guard must be declared before build.");
        Assert.Contains("compare/main", guard);
        Assert.Contains("ci.yml/runs", guard);
        Assert.DoesNotContain("compare/main", build);
        Assert.DoesNotContain("secrets.", guard);
        Assert.DoesNotContain("secrets.", Job(text, "release"));
        Assert.Contains("contents: write", Job(text, "release"));
        Assert.DoesNotContain("contents: write", guard);
        Assert.DoesNotContain("contents: write", build);
    }

    [Fact]
    public void AndroidWorkflow_ChecksTheTagFormatWithStrictRegexes_AndTheApkForInternet()
    {
        var text = ReadCode("android.yml");

        Assert.Contains("-cnotmatch", text);
        Assert.Contains("android.permission.INTERNET", Job(text, "build"));
        Assert.Contains("aapt2", Job(text, "build"));
        Assert.Contains("isDraft", Job(text, "release"));
    }

    [Fact]
    public void AndroidBuildWorkflow_BuildsWithoutSecretsSigningOrWriteAccess()
    {
        var text = ReadCode("android-build.yml");

        Assert.Contains("pull_request", text);
        Assert.Contains("workflow_dispatch", text);
        Assert.Contains("src/Hosts/HeroPath.Maui/**", text);
        Assert.Contains("net10.0-android", text);
        Assert.Contains("--verify-no-changes", text);
        Assert.DoesNotContain("secrets.", text);
        Assert.DoesNotContain("environment:", text);
        Assert.DoesNotContain("write", text);
        Assert.DoesNotContain("AndroidKeyStore", text);
        Assert.DoesNotContain("AndroidSigning", text);
        Assert.DoesNotContain("tags:", text);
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

    private static string Job(string code, string name)
    {
        var start = code.IndexOf($"\n  {name}:", StringComparison.Ordinal);
        Assert.True(start >= 0, $"Job {name} not found.");
        var next = JobStartRegex().Match(code, start + 1);
        return next.Success ? code[start..next.Index] : code[start..];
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

    [GeneratedRegex(@"\n  [a-z][a-z0-9-]*:[ \t]*\n")]
    private static partial Regex JobStartRegex();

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
