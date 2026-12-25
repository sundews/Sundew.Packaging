// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageVersionerFactory.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.Logging;

/// <summary>
/// Creates the package versioner of the verbs that compute a version.
/// </summary>
public static class PackageVersionerFactory
{
    /// <summary>
    /// Creates a package versioner that gives no version when a source cannot be reached: the tool versions CI builds, where a version that is too low would be published.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <returns>The package versioner.</returns>
    public static IPackageVersioner Create(ILogger logger)
    {
        var nuGetLogger = new NuGetToLoggerAdapter(logger);
        return new PackageVersioner(new PackageExistsCommand(nuGetLogger, logger, true), new LatestPackageVersionCommand(logger, nuGetLogger, true), logger);
    }
}