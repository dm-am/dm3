using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using DM.Testing;
using Xunit;

namespace DM.Architecture.Tests;

/// <remarks>
/// Bun installs the packages of the client and runs its tools, Node runs the scripts of the repository
/// and the tools once bunfig.toml puts them back, each at one exact patch. package.json is the source;
/// the workflows and the Dockerfile are held to it.
/// </remarks>
public class FrontendToolchainShould
{
    private static readonly Regex NodeVersion = new(
        @"node-version:\s*'?(?<version>[^'\s]+)'?", RegexOptions.Compiled);

    private static readonly Regex NodeImage = new(
        @"FROM\s+node:(?<version>[0-9][^\s-]*)", RegexOptions.Compiled);

    private static readonly Regex BunVersion = new(
        @"bun-version:\s*'?(?<version>[^'\s]+)'?", RegexOptions.Compiled);

    private static readonly Regex BunImage = new(
        @"FROM\s+oven/bun:(?<version>[0-9][^\s-]*)", RegexOptions.Compiled);

    private static readonly Regex BunAction = new(@"uses:\s*oven-sh/setup-bun@", RegexOptions.Compiled);

    private static readonly Regex PastTheSwitch = new(
        @"\bbunx\b|\bbun x\b|node_modules/\.bin/", RegexOptions.Compiled);

    private static readonly Regex ExactVersion = new(@"^[0-9]+\.[0-9]+\.[0-9]+$", RegexOptions.Compiled);

    private static readonly string[] LocksOfOtherManagers =
        ["package-lock.json", "npm-shrinkwrap.json", "yarn.lock", "pnpm-lock.yaml", "bun.lockb"];

    private static string ClientPath(string file) =>
        Path.Combine(RepositoryLayout.Root, "src", "DM.Web.Client", file);

    private static IEnumerable<(string Where, string Text)> Workflows() => Directory
        .EnumerateFiles(Path.Combine(RepositoryLayout.Root, ".github", "workflows"), "*.yml")
        .Select(file => ($".github/workflows/{Path.GetFileName(file)}", File.ReadAllText(file)));

    /// <summary>Holds every version the workflows and the Dockerfile install to the one package.json pins.</summary>
    private static void HoldToThePin(string tool, string pinned, Regex inWorkflow, Regex inDockerfile)
    {
        // A range accepts every patch of the major, so each machine runs another one.
        ExactVersion.IsMatch(pinned).Should().BeTrue(
            $"package.json pins {tool} to the patch, and \"{pinned}\" lets every machine pick its own");

        var declarations = Workflows()
            .SelectMany(workflow => inWorkflow.Matches(workflow.Text)
                .Select(match => (workflow.Where, Version: match.Groups["version"].Value)))
            .Concat(inDockerfile.Matches(File.ReadAllText(ClientPath("Dockerfile")))
                .Select(match => (Where: "src/DM.Web.Client/Dockerfile", Version: match.Groups["version"].Value)))
            .ToList();

        // Each source named separately: a rule that stops matching passes in silence.
        declarations.Should().Contain(
            declaration => declaration.Where.StartsWith(".github/", StringComparison.Ordinal),
            $"the workflows install {tool} before they touch the lock file");
        declarations.Should().Contain(
            declaration => declaration.Where.EndsWith("Dockerfile", StringComparison.Ordinal),
            $"the SPA image takes {tool} from its official image");

        var divergent = declarations
            .Where(declaration => declaration.Version != pinned)
            .Select(declaration => $"{declaration.Where}: {declaration.Version}")
            .Distinct()
            .OrderBy(offender => offender, StringComparer.Ordinal)
            .ToArray();

        // Joined, so the message names every place that has drifted.
        string.Join("; ", divergent).Should().BeEmpty(
            $"package.json pins {tool} {pinned}, and these install another one, so what passed on " +
            "one machine was checked by other tools on the next");
    }

    [Fact]
    public void InstallTheSameNodeEverywhereItIsInstalled()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(ClientPath("package.json")));

        manifest.RootElement.TryGetProperty("engines", out var engines).Should().BeTrue(
            "package.json is where the version of the toolchain is decided; without engines " +
            "nothing in this repository names a Node at all");

        HoldToThePin("Node", engines.GetProperty("node").GetString()!, NodeVersion, NodeImage);
    }

    [Fact]
    public void InstallTheSameBunEverywhereItIsInstalled()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(ClientPath("package.json")));

        manifest.RootElement.TryGetProperty("packageManager", out var manager).Should().BeTrue(
            "packageManager is the one field that names the Bun that reads bun.lock");

        const string prefix = "bun@";
        var named = manager.GetString()!;
        named.Should().StartWith(prefix, "Bun installs the packages of the client");

        HoldToThePin("Bun", named[prefix.Length..], BunVersion, BunImage);

        // Without the input the action looks for a package.json in the root, finds none and
        // installs the latest release.
        var unpinned = Workflows()
            .Where(workflow => BunAction.Count(workflow.Text) != BunVersion.Count(workflow.Text))
            .Select(workflow => workflow.Where);

        string.Join("; ", unpinned).Should().BeEmpty("every step that installs Bun names its version");
    }

    /// <remarks>
    /// The runtime of the tools is one line of bunfig.toml, and it reaches only what `bun run` starts: bunx does
    /// not read it, and a path into node_modules/.bin takes the runtime its shebang names.
    /// </remarks>
    [Fact]
    public void StartEveryToolThroughBunRun()
    {
        var callers = Workflows()
            .Concat(new[] { "scripts/gates.sh", "scripts/hooks/pre-push" }
                .Select(file => (file, File.ReadAllText(Path.Combine(RepositoryLayout.Root, file)))))
            .Concat(new[] { "package.json", "playwright.config.ts", "Dockerfile" }
                .Select(file => ($"src/DM.Web.Client/{file}", File.ReadAllText(ClientPath(file)))))
            .Append((".claude/launch.json", PreviewCommands()));

        var past = callers
            .SelectMany(caller => PastTheSwitch.Matches(caller.Item2).Select(match => $"{caller.Item1}: {match.Value}"))
            .Distinct();

        string.Join("; ", past).Should().BeEmpty(
            "a tool started past bun run stays on its runtime when bunfig.toml changes it");
    }

    /// <summary>The commands of .claude/launch.json, a line each: there the words of one stand in a list.</summary>
    private static string PreviewCommands()
    {
        using var launch = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(RepositoryLayout.Root, ".claude", "launch.json")));

        return string.Join('\n', launch.RootElement.GetProperty("configurations").EnumerateArray()
            .Select(configuration => string.Join(' ', configuration.GetProperty("runtimeArgs").EnumerateArray()
                .Select(word => word.GetString())
                .Prepend(configuration.GetProperty("runtimeExecutable").GetString()))));
    }

    /// <remarks>
    /// `bun ci` fails on a lock file that disagrees with package.json, and with no lock file at all
    /// it installs whatever the registry holds and exits with 0, so that the file is there is held here.
    /// </remarks>
    [Fact]
    public void LockThePackagesInOneFile()
    {
        File.Exists(ClientPath("bun.lock")).Should().BeTrue(
            "without it every install picks its own versions, and bun ci does not complain");

        string.Join("; ", LocksOfOtherManagers.Where(file => File.Exists(ClientPath(file)))).Should().BeEmpty(
            "a second lock file names versions nothing installs");
    }

    /// <remarks>
    /// `bun ci` lets a package moved from one group to the other pass, and `bun audit --omit=dev` takes the
    /// groups from the lock file: a package moved to production by hand would never be audited.
    /// </remarks>
    [Theory]
    [InlineData("dependencies")]
    [InlineData("devDependencies")]
    [InlineData("overrides")]
    public void NameInTheLockFileWhatPackageJsonNames(string group)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(ClientPath("package.json")));
        // bun.lock is JSON with trailing commas.
        using var lockFile = JsonDocument.Parse(
            File.ReadAllText(ClientPath("bun.lock")), new JsonDocumentOptions { AllowTrailingCommas = true });
        var locked = group == "overrides"
            ? lockFile.RootElement
            : lockFile.RootElement.GetProperty("workspaces").GetProperty(string.Empty);

        Ranges(locked, group).Should().BeEquivalentTo(Ranges(manifest.RootElement, group),
            "bun install writes both files, and an edit by hand of one of them leaves the other behind");
    }

    private static Dictionary<string, string?> Ranges(JsonElement source, string group) =>
        source.TryGetProperty(group, out var ranges)
            ? ranges.EnumerateObject().ToDictionary(range => range.Name, range => range.Value.GetString())
            : [];
}
