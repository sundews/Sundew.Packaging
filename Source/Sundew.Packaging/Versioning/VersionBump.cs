// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionBump.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

/// <summary>
/// The bump requested for the version step, e.g. as predicted by sva --projects.
/// </summary>
public enum VersionBump
{
    /// <summary>No bump: the line of the base version is used.</summary>
    None,

    /// <summary>A patch bump: the line of the base version is used, the versioning mode increments the patch.</summary>
    Patch,

    /// <summary>A minor bump: the minor version of the base is incremented.</summary>
    Minor,

    /// <summary>A major bump: the major version of the base is incremented.</summary>
    Major,
}
