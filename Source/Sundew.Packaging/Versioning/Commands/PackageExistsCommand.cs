// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageExistsCommand.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning.Commands;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::NuGet.Common;
using global::NuGet.Configuration;
using global::NuGet.Protocol;
using global::NuGet.Protocol.Core.Types;
using global::NuGet.Versioning;
using Sundew.Base.Collections;

/// <summary>
/// A command that tests if a package exists.
/// </summary>
/// <seealso cref="Sundew.Packaging.Versioning.Commands.IPackageExistsCommand" />
public class PackageExistsCommand : IPackageExistsCommand
{
    private readonly ILogger logger;
    private readonly SourceReader sourceReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="PackageExistsCommand"/> class.
    /// </summary>
    /// <param name="logger">The NuGet logger.</param>
    /// <param name="versioningLogger">The logger for the sources that cannot be read.</param>
    /// <param name="failOnUnreachableSource">if set to <c>true</c> a source that cannot be reached throws a <see cref="VersioningException"/>, otherwise it is a warning, as in <see cref="LatestPackageVersionCommand"/>.</param>
    public PackageExistsCommand(ILogger logger, Logging.ILogger? versioningLogger = null, bool failOnUnreachableSource = false)
    {
        this.logger = logger;
        this.sourceReader = new SourceReader(versioningLogger, failOnUnreachableSource);
    }

    /// <summary>
    /// Checks if the specified package exists.
    /// </summary>
    /// <param name="packageId">The package identifier.</param>
    /// <param name="semanticVersion">The semantic version.</param>
    /// <param name="packageSources">The package sources.</param>
    /// <returns>An async task with a value indicating whether the package exists.</returns>
    /// <exception cref="VersioningException">A source could not be reached and must be.</exception>
    public async Task<bool> ExistsAsync(string packageId, SemanticVersion semanticVersion, IReadOnlyList<PackageSource> packageSources)
    {
        return (await this.sourceReader.ReadAsync(
            packageId,
            packageSources,
            async x =>
            {
                var resourceAsync = await Repository.Factory.GetCoreV3(x)
                    .GetResourceAsync<FindPackageByIdResource>(CancellationToken.None).ConfigureAwait(false);
                if (resourceAsync != null)
                {
                    return await resourceAsync.DoesPackageExistAsync(
                        packageId,
                        new NuGetVersion(semanticVersion.Major, semanticVersion.Minor, semanticVersion.Patch, semanticVersion.Release),
                        new NullSourceCacheContext(),
                        this.logger,
                        CancellationToken.None).ConfigureAwait(false);
                }

                throw new NotSupportedException($"{nameof(RemoteV3FindPackageByIdResource)} not supported.");
            }).ConfigureAwait(false)).Any(x => x);
    }
}