// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistory.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using global::NuGet.Versioning;
using Sundew.Packaging.Versioning;

/// <summary>
/// What the release tags, the pending markers and the release note trailers of a git repository say about HEAD.
/// </summary>
public sealed class GitReleaseHistory
{
    private const string Separator = " - ";
    private const string NoteSeparator = ", ";

    /// <summary>
    /// Initializes a new instance of the <see cref="GitReleaseHistory"/> class.
    /// </summary>
    /// <param name="baseVersion">The highest stable version of the release tags and pending markers merged into HEAD, or <c>null</c>.</param>
    /// <param name="pendingNotes">The notes of the commits in the history of HEAD that no release tag contains yet.</param>
    /// <param name="releasedLines">The notes of released commits, one line per Major.Minor, newest first.</param>
    /// <param name="unmergedReleases">The stable release tags and pending markers on the Major.Minor line of the base above the base (none of them is merged into HEAD), or <c>null</c> for none.</param>
    /// <param name="takenVersions">The stable versions of all release tags and pending markers, merged into HEAD or not. The base, the unmerged releases and the reserved versions are always added.</param>
    /// <param name="reservedVersions">Those of the taken versions that only have a pending marker, or <c>null</c> for none.</param>
    public GitReleaseHistory(
        NuGetVersion? baseVersion,
        IReadOnlyList<string> pendingNotes,
        IReadOnlyList<ReleaseNotesLine> releasedLines,
        IReadOnlyList<UnmergedRelease>? unmergedReleases = null,
        IReadOnlyList<NuGetVersion>? takenVersions = null,
        IReadOnlyList<NuGetVersion>? reservedVersions = null)
    {
        this.BaseVersion = baseVersion;
        this.PendingNotes = pendingNotes;
        this.ReleasedLines = releasedLines;
        this.UnmergedReleases = unmergedReleases?.OrderByDescending(x => x.Version).ToList() ?? (IReadOnlyList<UnmergedRelease>)Array.Empty<UnmergedRelease>();
        this.ReservedVersions = GetDistinctVersions(reservedVersions ?? Array.Empty<NuGetVersion>());
        this.TakenVersions = GetDistinctVersions((takenVersions ?? Array.Empty<NuGetVersion>())
            .Concat(baseVersion == null ? Array.Empty<NuGetVersion>() : new[] { baseVersion })
            .Concat(this.UnmergedReleases.Select(x => x.Version))
            .Concat(this.ReservedVersions));
    }

    /// <summary>
    /// Gets the highest stable version of the release tags and pending markers merged into HEAD, or <c>null</c> when there is none.
    /// </summary>
    public NuGetVersion? BaseVersion { get; }

    /// <summary>
    /// Gets the notes of the commits in the history of HEAD that no release tag contains yet (oldest first, without duplicates). A pending marker is not a release, so its commits stay pending.
    /// </summary>
    public IReadOnlyList<string> PendingNotes { get; }

    /// <summary>
    /// Gets the notes of the released commits in the history of HEAD, one line per Major.Minor of the lowest release that contains them, newest first.
    /// </summary>
    public IReadOnlyList<ReleaseNotesLine> ReleasedLines { get; }

    /// <summary>
    /// Gets the stable release tags and pending markers on the Major.Minor line of <see cref="BaseVersion"/> above the base, highest first.
    /// None of them is merged into HEAD (the base is the highest merged one): they were released from other branches, e.g. main moved on, or a hotfix of an older release.
    /// </summary>
    public IReadOnlyList<UnmergedRelease> UnmergedReleases { get; }

    /// <summary>
    /// Gets the stable versions of all release tags and pending markers, on any line and merged into HEAD or not, highest first; also when there is no <see cref="BaseVersion"/>.
    /// No new version may take one of them.
    /// </summary>
    public IReadOnlyList<NuGetVersion> TakenVersions { get; }

    /// <summary>
    /// Gets those of the <see cref="TakenVersions"/> that only have a pending marker, highest first: the release is on its way, or it failed.
    /// </summary>
    public IReadOnlyList<NuGetVersion> ReservedVersions { get; }

    /// <summary>
    /// Gets the highest stable release tag or pending marker on the Major.Minor line of <see cref="BaseVersion"/> that is not merged into HEAD, or <c>null</c>.
    /// </summary>
    public UnmergedRelease? HighestUnmergedRelease => this.UnmergedReleases.Count > 0 ? this.UnmergedReleases[0] : null;

    /// <summary>
    /// Gets a value indicating whether there are any notes.
    /// </summary>
    public bool HasNotes => this.PendingNotes.Count > 0 || this.ReleasedLines.Count > 0;

    /// <summary>
    /// Determines whether the version only has a pending marker and no release tag.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns><c>true</c>, if the version is one of the <see cref="ReservedVersions"/>, otherwise <c>false</c>.</returns>
    public bool IsReserved(NuGetVersion version)
    {
        return this.ReservedVersions.Contains(version, VersionComparer.Version);
    }

    /// <summary>
    /// Formats the release notes: one line per Major.Minor, newest first, as <c>M.m - note, note</c>, with the pending notes first, labelled with the line of the version being built.
    /// When the pending version is in the line of a release that already has notes, the pending notes are appended to that line.
    /// </summary>
    /// <param name="pendingVersion">The version being built, or <c>null</c> to label the pending notes with the line of the next patch after <see cref="BaseVersion"/>.</param>
    /// <param name="fallbackPendingLabel">The label of the pending notes when there is neither a pending version nor a base version.</param>
    /// <returns>The release notes, or an empty string when there are none.</returns>
    public string FormatReleaseNotes(NuGetVersion? pendingVersion, string fallbackPendingLabel)
    {
        var lineVersion = pendingVersion ?? this.BaseVersion;
        var lines = new List<(string Label, IReadOnlyList<string> Notes)>();
        var pendingMerged = false;
        foreach (var releasedLine in this.ReleasedLines)
        {
            if (lineVersion != null && releasedLine.Major == lineVersion.Major && releasedLine.Minor == lineVersion.Minor)
            {
                lines.Insert(0, (GetLabel(releasedLine.Major, releasedLine.Minor), releasedLine.Notes.Concat(this.PendingNotes).Distinct(StringComparer.Ordinal).ToList()));
                pendingMerged = true;
                continue;
            }

            lines.Add((GetLabel(releasedLine.Major, releasedLine.Minor), releasedLine.Notes));
        }

        if (!pendingMerged && this.PendingNotes.Count > 0)
        {
            lines.Insert(0, (lineVersion != null ? GetLabel(lineVersion.Major, lineVersion.Minor) : fallbackPendingLabel, this.PendingNotes));
        }

        var stringBuilder = new StringBuilder();
        foreach (var line in lines)
        {
            if (stringBuilder.Length > 0)
            {
                stringBuilder.Append('\n');
            }

            stringBuilder.Append(line.Label).Append(Separator);
            for (var index = 0; index < line.Notes.Count; index++)
            {
                if (index > 0)
                {
                    stringBuilder.Append(NoteSeparator);
                }

                stringBuilder.Append(line.Notes[index]);
            }
        }

        return stringBuilder.ToString();
    }

    /// <summary>
    /// Gets the release that makes HEAD a hotfix of <see cref="BaseVersion"/>: the highest stable release tag or pending marker on the base's line that is not merged into HEAD,
    /// when it is at or above the next ordinary patch after the base (boundary(base)) and HEAD has diverged from it and from every other one from the boundary on.
    /// A release in the room of the base (another hotfix of the base) does not make HEAD a hotfix, and when HEAD is an ancestor of any release from the boundary on, the build is a stale run and no hotfix.
    /// </summary>
    /// <param name="patchStep">The patch step.</param>
    /// <returns>The diverged release, or <c>null</c> when HEAD is not a hotfix (always with step 1, since the room is empty).</returns>
    public UnmergedRelease? GetDivergedRelease(int patchStep)
    {
        if (patchStep <= PatchStep.Default || this.BaseVersion == null)
        {
            return null;
        }

        var boundary = PatchStep.GetBoundary(this.BaseVersion.Patch, patchStep);
        var releasesFromBoundary = this.UnmergedReleases.Where(x => x.Version.Patch >= boundary).ToList();
        return releasesFromBoundary.Any(x => x.ContainsHead) ? null : releasesFromBoundary.FirstOrDefault();
    }

    /// <summary>
    /// Gets the versions of the stable release tags and pending markers in the room of <see cref="BaseVersion"/> (the patches base.Patch+1 .. boundary(base)-1), lowest first.
    /// </summary>
    /// <param name="patchStep">The patch step.</param>
    /// <returns>The versions in the room.</returns>
    public IReadOnlyList<NuGetVersion> GetReleasesInRoom(int patchStep)
    {
        var baseVersion = this.BaseVersion;
        if (baseVersion == null)
        {
            return Array.Empty<NuGetVersion>();
        }

        return this.UnmergedReleases.Select(x => x.Version).Where(x => PatchStep.IsInRoom(x, baseVersion, patchStep)).OrderBy(x => x).ToList();
    }

    private static IReadOnlyList<NuGetVersion> GetDistinctVersions(IEnumerable<NuGetVersion> versions)
    {
        return versions.Distinct<NuGetVersion>(VersionComparer.Version).OrderByDescending(x => x, VersionComparer.Version).ToList();
    }

    private static string GetLabel(int major, int minor)
    {
        return $"{major}.{minor}";
    }
}
