// --------------------------------------------------------------------------------------------------------------------
// <copyright file="Hotfix.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

using global::NuGet.Versioning;
using Sundew.Base;
using Sundew.Packaging.Git;

/// <summary>
/// Decides whether a version is a hotfix of its base: the base with the next patch, in the room that a patch step above 1 leaves after each ordinary patch (see <see cref="PatchStep"/>).
/// </summary>
public static class Hotfix
{
    /// <summary>
    /// The advice given when a hotfix is refused because its room is taken or full.
    /// </summary>
    public const string RoomAdvice = "Build from a commit that contains the existing hotfix, or release an ordinary patch or minor from main.";

    /// <summary>
    /// Tries to parse a hotfix setting (any case, trimmed): empty (or missing) is <see cref="HotfixMode.Stage"/>, <c>auto</c> is <see cref="HotfixMode.Auto"/>,
    /// <c>true</c> is <see cref="HotfixMode.Always"/> and <c>false</c> is <see cref="HotfixMode.Never"/>.
    /// </summary>
    /// <param name="hotfixText">The hotfix text.</param>
    /// <param name="hotfixMode">The hotfix mode, <see cref="HotfixMode.Stage"/> when the text is not valid.</param>
    /// <returns><c>true</c>, if the text is empty, auto, true or false, otherwise <c>false</c>.</returns>
    public static bool TryParse(string? hotfixText, out HotfixMode hotfixMode)
    {
        hotfixMode = HotfixMode.Stage;
        if (string.IsNullOrWhiteSpace(hotfixText))
        {
            return true;
        }

        var trimmedText = hotfixText!.Trim();
        if (string.Equals(trimmedText, "auto", System.StringComparison.OrdinalIgnoreCase))
        {
            hotfixMode = HotfixMode.Auto;
            return true;
        }

        if (bool.TryParse(trimmedText, out var parsedHotfix))
        {
            hotfixMode = parsedHotfix ? HotfixMode.Always : HotfixMode.Never;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Gets the error of a hotfix request that the patch step cannot fulfil: <see cref="HotfixMode.Always"/> with step 1, where a release has no room for hotfixes.
    /// A hotfix branch with step 1 is no error: the build is an ordinary build.
    /// </summary>
    /// <param name="hotfixMode">The hotfix mode.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <param name="hotfixSettingName">The name of the hotfix setting in the message, e.g. SppHotfix or --hotfix.</param>
    /// <param name="patchStepSettingName">The name of the patch step setting in the message, e.g. SppPatchStep or --patch-step.</param>
    /// <returns>The error, or <c>null</c> when the settings agree.</returns>
    public static string? GetSettingsError(HotfixMode hotfixMode, int patchStep, string hotfixSettingName, string patchStepSettingName)
    {
        return hotfixMode == HotfixMode.Always && patchStep == PatchStep.Default
            ? $"{hotfixSettingName} true needs a {patchStepSettingName} of 10 or 100: with step 1 a release has no room for hotfixes."
            : null;
    }

    /// <summary>
    /// Gets whether a hotfix is detected, from the hotfix mode and whether the build is on a hotfix branch:
    /// <see cref="HotfixMode.Stage"/> detects only on a hotfix branch, <see cref="HotfixMode.Auto"/> always, <see cref="HotfixMode.Always"/> and <see cref="HotfixMode.Never"/> never (they decide without detection).
    /// </summary>
    /// <param name="hotfixMode">The hotfix mode.</param>
    /// <param name="isHotfixBranch">A value indicating whether the build is on a hotfix branch, the branch that the <c>Hotfix</c> group of the selected stage's pattern matched.</param>
    /// <returns><c>true</c>, if a hotfix is detected, otherwise <c>false</c>.</returns>
    public static bool IsDetected(HotfixMode hotfixMode, bool isHotfixBranch)
    {
        return hotfixMode == HotfixMode.Auto || (hotfixMode == HotfixMode.Stage && isHotfixBranch);
    }

    /// <summary>
    /// Gets the message that tells how the hotfix setting and the stage decide whether a hotfix is detected, or <c>null</c> with step 1, where a hotfix is impossible.
    /// </summary>
    /// <param name="hotfixMode">The hotfix mode.</param>
    /// <param name="isHotfixBranch">A value indicating whether the build is on a hotfix branch.</param>
    /// <param name="stageName">The name of the selected stage.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <param name="hotfixSettingName">The name of the hotfix setting in the message, e.g. SppHotfix or --hotfix.</param>
    /// <returns>The message, or <c>null</c>.</returns>
    public static string? GetModeDescription(HotfixMode hotfixMode, bool isHotfixBranch, string stageName, int patchStep, string hotfixSettingName)
    {
        if (patchStep == PatchStep.Default)
        {
            return null;
        }

        var hotfixBranchText = $"on hotfix branch (stage {stageName} matched Hotfix)";
        return hotfixMode switch
        {
            HotfixMode.Stage => isHotfixBranch ? $"Hotfix: {hotfixBranchText}, detecting" : "Hotfix: not a hotfix branch, so not a hotfix",
            HotfixMode.Auto => isHotfixBranch ? $"Hotfix: {hotfixSettingName} auto: detecting, {hotfixBranchText}" : $"Hotfix: {hotfixSettingName} auto: detecting although not a hotfix branch",
            HotfixMode.Always => $"Hotfix: {hotfixSettingName} true: a hotfix without detection",
            _ => isHotfixBranch ? $"Hotfix: {hotfixSettingName} false: not a hotfix, although {hotfixBranchText}" : $"Hotfix: {hotfixSettingName} false: not a hotfix",
        };
    }

    /// <summary>
    /// Decides whether the version is a hotfix of the base.
    /// A hotfix is requested explicitly (<see cref="HotfixMode.Always"/>), or detected (see <see cref="IsDetected"/>: <see cref="HotfixMode.Stage"/> on a hotfix branch, or <see cref="HotfixMode.Auto"/>) when the step is above 1,
    /// the versioning mode is <see cref="VersioningMode.AutomaticLatestPatch"/> without a version format, the base is stable,
    /// and the release history of the base shows a diverged release (see <see cref="GitReleaseHistory.GetDivergedRelease"/>).
    /// <see cref="HotfixMode.Stage"/> off a hotfix branch and <see cref="HotfixMode.Never"/> are never a hotfix.
    /// A detected hotfix that moves to a newer line (a minor or major bump, or a newer project version) cannot be a hotfix: git cannot tell main taken for a hotfix
    /// from a hotfix branch that changed more than a patch. A prerelease then versions as an ordinary version of the new line, and a stable release is refused (an error),
    /// so that a person decides: <see cref="HotfixMode.Never"/> releases it as an ordinary version.
    /// A requested hotfix is refused (an error) with step 1 (no room), without a base, with another versioning mode or a version format, with a minor or major bump,
    /// or when the project version is on a newer Major.Minor line than the base: a hotfix never moves to a new line.
    /// </summary>
    /// <param name="hotfixMode">The hotfix mode.</param>
    /// <param name="isHotfixBranch">A value indicating whether the build is on a hotfix branch, the branch that the <c>Hotfix</c> group of the selected stage's pattern matched.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <param name="versioningMode">The versioning mode.</param>
    /// <param name="versionFormat">The version format, or <c>null</c>: a version format versions as <see cref="VersioningMode.NoChange"/>, so it has no hotfixes.</param>
    /// <param name="projectVersion">The project version.</param>
    /// <param name="baseVersion">The base version, or <c>null</c>.</param>
    /// <param name="bump">The bump.</param>
    /// <param name="isStableRelease">A value indicating whether the build is a stable release, which refuses a detected hotfix that moves to a newer line.</param>
    /// <param name="releaseHistory">The release history whose base is <paramref name="baseVersion"/>, or <c>null</c> when the base did not come from the release tags.</param>
    /// <param name="hotfixSettingName">The name of the hotfix setting in the messages, e.g. SppHotfix or --hotfix.</param>
    /// <param name="patchStepSettingName">The name of the patch step setting in the messages, e.g. SppPatchStep or --patch-step.</param>
    /// <returns><c>true</c>, if the version is a hotfix, <c>false</c>, if it is an ordinary version, or an error that says why a requested or detected hotfix is refused.</returns>
    public static R<bool, string> Decide(
        HotfixMode hotfixMode,
        bool isHotfixBranch,
        int patchStep,
        VersioningMode versioningMode,
        string? versionFormat,
        NuGetVersion projectVersion,
        NuGetVersion? baseVersion,
        VersionBump bump,
        bool isStableRelease,
        GitReleaseHistory? releaseHistory,
        string hotfixSettingName,
        string patchStepSettingName)
    {
        if (hotfixMode == HotfixMode.Never || (hotfixMode == HotfixMode.Stage && !isHotfixBranch))
        {
            return R.Success(false);
        }

        var settingsError = GetSettingsError(hotfixMode, patchStep, hotfixSettingName, patchStepSettingName);
        if (settingsError != null)
        {
            return R.Error(settingsError);
        }

        if (IsDetected(hotfixMode, isHotfixBranch))
        {
            var canDetect = versioningMode == VersioningMode.AutomaticLatestPatch
                            && string.IsNullOrEmpty(versionFormat)
                            && baseVersion != null
                            && !baseVersion.IsPrerelease
                            && Equals(releaseHistory?.BaseVersion, baseVersion);
            var divergedRelease = canDetect ? releaseHistory?.GetDivergedRelease(patchStep) : null;
            if (divergedRelease == null)
            {
                return R.Success(false);
            }

            var newLineReason = bump is VersionBump.Minor or VersionBump.Major
                ? $"the bump is {bump.ToString().ToLowerInvariant()}"
                : IsOnNewerLine(projectVersion, baseVersion!)
                    ? $"the project version {projectVersion} is on a newer line than the base {baseVersion}"
                    : null;
            if (newLineReason == null)
            {
                return R.Success(true);
            }

            // A detected hotfix that leaves the line is either main taken for a hotfix or a hotfix branch that changed more than a patch, which git cannot tell apart.
            // A prerelease is only a preview, so it versions as an ordinary version of the new line; a stable release is refused, so that a person decides.
            return isStableRelease
                ? R.Error($"The build is detected as a hotfix of {baseVersion}: {divergedRelease.Version} {GetReleasedText(releaseHistory, divergedRelease)} a commit that HEAD has diverged from. A hotfix can only be a patch, but {newLineReason}. " +
                          $"If this build is main, set {hotfixSettingName} to false to release an ordinary version of the new line; if it is a hotfix branch, keep its change to a patch.")
                : R.Success(false);
        }

        var reason = $"{hotfixSettingName} is true";
        if (versioningMode != VersioningMode.AutomaticLatestPatch)
        {
            return R.Error($"A hotfix needs the versioning mode {VersioningMode.AutomaticLatestPatch}, the patch step only applies to it: {versioningMode} ({reason}).");
        }

        if (!string.IsNullOrEmpty(versionFormat))
        {
            return R.Error($"A hotfix cannot use a version format, which versions as {VersioningMode.NoChange}: {versionFormat} ({reason}).");
        }

        if (baseVersion == null)
        {
            return R.Error($"A hotfix needs a base, the release it fixes: a stable release tag or pending marker merged into HEAD (SppReleaseTagFormat or --tag-format) or --base ({reason}).");
        }

        if (baseVersion.IsPrerelease)
        {
            return R.Error($"A hotfix needs a stable base: {baseVersion} ({reason}).");
        }

        if (bump is VersionBump.Minor or VersionBump.Major)
        {
            return R.Error($"A hotfix can only be a patch: the bump is {bump.ToString().ToLowerInvariant()} ({reason}).");
        }

        if (IsOnNewerLine(projectVersion, baseVersion))
        {
            return R.Error($"A hotfix can only be a patch: the project version {projectVersion} is on a newer line than the base {baseVersion} ({reason}).");
        }

        return R.Success(true);
    }

    /// <summary>
    /// Gets the message that tells why the version is a hotfix.
    /// </summary>
    /// <param name="baseVersion">The base version.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <param name="releaseHistory">The release history, or <c>null</c>.</param>
    /// <returns>The message.</returns>
    public static string GetDescription(NuGetVersion baseVersion, int patchStep, GitReleaseHistory? releaseHistory)
    {
        var divergedRelease = releaseHistory?.GetDivergedRelease(patchStep);
        var description = $"Hotfix of {baseVersion} (patch step {patchStep}, room {GetRoomText(baseVersion, patchStep)})";
        return divergedRelease != null ? $"{description}: {divergedRelease.Version} {GetReleasedText(releaseHistory, divergedRelease)} a commit that HEAD has diverged from" : description;
    }

    /// <summary>
    /// Gets the text of the room of the base: M.m.(p+1) to M.m.(boundary-1).
    /// </summary>
    /// <param name="baseVersion">The base version.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <returns>The text.</returns>
    public static string GetRoomText(NuGetVersion baseVersion, int patchStep)
    {
        var boundary = PatchStep.GetBoundary(baseVersion.Patch, patchStep);
        return boundary - baseVersion.Patch <= 1
            ? "empty"
            : $"{baseVersion.Major}.{baseVersion.Minor}.{baseVersion.Patch + 1} to {baseVersion.Major}.{baseVersion.Minor}.{boundary - 1}";
    }

    private static string GetReleasedText(GitReleaseHistory? releaseHistory, UnmergedRelease release)
    {
        return releaseHistory?.IsReserved(release.Version) == true ? "is reserved by a pending marker for" : "is released from";
    }

    private static bool IsOnNewerLine(NuGetVersion version, NuGetVersion baseVersion)
    {
        return version.Major > baseVersion.Major || (version.Major == baseVersion.Major && version.Minor > baseVersion.Minor);
    }
}
