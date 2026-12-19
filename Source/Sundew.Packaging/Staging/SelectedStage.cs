// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SelectedStage.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Staging;

/// <summary>
/// Represents the selected stage in which to push a package to.
/// </summary>
/// <seealso cref="Sundew.Packaging.Staging.Stage" />
public record SelectedStage : Stage
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SelectedStage"/> class.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="packagePrefix">The package prefix.</param>
    /// <param name="packagePostfix">The package postfix.</param>
    public SelectedStage(Stage source, string? packagePrefix = null, string? packagePostfix = null)
        : base(source)
    {
        this.PackagePrefix = packagePrefix ?? string.Empty;
        this.PackagePostfix = packagePostfix ?? string.Empty;
    }

    /// <summary>
    /// Gets the package postfix.
    /// </summary>
    /// <value>
    /// The package postfix.
    /// </value>
    public string PackagePostfix { get; }

    /// <summary>
    /// Gets the package prefix.
    /// </summary>
    /// <value>
    /// The package prefix.
    /// </value>
    public string PackagePrefix { get; }

    /// <summary>
    /// Gets a value indicating whether the build is on a hotfix branch: the stage's pattern has a named group <c>Hotfix</c>, which took part in the match (also when it captured an empty string).
    /// A promoted build is on a hotfix branch when the build promotion regex's <c>Hotfix</c> group took part in its match, or when the production stage's pattern matches the stage input (the ref) with its <c>Hotfix</c> group taking part.
    /// A hotfix is detected only on a hotfix branch, unless the hotfix setting says otherwise (see <see cref="Versioning.HotfixMode"/>).
    /// </summary>
    /// <value>
    ///   <c>true</c> if the build is on a hotfix branch; otherwise, <c>false</c>.
    /// </value>
    public bool IsHotfixBranch { get; init; }
}