using System.Reflection;
using System.Runtime.InteropServices;

namespace SelfHosted.AppShell;

public sealed record ApplicationBuildIdentity(string Version, string SourceRevision, string BuildId, string Runtime)
{
    public static ApplicationBuildIdentity FromAssembly(Assembly assembly) => new(
        assembly.GetName().Version?.ToString() ?? "Not recorded",
        Environment.GetEnvironmentVariable("APPLICATION_SOURCE_REVISION") ?? "Not recorded",
        Environment.GetEnvironmentVariable("APPLICATION_BUILD_ID") ?? "Not recorded",
        RuntimeInformation.FrameworkDescription);
}
