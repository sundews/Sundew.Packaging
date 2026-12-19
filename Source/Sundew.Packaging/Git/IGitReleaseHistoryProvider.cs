// --------------------------------------------------------------------------------------------------------------------
// <copyright file="IGitReleaseHistoryProvider.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using Sundew.Base;

/// <summary>
/// Provides the release history of the git repository that contains a directory.
/// </summary>
public interface IGitReleaseHistoryProvider
{
    /// <summary>
    /// Gets the release history.
    /// </summary>
    /// <param name="directory">A directory in the repository.</param>
    /// <param name="releaseTagFormat">The release tag format.</param>
    /// <param name="trailer">The release note trailer name.</param>
    /// <param name="cacheFilePath">The cache file path, or <c>null</c> for no cache.</param>
    /// <returns>The release history, or an error message when the directory is not in a repository, the repository is a shallow clone or git failed.</returns>
    R<GitReleaseHistory, string> Get(string directory, ReleaseTagFormat releaseTagFormat, string trailer, string? cacheFilePath);
}
