using Unclutter.Core.Abstractions;

namespace Unclutter.Engine.Tests.Fakes;

/// <summary>App packages kept in memory. Removing one takes it out of the list unless a failure is set.</summary>
internal sealed class FakePackageManager : IPackageManager
{
    public List<AppPackage> Packages { get; } = [];

    public List<string> Removed { get; } = [];

    /// <summary>When set, removal fails with this error and the package stays.</summary>
    public string? FailWith { get; set; }

    public IReadOnlyList<AppPackage> GetPackages() => [.. Packages];

    public Task<PackageRemoval> RemoveAsync(string fullName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (FailWith is not null)
        {
            return Task.FromResult(new PackageRemoval(false, FailWith));
        }

        Removed.Add(fullName);
        Packages.RemoveAll(package => package.FullName == fullName);
        return Task.FromResult(new PackageRemoval(true));
    }

    public FakePackageManager Add(
        string family,
        string displayName,
        string publisher = "Contoso Ltd.",
        bool framework = false,
        bool resource = false,
        bool system = false,
        bool external = false)
    {
        Packages.Add(new AppPackage
        {
            FullName = $"{family.Split('_')[0]}_1.0.0.0_x64__{family.Split('_')[^1]}",
            FamilyName = family,
            DisplayName = displayName,
            Publisher = publisher,
            Version = "1.0.0.0",
            InstallLocation = $@"X:\Program Files\WindowsApps\{family.Split('_')[0]}_1.0.0.0_x64__{family.Split('_')[^1]}",
            IsFramework = framework,
            IsResource = resource,
            IsSystem = system,
            IsExternal = external,
        });
        return this;
    }
}
