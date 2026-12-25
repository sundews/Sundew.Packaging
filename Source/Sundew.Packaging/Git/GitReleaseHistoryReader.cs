// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistoryReader.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using global::NuGet.Versioning;
using Sundew.Base;

/// <summary>
/// Reads the release history of HEAD with one git process: the release tags, the pending markers and the release note trailers.
/// </summary>
/// <remarks>
/// <c>git log --topo-order HEAD --tags=&lt;glob&gt; --glob=&lt;marker glob&gt;</c> lists the history of HEAD, of every release tag and of every pending marker with the parents, the tags, the markers and the trailer values of each commit,
/// children before parents. One pass over that list gives, for each commit, the lowest stable release tag that contains it (the release that shipped it first)
/// and whether HEAD contains it. This is what <c>git tag --contains &lt;sha&gt; --list &lt;glob&gt;</c> for each noted commit and <c>git tag --merged HEAD --list &lt;glob&gt;</c> would give.
/// The same list also tells, for each release tag that HEAD does not contain, whether HEAD is an ancestor of it, as <c>git merge-base --is-ancestor HEAD &lt;tag&gt;</c> would.
/// A pending marker (see <see cref="ReleaseTagFormat"/>) counts as a release tag for the base and the unmerged releases, but it does not release a commit: the notes follow the tags only.
/// A marker whose version has a release tag, on any commit, is left over from a completed release: only the tag counts then.
/// </remarks>
public sealed class GitReleaseHistoryReader
{
    /// <summary>
    /// The default trailer name.
    /// </summary>
    public const string DefaultTrailer = "Release-Note";

    private const string DecorationSeparator = ", ";
    private const char RecordSeparator = '\u001e';
    private const char FieldSeparator = '\u001f';
    private const string TagDecorationPrefix = "tag: ";
    private const string HeadDecoration = "HEAD";
    private const string HeadArrowDecorationPrefix = "HEAD -> ";
    private static readonly Regex TrailerNameRegex = new("^[A-Za-z0-9][A-Za-z0-9-]*$");
    private readonly IGitCommandRunner gitCommandRunner;

    /// <summary>
    /// Initializes a new instance of the <see cref="GitReleaseHistoryReader"/> class.
    /// </summary>
    /// <param name="gitCommandRunner">The git command runner.</param>
    public GitReleaseHistoryReader(IGitCommandRunner gitCommandRunner)
    {
        this.gitCommandRunner = gitCommandRunner;
    }

    /// <summary>
    /// Determines whether the trailer name is valid (letters, digits and dashes).
    /// </summary>
    /// <param name="trailer">The trailer name.</param>
    /// <returns><c>true</c>, if the name is valid, otherwise <c>false</c>.</returns>
    public static bool IsValidTrailer(string? trailer)
    {
        return trailer != null && TrailerNameRegex.IsMatch(trailer);
    }

    /// <summary>
    /// Gets the arguments of the git log command. User settings that would change the output are overridden: log.showSignature adds lines, and log.decorate=full writes refs/tags/ before the name of a tag.
    /// </summary>
    /// <param name="releaseTagFormat">The release tag format.</param>
    /// <param name="trailer">The trailer name.</param>
    /// <returns>The arguments.</returns>
    public static IReadOnlyList<string> GetLogArguments(ReleaseTagFormat releaseTagFormat, string trailer)
    {
        return new[]
        {
            "-c",
            "log.showSignature=false",
            "-c",
            "log.decorate=short",
            "log",
            "--topo-order",
            "--no-color",
            $"--format=%H%x1f%P%x1f%D%x1f%(trailers:key={trailer},valueonly,unfold,separator=%x1f)%x1e",
            $"--decorate-refs=refs/tags/{releaseTagFormat.Glob}",
            $"--decorate-refs={releaseTagFormat.MarkerGlob}",
            "--decorate-refs=HEAD",
            "HEAD",
            $"--tags={releaseTagFormat.Glob}",
            $"--glob={releaseTagFormat.MarkerGlob}",
            "--",
        };
    }

    /// <summary>
    /// Parses the output of the git log command (see <see cref="GetLogArguments"/>).
    /// </summary>
    /// <param name="logOutput">The output of git log.</param>
    /// <param name="releaseTagFormat">The release tag format.</param>
    /// <param name="headSha">The sha of HEAD, or <c>null</c> to find it in the decorations.</param>
    /// <returns>The release history, or an error when HEAD is not in the output.</returns>
    public static R<GitReleaseHistory, string> Parse(string logOutput, ReleaseTagFormat releaseTagFormat, string? headSha)
    {
        var commits = new List<Commit>();
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var record in logOutput.Split(RecordSeparator))
        {
            var trimmedRecord = record.Trim('\r', '\n');
            if (trimmedRecord.Length == 0)
            {
                continue;
            }

            var fields = trimmedRecord.Split(FieldSeparator);
            if (fields.Length < 3)
            {
                return R.Error($"Unexpected git log output: {trimmedRecord}");
            }

            var commit = new Commit(fields[0].Trim(), fields[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            ParseDecorations(fields[2], releaseTagFormat, commit);
            for (var index = 3; index < fields.Length; index++)
            {
                var note = fields[index].Trim();
                if (note.Length > 0)
                {
                    commit.Notes.Add(note);
                }
            }

            if (headSha != null && string.Equals(commit.Sha, headSha, StringComparison.OrdinalIgnoreCase))
            {
                commit.IsHead = true;
            }

            indices[commit.Sha] = commits.Count;
            commits.Add(commit);
        }

        var head = commits.FirstOrDefault(x => x.IsHead);
        if (head == null)
        {
            return commits.Count == 0 ? R.Error("git log listed no commits.") : R.Error("HEAD was not found in the git log output.");
        }

        var tagVersions = new HashSet<NuGetVersion>(commits.SelectMany(x => x.TagVersions), VersionComparer.Version);
        var reservedVersions = new HashSet<NuGetVersion>(VersionComparer.Version);
        foreach (var commit in commits)
        {
            commit.ReservedVersions.RemoveAll(tagVersions.Contains);
            reservedVersions.UnionWith(commit.ReservedVersions);
        }

        head.IsInHead = true;
        foreach (var commit in commits)
        {
            var lowestRelease = commit.LowestTagVersion;
            if (commit.LowestReleaseFromChildren != null && (lowestRelease == null || commit.LowestReleaseFromChildren < lowestRelease))
            {
                lowestRelease = commit.LowestReleaseFromChildren;
            }

            commit.LowestRelease = lowestRelease;
            foreach (var parentSha in commit.Parents)
            {
                if (!indices.TryGetValue(parentSha, out var parentIndex))
                {
                    continue;
                }

                var parent = commits[parentIndex];
                parent.IsInHead |= commit.IsInHead;
                if (lowestRelease != null && (parent.LowestReleaseFromChildren == null || lowestRelease < parent.LowestReleaseFromChildren))
                {
                    parent.LowestReleaseFromChildren = lowestRelease;
                }
            }
        }

        NuGetVersion? baseVersion = null;
        var pendingNotes = new List<string>();
        var releasedNotes = new Dictionary<(int Major, int Minor), List<string>>();
        for (var index = commits.Count - 1; index >= 0; index--)
        {
            var commit = commits[index];
            if (!commit.IsInHead)
            {
                continue;
            }

            foreach (var version in commit.TagVersions.Concat(commit.ReservedVersions))
            {
                if (baseVersion == null || version > baseVersion)
                {
                    baseVersion = version;
                }
            }

            if (commit.Notes.Count == 0)
            {
                continue;
            }

            var notes = pendingNotes;
            if (commit.LowestRelease != null)
            {
                var key = (commit.LowestRelease.Major, commit.LowestRelease.Minor);
                if (!releasedNotes.TryGetValue(key, out notes))
                {
                    notes = new List<string>();
                    releasedNotes.Add(key, notes);
                }
            }

            foreach (var note in commit.Notes)
            {
                if (!notes.Contains(note, StringComparer.Ordinal))
                {
                    notes.Add(note);
                }
            }
        }

        var releasedLines = releasedNotes
            .OrderByDescending(x => x.Key.Major)
            .ThenByDescending(x => x.Key.Minor)
            .Select(x => new ReleaseNotesLine(x.Key.Major, x.Key.Minor, x.Value))
            .ToList();
        return R.Success(new GitReleaseHistory(
            baseVersion,
            pendingNotes,
            releasedLines,
            GetUnmergedReleases(commits, indices, baseVersion),
            tagVersions.Concat(reservedVersions).ToList(),
            reservedVersions.ToList()));
    }

    /// <summary>
    /// Reads the release history of HEAD.
    /// </summary>
    /// <param name="gitRepository">The git repository.</param>
    /// <param name="releaseTagFormat">The release tag format.</param>
    /// <param name="trailer">The trailer name.</param>
    /// <returns>The release history or an error message.</returns>
    public R<GitReleaseHistory, string> Read(GitRepository gitRepository, ReleaseTagFormat releaseTagFormat, string trailer)
    {
        if (!IsValidTrailer(trailer))
        {
            return R.Error($"The release note trailer name must consist of letters, digits and dashes: {trailer}");
        }

        var logResult = this.gitCommandRunner.Run(gitRepository.WorkTreeRoot, GetLogArguments(releaseTagFormat, trailer));
        if (!logResult.TryGet(out var logOutput, out var logError))
        {
            return R.Error(logError);
        }

        var result = Parse(logOutput, releaseTagFormat, null);
        if (result.IsSuccess)
        {
            return result;
        }

        var headResult = this.gitCommandRunner.Run(gitRepository.WorkTreeRoot, new[] { "rev-parse", "HEAD" });
        if (!headResult.TryGet(out var headOutput, out var headError))
        {
            return R.Error(headError);
        }

        return Parse(logOutput, releaseTagFormat, headOutput.Trim());
    }

    /// <summary>
    /// Gets the stable release tags and pending markers on the line of the base above the base, with whether HEAD is an ancestor of each of their commits.
    /// The log lists every ancestor of a tag or a marker (children before parents), so HEAD is an ancestor of a commit when the commit is HEAD or one of its parents has HEAD as an ancestor,
    /// which one pass from the parents to the children gives without another git process.
    /// </summary>
    private static IReadOnlyList<UnmergedRelease> GetUnmergedReleases(List<Commit> commits, Dictionary<string, int> indices, NuGetVersion? baseVersion)
    {
        if (baseVersion == null)
        {
            return Array.Empty<UnmergedRelease>();
        }

        var candidates = new List<(int Index, NuGetVersion Version)>();
        for (var index = 0; index < commits.Count; index++)
        {
            var commit = commits[index];
            if (commit.IsInHead)
            {
                continue;
            }

            foreach (var version in commit.TagVersions.Concat(commit.ReservedVersions))
            {
                if (version.Major == baseVersion.Major && version.Minor == baseVersion.Minor && version > baseVersion)
                {
                    candidates.Add((index, version));
                }
            }
        }

        if (candidates.Count == 0)
        {
            return Array.Empty<UnmergedRelease>();
        }

        var containsHead = new bool[commits.Count];
        for (var index = commits.Count - 1; index >= 0; index--)
        {
            var commit = commits[index];
            var hasHeadAsAncestor = commit.IsHead;
            for (var parentNumber = 0; !hasHeadAsAncestor && parentNumber < commit.Parents.Length; parentNumber++)
            {
                hasHeadAsAncestor = indices.TryGetValue(commit.Parents[parentNumber], out var parentIndex) && parentIndex > index && containsHead[parentIndex];
            }

            containsHead[index] = hasHeadAsAncestor;
        }

        return candidates
            .Select(x => new UnmergedRelease(x.Version, commits[x.Index].Sha, containsHead[x.Index]))
            .OrderByDescending(x => x.Version)
            .ToList();
    }

    private static void ParseDecorations(string decorations, ReleaseTagFormat releaseTagFormat, Commit commit)
    {
        foreach (var decoration in decorations.Split(new[] { DecorationSeparator }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmedDecoration = decoration.Trim();
            if (trimmedDecoration == HeadDecoration || trimmedDecoration.StartsWith(HeadArrowDecorationPrefix, StringComparison.Ordinal))
            {
                commit.IsHead = true;
                continue;
            }

            // git writes a marker on a tag object as "tag: refs/versioneer/pending/v.1.3.20" and one on a commit without "tag: ", so the marker prefix is tested first.
            var isTag = trimmedDecoration.StartsWith(TagDecorationPrefix, StringComparison.Ordinal);
            var refName = isTag ? trimmedDecoration.Substring(TagDecorationPrefix.Length).Trim() : trimmedDecoration;
            if (releaseTagFormat.TryParseMarkerVersion(refName, out var reservedVersion))
            {
                if (!reservedVersion.IsPrerelease)
                {
                    commit.ReservedVersions.Add(reservedVersion);
                }

                continue;
            }

            if (!isTag || !releaseTagFormat.TryParseVersion(refName, out var version) || version.IsPrerelease)
            {
                continue;
            }

            commit.TagVersions.Add(version);
            if (commit.LowestTagVersion == null || version < commit.LowestTagVersion)
            {
                commit.LowestTagVersion = version;
            }
        }
    }

    private sealed class Commit
    {
        public Commit(string sha, string[] parents)
        {
            this.Sha = sha;
            this.Parents = parents;
        }

        public string Sha { get; }

        public string[] Parents { get; }

        public List<string> Notes { get; } = new();

        public List<NuGetVersion> TagVersions { get; } = new();

        public List<NuGetVersion> ReservedVersions { get; } = new();

        public bool IsHead { get; set; }

        public bool IsInHead { get; set; }

        public NuGetVersion? LowestTagVersion { get; set; }

        public NuGetVersion? LowestReleaseFromChildren { get; set; }

        public NuGetVersion? LowestRelease { get; set; }
    }
}
