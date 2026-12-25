// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ProjectPackageInfo.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning.MsBuild;

/// <summary>
/// The id and version for a package.
/// </summary>
/// <param name="PackageId">The package id.</param>
/// <param name="PackageVersion">The package version.</param>
/// <param name="ReleaseTagFormat">The release tag format of the project (the SppReleaseTagFormat property), or <c>null</c>.</param>
/// <param name="ReleaseNoteTrailer">The release note trailer of the project (the SppReleaseNoteTrailer property), or <c>null</c>.</param>
/// <param name="PatchStep">The patch step of the project (the SppPatchStep property), or <c>null</c>.</param>
/// <param name="Hotfix">The hotfix setting of the project (the SppHotfix property), or <c>null</c>.</param>
/// <param name="ReleaseMarkerPrefix">The prefix of the pending markers of the project (the SppReleaseMarkerPrefix property), or <c>null</c>.</param>
public record ProjectPackageInfo(string PackageId, string PackageVersion, string? ReleaseTagFormat = null, string? ReleaseNoteTrailer = null, string? PatchStep = null, string? Hotfix = null, string? ReleaseMarkerPrefix = null);