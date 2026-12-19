// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersioningMode.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

/// <summary>Determines how packages are versioned.</summary>
public enum VersioningMode
{
    /// <summary>
    /// Specifies that the patch component of the version number is set to the latest incremented by 1,
    /// or with a patch step of 10 or 100 to the next multiple of the step after the latest, leaving room for hotfixes (see <see cref="PatchStep"/>).
    /// It is the only mode that uses the patch step.
    /// </summary>
    AutomaticLatestPatch,

    /// <summary>Specifies that the revision component of the version number is set to the latest incremented by 1.</summary>
    AutomaticLatestRevision,

    /// <summary>Specifies that stable builds are left as is and the patch component of the version number is incremented by 1 for prerelease, if the stable version exists.</summary>
    IncrementPatchIfStableExistForPrerelease,

    /// <summary>Specifies that the patch component of the version number is incremented by 1.</summary>
    AlwaysIncrementPatch,

    /// <summary>Specifies that the major, minor, patch version are not changed.</summary>
    NoChange,
}