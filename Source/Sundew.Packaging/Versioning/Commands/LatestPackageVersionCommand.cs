// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LatestPackageVersionCommand.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning.Commands;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using global::NuGet.Common;
using global::NuGet.Configuration;
using global::NuGet.Protocol;
using global::NuGet.Protocol.Core.Types;
using global::NuGet.Versioning;
using Sundew.Base.Collections;
using Sundew.Base.Text;

/// <summary>
/// Command to get the latest major minor version of a package.
/// </summary>
/// <seealso cref="Sundew.Packaging.Versioning.Commands.ILatestPackageVersionCommand" />
public class LatestPackageVersionCommand : ILatestPackageVersionCommand
{
    private const string Separator = ", ";
    private const string DeterminingLatestVersionFromSources = "Determining latest version from sources: ";
    private const string DeterminingVersionsFromSources = "Determining the versions of the line from sources: ";
    private readonly ILogger nuGetLogger;
    private readonly Logging.ILogger? logger;
    private readonly SourceReader sourceReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="LatestPackageVersionCommand"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="nuGetLogger">The nu get logger.</param>
    /// <param name="failOnUnreachableSource">if set to <c>true</c> a source that cannot be reached throws a <see cref="VersioningException"/>, because the version could be too low without it.
    /// Otherwise it is only a warning, so that local builds work offline. A source that answers, but is set up wrongly (its address is not a feed or it needs a login), is a warning in both cases.</param>
    public LatestPackageVersionCommand(Logging.ILogger? logger, ILogger nuGetLogger, bool failOnUnreachableSource = false)
    {
        this.nuGetLogger = nuGetLogger;
        this.logger = logger;
        this.sourceReader = new SourceReader(logger, failOnUnreachableSource);
    }

    /// <summary>
    /// Gets the latest major minor version.
    /// </summary>
    /// <param name="packageId">The package identifier.</param>
    /// <param name="sources">The sources.</param>
    /// <param name="nuGetVersion">The nu get version.</param>
    /// <param name="includePatchInMatch">if set to <c>true</c> [include patch in match].</param>
    /// <param name="allowPrerelease">if set to <c>true</c> [allow prerelease].</param>
    /// <returns>The version.</returns>
    public async Task<NuGetVersion?> GetLatestMajorMinorVersion(
        string packageId,
        IReadOnlyList<PackageSource> sources,
        NuGetVersion nuGetVersion,
        bool includePatchInMatch,
        bool allowPrerelease)
    {
        this.logger?.LogInfo(new StringBuilder(DeterminingLatestVersionFromSources).AppendItems(sources, Separator).ToString());
        var latestVersion = (await this.GetAllVersionsAsync(packageId, sources).ConfigureAwait(false))
                .OrderByDescending(x => x)
                .FirstOrDefault(x =>
                    x.Major == nuGetVersion.Major
                    && x.Minor == nuGetVersion.Minor
                    && (x.Patch == nuGetVersion.Patch || !includePatchInMatch)
                    && (!x.IsPrerelease || (allowPrerelease && x.IsPrerelease)));
        if (latestVersion != null)
        {
            this.logger?.LogInfo($"SPP: Found latest version: {latestVersion}");
        }
        else
        {
            this.logger?.LogInfo("SPP: No version found");
        }

        return latestVersion;
    }

    /// <summary>
    /// Gets the versions of the package on the sources with the Major.Minor of the specified version.
    /// </summary>
    /// <param name="packageId">The package identifier.</param>
    /// <param name="sources">The sources.</param>
    /// <param name="nuGetVersion">The version whose Major.Minor the versions must have.</param>
    /// <param name="allowPrerelease">if set to <c>true</c> prereleases are included, otherwise only stable versions.</param>
    /// <returns>An async task with the versions, highest first.</returns>
    public async Task<IReadOnlyList<NuGetVersion>> GetMajorMinorVersions(
        string packageId,
        IReadOnlyList<PackageSource> sources,
        NuGetVersion nuGetVersion,
        bool allowPrerelease)
    {
        this.logger?.LogInfo(new StringBuilder(DeterminingVersionsFromSources).AppendItems(sources, Separator).ToString());
        return (await this.GetAllVersionsAsync(packageId, sources).ConfigureAwait(false))
            .Where(x => x.Major == nuGetVersion.Major && x.Minor == nuGetVersion.Minor && (allowPrerelease || !x.IsPrerelease))
            .Distinct()
            .OrderByDescending(x => x)
            .ToList();
    }

    private async Task<IEnumerable<NuGetVersion>> GetAllVersionsAsync(string packageId, IReadOnlyList<PackageSource> sources)
    {
        var versions = await this.sourceReader.ReadAsync(
            packageId,
            sources,
            async packageSource =>
            {
                var resourceAsync = await Repository.Factory.GetCoreV3(packageSource)
                    .GetResourceAsync<FindPackageByIdResource>(CancellationToken.None).ConfigureAwait(false);
                return await resourceAsync.GetAllVersionsAsync(
                    packageId,
                    new SourceCacheContext { NoCache = true, RefreshMemoryCache = true },
                    this.nuGetLogger,
                    CancellationToken.None).ConfigureAwait(false);
            }).ConfigureAwait(false);
        return versions.SelectMany(x => x ?? Enumerable.Empty<NuGetVersion>());
    }
}