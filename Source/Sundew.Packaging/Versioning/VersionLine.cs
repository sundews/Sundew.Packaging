// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionLine.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

using System;
using global::NuGet.Versioning;

/// <summary>
/// Determines the Major.Minor line that the versioning mode runs over in the version step.
/// </summary>
public static class VersionLine
{
    /// <summary>
    /// Tries to parse a bump. An empty or missing bump is <see cref="VersionBump.None"/>, the parsing ignores case.
    /// </summary>
    /// <param name="bumpText">The bump text.</param>
    /// <param name="bump">The bump.</param>
    /// <returns><c>true</c>, if the bump is none, patch, minor or major, otherwise <c>false</c>.</returns>
    public static bool TryParseBump(string? bumpText, out VersionBump bump)
    {
        bump = VersionBump.None;
        if (string.IsNullOrWhiteSpace(bumpText))
        {
            return true;
        }

        var trimmed = bumpText!.Trim();
        foreach (var value in new[] { VersionBump.None, VersionBump.Patch, VersionBump.Minor, VersionBump.Major })
        {
            if (string.Equals(value.ToString(), trimmed, StringComparison.OrdinalIgnoreCase))
            {
                bump = value;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the version that the versioning mode runs over: line = max(project Major.Minor, bump(base)).
    /// A major bump gives (M+1).0, a minor bump M.(m+1), a patch or no bump M.m of the base. Without a base, the bump applies to the project version.
    /// When the line is the project's own Major.Minor, the project version is used, otherwise Major.Minor.0 of the line with the project's release labels and metadata.
    /// With a base, the result is never lower than the lowest version that the versioning mode turns into a version above the base (see <see cref="GetMinimumVersion"/>),
    /// so the version is above the base even when the feeds of the stage do not contain the base (e.g. the local feed of the stage none).
    /// A hotfix stays on the line of the base: the result is the base with the next patch, with the project's release labels and metadata (see <see cref="PatchStep"/>).
    /// </summary>
    /// <param name="projectVersion">The project version.</param>
    /// <param name="baseVersion">The base version (the last release), or <c>null</c>.</param>
    /// <param name="bump">The bump.</param>
    /// <param name="versioningMode">The versioning mode that runs over the result.</param>
    /// <param name="patchStep">The patch step of <see cref="VersioningMode.AutomaticLatestPatch"/> (1, 10 or 100).</param>
    /// <param name="isHotfix">A value indicating whether the version is a hotfix of the base (needs a base, and only a patch or no bump).</param>
    /// <returns>The version for the versioning mode.</returns>
    public static NuGetVersion GetVersion(NuGetVersion projectVersion, NuGetVersion? baseVersion, VersionBump bump, VersioningMode versioningMode, int patchStep = PatchStep.Default, bool isHotfix = false)
    {
        if (isHotfix)
        {
            if (baseVersion == null)
            {
                throw new ArgumentNullException(nameof(baseVersion), "A hotfix needs a base.");
            }

            if (bump is VersionBump.Minor or VersionBump.Major)
            {
                throw new ArgumentException($"A hotfix can only be a patch: {bump}", nameof(bump));
            }

            var hotfixVersion = GetMinimumVersion(baseVersion, versioningMode, patchStep, true);
            return new NuGetVersion(hotfixVersion.Major, hotfixVersion.Minor, hotfixVersion.Build, hotfixVersion.Revision, projectVersion.ReleaseLabels, projectVersion.Metadata);
        }

        var bumpedFrom = baseVersion ?? projectVersion;
        var (major, minor) = bump switch
        {
            VersionBump.Major => (bumpedFrom.Major + 1, 0),
            VersionBump.Minor => (bumpedFrom.Major, bumpedFrom.Minor + 1),
            _ => (bumpedFrom.Major, bumpedFrom.Minor),
        };

        var lineVersion = major < projectVersion.Major || (major == projectVersion.Major && minor <= projectVersion.Minor)
            ? projectVersion
            : new NuGetVersion(major, minor, 0, 0, projectVersion.ReleaseLabels, projectVersion.Metadata);
        if (baseVersion == null)
        {
            return lineVersion;
        }

        var minimumVersion = GetMinimumVersion(baseVersion, versioningMode, patchStep);
        if (lineVersion.Version >= minimumVersion)
        {
            return lineVersion;
        }

        return new NuGetVersion(minimumVersion.Major, minimumVersion.Minor, minimumVersion.Build, minimumVersion.Revision, projectVersion.ReleaseLabels, projectVersion.Metadata);
    }

    /// <summary>
    /// Gets the lowest version that the versioning mode turns into a version above the base when the feeds do not contain the base:
    /// <see cref="VersioningMode.AlwaysIncrementPatch"/> increments the patch itself, so it is the base,
    /// <see cref="VersioningMode.AutomaticLatestRevision"/> keeps the patch and increments the revision only when the feeds have the patch, so it is the base with the next revision,
    /// <see cref="VersioningMode.AutomaticLatestPatch"/> keeps the patch when the feeds do not have the line, so it is the next ordinary patch after the base (boundary(base), see <see cref="PatchStep"/>),
    /// or the base with the next patch for a hotfix,
    /// the other modes keep the patch when the feeds do not have the line, so it is the base with the next patch.
    /// The numbers of a prerelease base are already above the base, so nothing is incremented for it.
    /// </summary>
    /// <param name="baseVersion">The base version.</param>
    /// <param name="versioningMode">The versioning mode.</param>
    /// <param name="patchStep">The patch step of <see cref="VersioningMode.AutomaticLatestPatch"/> (1, 10 or 100), with 1 the next ordinary patch is the next patch.</param>
    /// <param name="isHotfix">A value indicating whether the version is a hotfix of the base.</param>
    /// <returns>The minimum version.</returns>
    public static Version GetMinimumVersion(NuGetVersion baseVersion, VersioningMode versioningMode, int patchStep = PatchStep.Default, bool isHotfix = false)
    {
        var increment = baseVersion.IsPrerelease ? 0 : 1;
        return versioningMode switch
        {
            VersioningMode.AlwaysIncrementPatch => new Version(baseVersion.Major, baseVersion.Minor, baseVersion.Patch, 0),
            VersioningMode.AutomaticLatestRevision => new Version(baseVersion.Major, baseVersion.Minor, baseVersion.Patch, baseVersion.Revision + increment),
            VersioningMode.AutomaticLatestPatch when !isHotfix && increment > 0 => new Version(baseVersion.Major, baseVersion.Minor, PatchStep.GetBoundary(baseVersion.Patch, patchStep), 0),
            _ => new Version(baseVersion.Major, baseVersion.Minor, baseVersion.Patch + increment, 0),
        };
    }
}
