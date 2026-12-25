// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistoryProvider.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using Sundew.Base;

/// <summary>
/// Provides the release history of the git repository that contains a directory, from a cache file when the files of the repository did not change.
/// </summary>
public sealed class GitReleaseHistoryProvider : IGitReleaseHistoryProvider
{
    private readonly GitReleaseHistoryReader gitReleaseHistoryReader;

    /// <summary>
    /// Initializes a new instance of the <see cref="GitReleaseHistoryProvider"/> class.
    /// </summary>
    /// <param name="gitCommandRunner">The git command runner.</param>
    public GitReleaseHistoryProvider(IGitCommandRunner gitCommandRunner)
    {
        this.gitReleaseHistoryReader = new GitReleaseHistoryReader(gitCommandRunner);
    }

    /// <summary>
    /// Gets the release history.
    /// </summary>
    /// <param name="directory">A directory in the repository.</param>
    /// <param name="releaseTagFormat">The release tag format.</param>
    /// <param name="trailer">The release note trailer name.</param>
    /// <param name="cacheFilePath">The cache file path, or <c>null</c> for no cache.</param>
    /// <returns>The release history, or an error message when the directory is not in a repository, the repository is a shallow clone or git failed.</returns>
    /// <remarks>A shallow clone is refused: its truncated history lacks release tags and gives wrong release notes, and nothing is read from or written to the cache.</remarks>
    public R<GitReleaseHistory, string> Get(string directory, ReleaseTagFormat releaseTagFormat, string trailer, string? cacheFilePath)
    {
        var gitRepository = GitRepository.Find(directory);
        if (gitRepository == null)
        {
            return R.Error($"{directory} is not in a git repository.");
        }

        if (gitRepository.IsShallow)
        {
            return R.Error($"The repository of {directory} is a shallow clone: the release tags and release notes need the full history and the tags (e.g. fetch-depth: 0 or git fetch --unshallow --tags).");
        }

        var key = cacheFilePath != null ? GitReleaseFingerprint.Compute(gitRepository, releaseTagFormat.Format, releaseTagFormat.MarkerPrefix, trailer) : null;
        if (key != null && GitReleaseHistoryCache.TryRead(cacheFilePath!, key, out var cachedGitReleaseHistory))
        {
            return R.Success(cachedGitReleaseHistory);
        }

        var result = this.gitReleaseHistoryReader.Read(gitRepository, releaseTagFormat, trailer);
        if (key != null && result.TryGetValue(out var gitReleaseHistory))
        {
            GitReleaseHistoryCache.TryWrite(cacheFilePath!, key, gitReleaseHistory);
        }

        return result;
    }
}
