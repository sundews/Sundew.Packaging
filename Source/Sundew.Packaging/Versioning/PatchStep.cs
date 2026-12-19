// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PatchStep.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

using System;
using System.Globalization;
using global::NuGet.Versioning;

/// <summary>
/// The step in which <see cref="VersioningMode.AutomaticLatestPatch"/> counts ordinary patches (1, 10 or 100), leaving room for hotfixes of older releases:
/// with step 10, the ordinary patches are 1.3.0, 1.3.10, 1.3.20, and 1.3.11 to 1.3.19 are the room for hotfixes of 1.3.10.
/// A step of 1 leaves no room, which is the behaviour without a step.
/// </summary>
public static class PatchStep
{
    /// <summary>
    /// The default step.
    /// </summary>
    public const int Default = 1;

    /// <summary>
    /// The text that lists the valid steps.
    /// </summary>
    public const string ValidStepsText = "1, 10 or 100";

    /// <summary>
    /// Determines whether the step is 1, 10 or 100.
    /// </summary>
    /// <param name="patchStep">The patch step.</param>
    /// <returns><c>true</c>, if the step is valid, otherwise <c>false</c>.</returns>
    public static bool IsValid(int patchStep)
    {
        return patchStep is 1 or 10 or 100;
    }

    /// <summary>
    /// Tries to parse a patch step. An empty or missing text is the <see cref="Default"/> step.
    /// </summary>
    /// <param name="patchStepText">The patch step text.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <returns><c>true</c>, if the text is empty, 1, 10 or 100, otherwise <c>false</c>.</returns>
    public static bool TryParse(string? patchStepText, out int patchStep)
    {
        patchStep = Default;
        if (string.IsNullOrWhiteSpace(patchStepText))
        {
            return true;
        }

        if (int.TryParse(patchStepText!.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var parsedPatchStep) && IsValid(parsedPatchStep))
        {
            patchStep = parsedPatchStep;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Gets the next ordinary patch after the patch: (patch / step + 1) * step. With step 1 it is patch + 1.
    /// </summary>
    /// <param name="patch">The patch.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <returns>The boundary.</returns>
    public static int GetBoundary(int patch, int patchStep)
    {
        if (!IsValid(patchStep))
        {
            throw new ArgumentOutOfRangeException(nameof(patchStep), patchStep, $"The patch step must be {ValidStepsText}.");
        }

        return ((patch / patchStep) + 1) * patchStep;
    }

    /// <summary>
    /// Determines whether the version is in the room of the base: the patches base.Patch+1 .. boundary(base)-1 of the base's Major.Minor.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <param name="baseVersion">The base version.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <returns><c>true</c>, if the version is in the room of the base, otherwise <c>false</c>.</returns>
    public static bool IsInRoom(NuGetVersion version, NuGetVersion baseVersion, int patchStep)
    {
        return version.Major == baseVersion.Major
            && version.Minor == baseVersion.Minor
            && version.Patch > baseVersion.Patch
            && version.Patch < GetBoundary(baseVersion.Patch, patchStep);
    }
}
