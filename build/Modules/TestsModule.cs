using Build.Helpers;
using Build.Options;

using Microsoft.Extensions.Options;

using ModularPipelines;
using ModularPipelines.Options;

namespace Build.Modules;

[DependsOn<BuildModule>]
public sealed class TestsModule : Module {
    private readonly BuildOptions _options;

    public TestsModule(IOptions<BuildOptions> options) {
        _options = options.Value;
    }

    protected override void Configure(ModuleConfigurationBuilder module) => module
        .WithSkipWhen(GitHubActionsSkip.WhenRunningOnGitHubActions);

    protected override async Task ExecuteAsync(IModuleContext context, CancellationToken cancellationToken) {
        string testProjectPath = Path.Combine(
            _options.TestsDirectory,
            "RevitEngine.UnitTests",
            "RevitEngine.UnitTests.csproj");

        foreach(string revitVersion in _options.RevitVersions) {
            await RunTestsAsync(context, testProjectPath, revitVersion, cancellationToken);
        }
    }

    private async Task RunTestsAsync(
        IModuleContext context,
        string testProjectPath,
        string revitVersion,
        CancellationToken cancellationToken) {
        // Use classic `dotnet test <csproj>` — ModularPipelines DotNetTestOptions
        // maps to MTP `--project` and breaks MSBuild `-p:` properties (MSB1001).
        await context.Shell.RunAsync(
            new CommandLineToolOptions("dotnet") {
                Arguments = [
                    "test",
                    testProjectPath,
                    "--configuration", _options.Configuration,
                    $"-p:RevitVersion={revitVersion}",
                ]
            },
            cancellationToken: cancellationToken);
    }
}
