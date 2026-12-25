// --------------------------------------------------------------------------------------------------------------------
// <copyright file="FeedVersionCommands.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Sundew.Packaging.Versioning.Commands;

/// <summary>
/// A feed in memory, with the filters of <see cref="LatestPackageVersionCommand"/> and <see cref="PackageExistsCommand"/>.
/// </summary>
internal sealed class FeedVersionCommands(IReadOnlyList<NuGetVersion> versions) : ILatestPackageVersionCommand, IPackageExistsCommand
{
    public Task<NuGetVersion?> GetLatestMajorMinorVersion(string packageId, IReadOnlyList<PackageSource> sources, NuGetVersion nuGetVersion, bool includePatchInMatch, bool allowPrerelease)
    {
        return Task.FromResult(this.GetVersions(nuGetVersion, allowPrerelease).FirstOrDefault(x => !includePatchInMatch || x.Patch == nuGetVersion.Patch));
    }

    public Task<IReadOnlyList<NuGetVersion>> GetMajorMinorVersions(string packageId, IReadOnlyList<PackageSource> sources, NuGetVersion nuGetVersion, bool allowPrerelease)
    {
        return Task.FromResult(this.GetVersions(nuGetVersion, allowPrerelease));
    }

    public Task<bool> ExistsAsync(string packageId, SemanticVersion semanticVersion, IReadOnlyList<PackageSource> packageSources)
    {
        var version = new NuGetVersion(semanticVersion.Major, semanticVersion.Minor, semanticVersion.Patch, semanticVersion.Release);
        return Task.FromResult(versions.Any(x => VersionComparer.VersionRelease.Equals(x, version)));
    }

    private IReadOnlyList<NuGetVersion> GetVersions(NuGetVersion line, bool allowPrerelease)
    {
        return versions
            .Where(x => x.Major == line.Major && x.Minor == line.Minor && (allowPrerelease || !x.IsPrerelease))
            .OrderByDescending(x => x)
            .ToList();
    }
}
