using ModularPipelines;

namespace Build.Helpers;

internal static class GitHubActionsSkip {
    public static SkipDecision WhenRunningOnGitHubActions(IModuleContext context) {
        return context.Environment.BuildSystem.Is(BuildSystem.GitHubActions)
            ? SkipDecision.Skip("Requires installed Autodesk Revit; skipped on GitHub Actions.")
            : SkipDecision.DoNotSkip;
    }
}
