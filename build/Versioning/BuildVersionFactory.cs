using System.Text.RegularExpressions;
using System.Xml.Linq;

using ModularPipelines.Git;

namespace Build.Versioning;

public sealed partial class BuildVersionFactory {
    private readonly string _prefix;
    private readonly string? _gitHubRef;

    public BuildVersionFactory(string solutionRoot) {
        _prefix = ReadVersion(solutionRoot).Split('-', '+')[0];
        _gitHubRef = Environment.GetEnvironmentVariable("GITHUB_REF");
    }

    public string CreateVersion(GitRepositoryInfo git) {
        string? tagged = TryGetExactTagVersion();
        if(tagged is not null) {
            return tagged;
        }

        string? stage = GetStage(git);

        return stage is null
            ? _prefix
            : $"{_prefix}-{stage}.{git.CommitsOnBranch ?? 0}";
    }
    
    public string CreateFileVersion(GitRepositoryInfo git) {
        return CreateVersion(git).Split('-', '+')[0];
    }

    public string CreateInformationalVersion(GitRepositoryInfo git, string? revitVersion = null) {
        var metadata = new List<string>();

        if(!string.IsNullOrWhiteSpace(revitVersion)) {
            metadata.Add($"revit.{NormalizeRevitVersion(revitVersion)}");
        }

        if(TryGetExactTagVersion() is null && GetStage(git) == "alpha") {
            metadata.Add($"branch.{NormalizeBranch(GetBranch(git))}");
        }

        string hash = git.LastCommitShortSha
                      ?? git.LastCommitSha
                      ?? throw new InvalidOperationException("Git commit hash is unavailable.");

        metadata.Add($"sha.{hash}");

        string version = CreateVersion(git);
        string separator = version.Contains('+') ? "." : "+";

        return version + separator + string.Join(".", metadata);
    }

    public (string Name, string Value)[] PropertiesFor(
        GitRepositoryInfo git,
        string? revitVersion = null) {
        return [
            ("Version", CreateVersion(git)),
            ("FileVersion", CreateFileVersion(git)),
            ("InformationalVersion", CreateInformationalVersion(git, revitVersion)),
            ("IncludeSourceRevisionInInformationalVersion", "false")
        ];
    }

    private string? TryGetExactTagVersion() {
        const string tagPrefix = "refs/tags/";

        if(_gitHubRef?.StartsWith(tagPrefix, StringComparison.Ordinal) != true) {
            return null;
        }

        string tag = _gitHubRef[tagPrefix.Length..].Trim();

        return string.IsNullOrWhiteSpace(tag)
            ? null
            : tag.TrimStart('v', 'V');
    }

    private string? GetStage(GitRepositoryInfo git) {
        return GetBranch(git) switch {
            "main" => null,
            "develop" => "beta",
            _ => "alpha"
        };
    }

    private string GetBranch(GitRepositoryInfo git) {
        const string branchPrefix = "refs/heads/";

        if(_gitHubRef?.StartsWith(branchPrefix, StringComparison.Ordinal) == true) {
            return _gitHubRef[branchPrefix.Length..];
        }

        string branch = Environment.GetEnvironmentVariable("GITHUB_HEAD_REF")
                        ?? git.BranchName
                        ?? "unknown";

        return BranchRegex.Replace(branch, "");
    }

    private static string NormalizeBranch(string branch) {
        string result = NormalizeBranchRegex.Replace(branch, "-").Trim('-');

        return result.Length > 0
            ? result
            : "unknown";
    }

    private static string NormalizeRevitVersion(string version) {
        version = version.Trim();

        if(!IsRevitVersionRegex.IsMatch(version)) {
            throw new ArgumentException($"Invalid Revit version: '{version}'.", nameof(version));
        }

        return version;
    }

    private static string ReadVersion(string solutionRoot) {
        string path = Path.Combine(solutionRoot, "Directory.Build.props");

        string? version = XDocument.Load(path)
            .Descendants("Version")
            .FirstOrDefault()
            ?.Value.Trim();

        if(string.IsNullOrWhiteSpace(version)) {
            throw new InvalidOperationException($"Version was not found in '{path}'.");
        }

        return version;
    }

    [GeneratedRegex(@"^refs/heads/")]
    private static partial Regex BranchRegex { get; }

    [GeneratedRegex(@"[^a-zA-Z0-9-]+")]
    private static partial Regex NormalizeBranchRegex { get; }

    [GeneratedRegex(@"^[0-9]+(\.[0-9]+)*$")]
    private static partial Regex IsRevitVersionRegex { get; }
}
