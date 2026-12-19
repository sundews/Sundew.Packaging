// --------------------------------------------------------------------------------------------------------------------
// <copyright file="HotfixMode.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

/// <summary>
/// The hotfix setting (SppHotfix or --hotfix): whether a build is a hotfix of its base, see <see cref="Hotfix"/>.
/// </summary>
public enum HotfixMode
{
    /// <summary>
    /// Empty (the default): as the stage says. A hotfix is detected on a hotfix branch, the branch that the <c>Hotfix</c> group of the selected stage's pattern matched; any other build is not a hotfix.
    /// </summary>
    Stage,

    /// <summary>
    /// <c>auto</c>: a hotfix is detected, also when the build is not on a hotfix branch.
    /// </summary>
    Auto,

    /// <summary>
    /// <c>true</c>: a hotfix of the base, without detection.
    /// </summary>
    Always,

    /// <summary>
    /// <c>false</c>: not a hotfix, an ordinary version.
    /// </summary>
    Never,
}
