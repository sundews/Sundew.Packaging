// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageVersioner.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Sundew.Base.Text;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning.Commands;

/// <summary>
/// Determines the next version of a package.
/// </summary>
/// <seealso cref="Sundew.Packaging.Versioning.IPackageVersioner" />
public class PackageVersioner : IPackageVersioner
{
    internal const string PrereleasePackageDateTimeFormat = "yyyyMMdd-HHmmss";
    private const string Dash = "-";
    private static readonly Regex PrefixPostfixReplacement = new(@"[^0-9A-Za-z-\.]");
    private static readonly Regex RemoveDuplicates = new(@"\.\.+|\-\-+");
    private static readonly string[] VersionFormatNames = new[] { "Major", "Minor", "Patch", "Revision" };
    private static readonly string[] MetadataAndPrereleaseFormatNames = new[] { "Stage", "DateTime", "DateTimeValue", "Prefix", "Postfix", "Metadata", "Parameter" };
    private readonly IPackageExistsCommand packageExistsCommand;
    private readonly ILatestPackageVersionCommand latestPackageVersionCommand;
    private readonly Versioning.Logging.ILogger logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="PackageVersioner"/> class.
    /// </summary>
    /// <param name="packageExistsCommand">The package exists command.</param>
    /// <param name="latestPackageVersionCommand">The latest package version command.</param>
    /// <param name="logger">The logger.</param>
    public PackageVersioner(
        IPackageExistsCommand packageExistsCommand,
        ILatestPackageVersionCommand latestPackageVersionCommand,
        Versioning.Logging.ILogger logger)
    {
        this.packageExistsCommand = packageExistsCommand;
        this.latestPackageVersionCommand = latestPackageVersionCommand;
        this.logger = logger;
    }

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
    /// <returns>The version.</returns>
    /// <exception cref="VersioningException">A hotfix is refused, because its room is taken or full, it has no stable base, or it has a version format.</exception>
    public NuGetVersion GetVersion(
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
        IReadOnlyList<NuGetVersion>? reservedVersions = null)
    {
        if (!PatchStep.IsValid(patchStep))
        {
            throw new ArgumentOutOfRangeException(nameof(patchStep), patchStep, $"The patch step must be {PatchStep.ValidStepsText}.");
        }

        if (!forceVersion.IsNullOrEmpty())
        {
            var versionFormatter = NamedFormatString.Create(forceVersion, VersionFormatNames);
            if (NuGetVersion.TryParse(versionFormatter.Format(nuGetVersion.Major, nuGetVersion.Minor, nuGetVersion.Patch, nuGetVersion.Revision), out NuGetVersion? forcedVersion))
            {
                this.logger.LogImportant($"SPP: Forced version to: {forcedVersion}");
                return forcedVersion;
            }
        }

        if (isHotfix && !versionFormat.IsNullOrEmpty())
        {
            throw new VersioningException($"A hotfix cannot use a version format, which versions as {VersioningMode.NoChange}: {versionFormat}.");
        }

        if (!versionFormat.IsNullOrEmpty())
        {
            var versionFormatter = NamedFormatString.Create(versionFormat, VersionFormatNames);
            if (NuGetVersion.TryParse(versionFormatter.Format(nuGetVersion.Major, nuGetVersion.Minor, nuGetVersion.Patch, nuGetVersion.Revision), out NuGetVersion? formattedNuGetVersion))
            {
                nuGetVersion = formattedNuGetVersion;
                versioningMode = VersioningMode.NoChange;
                this.logger.LogImportant($"SPP: Formatted version to: {nuGetVersion}");
            }
        }

        metadata = !nuGetVersion.Metadata.IsNullOrEmpty() ? nuGetVersion.Metadata : metadata ?? string.Empty;
        var versionMetadata = this.GetMetadata(metadata, metadataFormat, selectedSource, buildDateTime, parameter);
        return versioningMode switch
        {
            VersioningMode.AutomaticLatestPatch when isHotfix => this.GetHotfixVersion(buildDateTime, packageId, selectedSource, latestVersionSources, metadata, parameter, versionMetadata, releasedVersion, patchStep, takenVersions, reservedVersions),
            VersioningMode.AutomaticLatestPatch => this.GetAutomaticLatestPatchVersion(buildDateTime, packageId, nuGetVersion, selectedSource, latestVersionSources, metadata, parameter, versionMetadata, releasedVersion, patchStep, takenVersions, reservedVersions),
            VersioningMode.AutomaticLatestRevision => this.GetAutomaticLatestRevisionVersion(buildDateTime, packageId, nuGetVersion, selectedSource, latestVersionSources, metadata, parameter, versionMetadata, releasedVersion, takenVersions, reservedVersions),
            VersioningMode.IncrementPatchIfStableExistForPrerelease => this.GetIncrementPatchIfStableExistForPrereleaseVersion(buildDateTime, packageId, nuGetVersion, selectedSource, latestVersionSources, metadata, parameter, versionMetadata, takenVersions, reservedVersions),
            VersioningMode.AlwaysIncrementPatch => this.GetIncrementPatchVersion(buildDateTime, nuGetVersion, selectedSource, metadata, parameter, versionMetadata),
            VersioningMode.NoChange => this.GetNoChangeVersion(buildDateTime, nuGetVersion, selectedSource, metadata, parameter, versionMetadata),
            _ => throw new ArgumentOutOfRangeException(nameof(versioningMode), versioningMode, $"Unsupported versioning mode: {versioningMode}"),
        };
    }

    private static NuGetVersion? GetLatestVersion(NuGetVersion? latestVersion, NuGetVersion? releasedVersion, NuGetVersion nuGetVersion, bool includePatchInMatch)
    {
        if (releasedVersion == null
            || releasedVersion.IsPrerelease
            || releasedVersion.Major != nuGetVersion.Major
            || releasedVersion.Minor != nuGetVersion.Minor
            || (includePatchInMatch && releasedVersion.Patch != nuGetVersion.Patch))
        {
            return latestVersion;
        }

        return latestVersion == null || releasedVersion.Version > latestVersion.Version ? releasedVersion : latestVersion;
    }

    private static bool IsReserved(NuGetVersion version, IReadOnlyList<NuGetVersion>? reservedVersions)
    {
        return reservedVersions?.Contains(version, VersionComparer.Version) == true;
    }

    private NuGetVersion? GetLatestVersion(
        NuGetVersion? latestFeedVersion,
        NuGetVersion? releasedVersion,
        IReadOnlyList<NuGetVersion>? takenVersions,
        IReadOnlyList<NuGetVersion>? reservedVersions,
        NuGetVersion nuGetVersion,
        bool includePatchInMatch)
    {
        var latestReleasedVersion = GetLatestVersion(latestFeedVersion, releasedVersion, nuGetVersion, includePatchInMatch);
        var latestVersion = (takenVersions ?? Array.Empty<NuGetVersion>()).Aggregate(
            latestReleasedVersion,
            (latest, takenVersion) => GetLatestVersion(latest, takenVersion, nuGetVersion, includePatchInMatch));
        if (latestVersion != null && !ReferenceEquals(latestVersion, latestReleasedVersion))
        {
            this.LogTakenVersion(latestVersion, reservedVersions);
        }

        return latestVersion;
    }

    /// <summary>
    /// Says which version of a release tag or pending marker decided the number, since neither the feeds nor the base explain it.
    /// </summary>
    private void LogTakenVersion(NuGetVersion takenVersion, IReadOnlyList<NuGetVersion>? reservedVersions)
    {
        this.logger.LogInfo($"SPP: Versioning above {takenVersion.ToNormalizedString()}, which is {(IsReserved(takenVersion, reservedVersions) ? "reserved by a pending marker" : "taken by a release tag")}");
    }

    private NuGetVersion GetAutomaticLatestPatchVersion(
        DateTime buildDateTime,
        string packageId,
        NuGetVersion nugetVersion,
        SelectedStage selectedSource,
        IReadOnlyList<PackageSource> latestVersionSources,
        string metadata,
        string parameter,
        string versionMetadata,
        NuGetVersion? releasedVersion,
        int patchStep,
        IReadOnlyList<NuGetVersion>? takenVersions,
        IReadOnlyList<NuGetVersion>? reservedVersions)
    {
        var latestVersionTask = this.latestPackageVersionCommand.GetLatestMajorMinorVersion(packageId, latestVersionSources, nugetVersion, false, false);
        latestVersionTask.Wait();
        var latestVersion = this.GetLatestVersion(latestVersionTask.Result, releasedVersion, takenVersions, reservedVersions, nugetVersion, false);
        var patch = latestVersion == null ? nugetVersion.Patch : PatchStep.GetBoundary(latestVersion.Patch, patchStep);
        latestVersion ??= nugetVersion;
        if (selectedSource.IsStableRelease)
        {
            return new NuGetVersion(latestVersion.Major, latestVersion.Minor, patch, default(string), versionMetadata);
        }

        return new NuGetVersion(latestVersion.Major, latestVersion.Minor, patch, this.GetPrereleasePostfix(buildDateTime, selectedSource, metadata, parameter), versionMetadata);
    }

    private NuGetVersion GetHotfixVersion(
        DateTime buildDateTime,
        string packageId,
        SelectedStage selectedSource,
        IReadOnlyList<PackageSource> latestVersionSources,
        string metadata,
        string parameter,
        string versionMetadata,
        NuGetVersion? baseVersion,
        int patchStep,
        IReadOnlyList<NuGetVersion>? takenVersions,
        IReadOnlyList<NuGetVersion>? reservedVersions)
    {
        if (baseVersion == null || baseVersion.IsPrerelease)
        {
            throw new VersioningException($"A hotfix needs a stable base, the release it fixes: {(baseVersion == null ? "none" : baseVersion.ToNormalizedString())}.");
        }

        var hotfixPatch = baseVersion.Patch + 1;
        if (hotfixPatch >= PatchStep.GetBoundary(baseVersion.Patch, patchStep))
        {
            throw new VersioningException(
                $"No hotfix of {baseVersion} is possible with patch step {patchStep}: its room is full, {baseVersion.Major}.{baseVersion.Minor}.{hotfixPatch} is the next ordinary patch. {Hotfix.RoomAdvice}");
        }

        var feedVersionsTask = this.latestPackageVersionCommand.GetMajorMinorVersions(packageId, latestVersionSources, baseVersion, false);
        feedVersionsTask.Wait();
        var versionsInRoom = (feedVersionsTask.Result ?? Array.Empty<NuGetVersion>())
            .Concat(takenVersions ?? Array.Empty<NuGetVersion>())
            .Where(x => !x.IsPrerelease && PatchStep.IsInRoom(x, baseVersion, patchStep))
            .Select(x => x.ToNormalizedString())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(NuGetVersion.Parse)
            .OrderBy(x => x)
            .ToList();
        if (versionsInRoom.Count > 0)
        {
            var versionTexts = versionsInRoom.Select(x => x.ToNormalizedString() + (IsReserved(x, reservedVersions) ? " (reserved by a pending marker)" : string.Empty));
            throw new VersioningException(
                $"A hotfix of {baseVersion} is refused: {string.Join(", ", versionTexts)} already {(versionsInRoom.Count == 1 ? "is" : "are")} in its room ({Hotfix.GetRoomText(baseVersion, patchStep)}): {baseVersion} already has a hotfix. {Hotfix.RoomAdvice}");
        }

        this.logger.LogImportant($"SPP: {Hotfix.GetDescription(baseVersion, patchStep, null)}: {baseVersion.Major}.{baseVersion.Minor}.{hotfixPatch}");
        if (selectedSource.IsStableRelease)
        {
            return new NuGetVersion(baseVersion.Major, baseVersion.Minor, hotfixPatch, default(string), versionMetadata);
        }

        return new NuGetVersion(baseVersion.Major, baseVersion.Minor, hotfixPatch, this.GetPrereleasePostfix(buildDateTime, selectedSource, metadata, parameter), versionMetadata);
    }

    private NuGetVersion GetAutomaticLatestRevisionVersion(
        DateTime buildDateTime,
        string packageId,
        NuGetVersion nugetVersion,
        SelectedStage selectedSource,
        IReadOnlyList<PackageSource> latestVersionSources,
        string metadata,
        string parameter,
        string versionMetadata,
        NuGetVersion? releasedVersion,
        IReadOnlyList<NuGetVersion>? takenVersions,
        IReadOnlyList<NuGetVersion>? reservedVersions)
    {
        var latestVersionTask = this.latestPackageVersionCommand.GetLatestMajorMinorVersion(packageId, latestVersionSources, nugetVersion, true, false);
        latestVersionTask.Wait();
        var latestVersion = this.GetLatestVersion(latestVersionTask.Result, releasedVersion, takenVersions, reservedVersions, nugetVersion, true);
        var revisionIncrement = 1;
        if (latestVersion == null)
        {
            revisionIncrement = 0;
            latestVersion = nugetVersion;
        }

        if (selectedSource.IsStableRelease)
        {
            return new NuGetVersion(latestVersion.Major, latestVersion.Minor, latestVersion.Patch, latestVersion.Revision + revisionIncrement, default(IEnumerable<string>), versionMetadata);
        }

        return new NuGetVersion(latestVersion.Major, latestVersion.Minor, latestVersion.Patch, latestVersion.Revision + revisionIncrement, this.GetPrereleasePostfix(buildDateTime, selectedSource, metadata, parameter), versionMetadata);
    }

    private NuGetVersion GetIncrementPatchIfStableExistForPrereleaseVersion(
        DateTime buildDateTime,
        string packageId,
        NuGetVersion nugetVersion,
        SelectedStage selectedSource,
        IReadOnlyList<PackageSource> latestVersionSources,
        string metadata,
        string parameter,
        string versionMetadata,
        IReadOnlyList<NuGetVersion>? takenVersions,
        IReadOnlyList<NuGetVersion>? reservedVersions)
    {
        if (selectedSource.IsStableRelease)
        {
            return new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch, default(string), versionMetadata);
        }

        var packageExistsTask = this.packageExistsCommand.ExistsAsync(packageId, nugetVersion, latestVersionSources);
        packageExistsTask.Wait();
        var exists = packageExistsTask.Result;
        var stableVersion = new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch);
        if (!exists && takenVersions?.Contains(stableVersion, VersionComparer.Version) == true)
        {
            exists = true;
            this.LogTakenVersion(stableVersion, reservedVersions);
        }

        return new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch + (exists ? 1 : 0), this.GetPrereleasePostfix(buildDateTime, selectedSource, metadata, parameter), versionMetadata);
    }

    private NuGetVersion GetIncrementPatchVersion(DateTime buildDateTime, NuGetVersion nugetVersion, SelectedStage selectedSource, string metadata, string parameter, string versionMetadata)
    {
        if (selectedSource.IsStableRelease)
        {
            return new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch + 1, default(string), versionMetadata);
        }

        return new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch + 1, this.GetPrereleasePostfix(buildDateTime, selectedSource, metadata, parameter), versionMetadata);
    }

    private NuGetVersion GetNoChangeVersion(DateTime buildDateTime, NuGetVersion nugetVersion, SelectedStage selectedSource, string metadata, string parameter, string versionMetadata)
    {
        if (selectedSource.IsStableRelease)
        {
            return new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch, nugetVersion.Revision, default(IEnumerable<string>), versionMetadata);
        }

        return new NuGetVersion(nugetVersion.Major, nugetVersion.Minor, nugetVersion.Patch, nugetVersion.Revision, this.GetPrereleasePostfix(buildDateTime, selectedSource, metadata, parameter), versionMetadata);
    }

    private string GetMetadata(string metadata, string? metadataFormat, SelectedStage selectedSource, DateTime dateTime, string parameter)
    {
        if (!metadataFormat.IsNullOrEmpty())
        {
            var metadataFormatter = NamedFormatString.Create(metadataFormat, MetadataAndPrereleaseFormatNames);
            return RemoveDuplicates.Replace(
                metadataFormatter.Format(selectedSource.VersionStageName, dateTime.ToString(PrereleasePackageDateTimeFormat), dateTime, selectedSource.PackagePrefix, selectedSource.PackagePostfix, metadata, parameter),
                match => match.Value[0].ToString()).Trim('-');
        }

        return metadata;
    }

    private string GetPrereleasePostfix(DateTime dateTime, SelectedStage selectedSource, string metadata, string parameter)
    {
        if (!string.IsNullOrEmpty(selectedSource.PrereleaseFormat) && selectedSource.PrereleaseFormat != null)
        {
            var prereleaseFormatter = NamedFormatString.Create(selectedSource.PrereleaseFormat, MetadataAndPrereleaseFormatNames);
            return RemoveDuplicates.Replace(
                prereleaseFormatter.Format(selectedSource.VersionStageName, dateTime.ToString(PrereleasePackageDateTimeFormat), dateTime, selectedSource.PackagePrefix, selectedSource.PackagePostfix, metadata, parameter),
                match => match.Value[0].ToString()).Trim('-');
        }

        var stringBuilder = new StringBuilder();
        if (!string.IsNullOrEmpty(selectedSource.PackagePrefix))
        {
            stringBuilder.Append(selectedSource.PackagePrefix).Append('-');
        }

        stringBuilder.Append('u');
        stringBuilder.Append(dateTime.ToString(PrereleasePackageDateTimeFormat));
        if (!string.IsNullOrEmpty(selectedSource.VersionStageName))
        {
            stringBuilder.Append('-').Append(selectedSource.VersionStageName);
        }

        if (!string.IsNullOrEmpty(selectedSource.PackagePostfix))
        {
            stringBuilder.Append('-').Append(selectedSource.PackagePostfix);
        }

        return PrefixPostfixReplacement.Replace(stringBuilder.ToString(), Dash).Trim('-');
    }
}