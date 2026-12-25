// --------------------------------------------------------------------------------------------------------------------
// <copyright file="IPackageVersioner.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

using System;
using System.Collections.Generic;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Sundew.Packaging.Staging;

/// <summary>
/// Interface for versioning a package.
/// </summary>
public interface IPackageVersioner
{
    /// <summary>
    /// Gets the version.
    /// </summary>
    /// <param name="packageId">The package identifier.</param>
    /// <param name="nuGetVersion">The nu get version.</param>
    /// <param name="versionFormat">The version format.</param>
    /// <param name="forceVersion">The force version.</param>
    /// <param name="versioningMode">The versioning mode.</param>
    /// <param name="selectedSource">The selected source.</param>
    /// <param name="latestVersionSources">The latest version sources.</param>
    /// <param name="buildDateTime">The build date time.</param>
    /// <param name="metadata">The metadata.</param>
    /// <param name="metadataFormat">The metadata format.</param>
    /// <param name="parameter">The parameter.</param>
    /// <param name="releasedVersion">A version known to be released (e.g. from a release tag), which counts for the automatic modes as if the feeds contained it, or <c>null</c>.</param>
    /// <param name="patchStep">The step in which <see cref="VersioningMode.AutomaticLatestPatch"/> counts ordinary patches: 1, 10 or 100 (see <see cref="PatchStep"/>). The other modes ignore it.</param>
    /// <param name="isHotfix">A value indicating whether the version is a hotfix of <paramref name="releasedVersion"/>: its next patch, refused when a stable version already is in its room.</param>
    /// <param name="takenVersions">The stable versions known to be taken (e.g. all release tags and pending markers, merged into HEAD or not), or <c>null</c>.
    /// They count for the automatic modes and for <see cref="VersioningMode.IncrementPatchIfStableExistForPrerelease"/> as if the feeds contained them, and a hotfix must not find one in its room.</param>
    /// <param name="reservedVersions">Those of the taken versions that are only reserved by a pending marker, which the messages then say, or <c>null</c>.</param>
    /// <returns>The semantic version.</returns>
    /// <exception cref="VersioningException">A hotfix is refused, because its room is taken or full, it has no stable base, or it has a version format, or a source could not be reached.</exception>
    NuGetVersion GetVersion(
        string packageId,
        NuGetVersion nuGetVersion,
        string? versionFormat,
        string? forceVersion,
        VersioningMode versioningMode,
        SelectedStage selectedSource,
        IReadOnlyList<PackageSource> latestVersionSources,
        DateTime buildDateTime,
        string? metadata,
        string? metadataFormat,
        string parameter,
        NuGetVersion? releasedVersion = null,
        int patchStep = PatchStep.Default,
        bool isHotfix = false,
        IReadOnlyList<NuGetVersion>? takenVersions = null,
        IReadOnlyList<NuGetVersion>? reservedVersions = null);
}