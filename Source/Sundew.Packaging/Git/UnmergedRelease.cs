// --------------------------------------------------------------------------------------------------------------------
// <copyright file="UnmergedRelease.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using global::NuGet.Versioning;

/// <summary>
/// A stable release tag on the Major.Minor line of the base that is not merged into HEAD.
/// </summary>
/// <param name="Version">The version of the tag.</param>
/// <param name="Commit">The sha of the tagged commit.</param>
/// <param name="ContainsHead">A value indicating whether HEAD is an ancestor of the tagged commit (HEAD is an older commit of the released history, e.g. a stale run), as <c>git merge-base --is-ancestor HEAD &lt;commit&gt;</c> would say.</param>
public sealed record UnmergedRelease(NuGetVersion Version, string Commit, bool ContainsHead);
