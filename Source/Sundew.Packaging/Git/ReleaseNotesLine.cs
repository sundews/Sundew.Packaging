// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseNotesLine.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System.Collections.Generic;

/// <summary>
/// The release notes of a Major.Minor line: the notes of the commits that were first shipped by a release of that line.
/// </summary>
/// <param name="Major">The major version.</param>
/// <param name="Minor">The minor version.</param>
/// <param name="Notes">The notes in commit order (oldest first) without duplicates.</param>
public sealed record ReleaseNotesLine(int Major, int Minor, IReadOnlyList<string> Notes);
