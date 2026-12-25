// --------------------------------------------------------------------------------------------------------------------
// <copyright file="HotfixTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Linq;
using AwesomeAssertions;
using global::NuGet.Versioning;
using NUnit.Framework;
using Sundew.Packaging.Git;
using Sundew.Packaging.Versioning;

[TestFixture]
public class HotfixTests
{
    [TestCase(null, HotfixMode.Stage)]
    [TestCase("", HotfixMode.Stage)]
    [TestCase("  ", HotfixMode.Stage)]
    [TestCase("auto", HotfixMode.Auto)]
    [TestCase(" AUTO ", HotfixMode.Auto)]
    [TestCase("true", HotfixMode.Always)]
    [TestCase(" False ", HotfixMode.Never)]
    public void TryParse_When_TextIsValid_Then_ResultShouldBeExpected(string? hotfixText, HotfixMode expectedHotfixMode)
    {
        var result = Hotfix.TryParse(hotfixText, out var hotfixMode);

        result.Should().BeTrue();
        hotfixMode.Should().Be(expectedHotfixMode);
    }

    [TestCase("yes")]
    [TestCase("1")]
    [TestCase("stage")]
    [TestCase("automatic")]
    public void TryParse_When_TextIsInvalid_Then_ResultShouldBeFalse(string hotfixText)
    {
        Hotfix.TryParse(hotfixText, out _).Should().BeFalse();
    }

    [TestCase(HotfixMode.Auto, 10, "1.3.20", false, true)]
    [TestCase(HotfixMode.Auto, 10, "1.3.20", true, false)]
    [TestCase(HotfixMode.Auto, 10, "1.3.11", false, false)]
    [TestCase(HotfixMode.Auto, 1, "1.3.20", false, false)]
    [TestCase(HotfixMode.Auto, 10, null, false, false)]
    [TestCase(HotfixMode.Never, 10, "1.3.20", false, false)]
    [TestCase(HotfixMode.Always, 10, null, false, true)]
    [TestCase(HotfixMode.Always, 100, "1.3.20", true, true)]
    public void Decide_Then_ResultShouldBeExpected(HotfixMode hotfixMode, int patchStep, string? unmergedRelease, bool containsHead, bool expectedHotfix)
    {
        var result = Hotfix.Decide(hotfixMode, false, patchStep, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse("1.3.0"), NuGetVersion.Parse("1.3.10"), VersionBump.None, true, CreateHistory("1.3.10", unmergedRelease, containsHead), "SppHotfix", "SppPatchStep");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(expectedHotfix);
    }

    [TestCase(HotfixMode.Stage, false, 1, "false")]
    [TestCase(HotfixMode.Stage, false, 10, "false")]
    [TestCase(HotfixMode.Stage, true, 1, "false")]
    [TestCase(HotfixMode.Stage, true, 10, "true")]
    [TestCase(HotfixMode.Auto, false, 1, "false")]
    [TestCase(HotfixMode.Auto, false, 10, "true")]
    [TestCase(HotfixMode.Auto, true, 1, "false")]
    [TestCase(HotfixMode.Auto, true, 10, "true")]
    [TestCase(HotfixMode.Always, false, 1, "error")]
    [TestCase(HotfixMode.Always, false, 10, "true")]
    [TestCase(HotfixMode.Always, true, 1, "error")]
    [TestCase(HotfixMode.Always, true, 10, "true")]
    [TestCase(HotfixMode.Never, false, 1, "false")]
    [TestCase(HotfixMode.Never, false, 10, "false")]
    [TestCase(HotfixMode.Never, true, 1, "false")]
    [TestCase(HotfixMode.Never, true, 10, "false")]
    public void Decide_When_TheHotfixModeMeetsAHotfixBranchAndAStep_Then_ResultShouldBeExpected(HotfixMode hotfixMode, bool isHotfixBranch, int patchStep, string expectedResult)
    {
        var result = Hotfix.Decide(hotfixMode, isHotfixBranch, patchStep, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse("1.3.0"), NuGetVersion.Parse("1.3.10"), VersionBump.None, true, CreateHistory("1.3.10", "1.3.20", false), "SppHotfix", "SppPatchStep");

        if (expectedResult == "error")
        {
            result.IsSuccess.Should().BeFalse();
            result.Error.Should().Contain("SppHotfix true needs a SppPatchStep of 10 or 100");
        }
        else
        {
            result.IsSuccess.Should().BeTrue();
            result.Value.Should().Be(bool.Parse(expectedResult));
        }
    }

    [TestCase(HotfixMode.Stage, false, false)]
    [TestCase(HotfixMode.Stage, true, true)]
    [TestCase(HotfixMode.Auto, false, true)]
    [TestCase(HotfixMode.Auto, true, true)]
    [TestCase(HotfixMode.Always, true, false)]
    [TestCase(HotfixMode.Never, true, false)]
    public void IsDetected_Then_ResultShouldBeExpected(HotfixMode hotfixMode, bool isHotfixBranch, bool expectedResult)
    {
        Hotfix.IsDetected(hotfixMode, isHotfixBranch).Should().Be(expectedResult);
    }

    [TestCase(HotfixMode.Stage, true, 10, "Hotfix: on hotfix branch (stage production matched Hotfix), detecting")]
    [TestCase(HotfixMode.Stage, false, 10, "Hotfix: not a hotfix branch, so not a hotfix")]
    [TestCase(HotfixMode.Auto, false, 10, "Hotfix: --hotfix auto: detecting although not a hotfix branch")]
    [TestCase(HotfixMode.Auto, true, 10, "Hotfix: --hotfix auto: detecting, on hotfix branch (stage production matched Hotfix)")]
    [TestCase(HotfixMode.Always, false, 100, "Hotfix: --hotfix true: a hotfix without detection")]
    [TestCase(HotfixMode.Never, true, 10, "Hotfix: --hotfix false: not a hotfix, although on hotfix branch (stage production matched Hotfix)")]
    [TestCase(HotfixMode.Never, false, 10, "Hotfix: --hotfix false: not a hotfix")]
    [TestCase(HotfixMode.Stage, true, 1, null)]
    [TestCase(HotfixMode.Auto, false, 1, null)]
    public void GetModeDescription_Then_ResultShouldBeExpected(HotfixMode hotfixMode, bool isHotfixBranch, int patchStep, string? expectedDescription)
    {
        Hotfix.GetModeDescription(hotfixMode, isHotfixBranch, "production", patchStep, "--hotfix").Should().Be(expectedDescription);
    }

    [Test]
    public void Decide_When_HistoryHasAnotherBase_Then_ItShouldNotDetectAHotfix()
    {
        var result = Hotfix.Decide(HotfixMode.Auto, false, 10, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse("1.3.0"), NuGetVersion.Parse("1.3.12"), VersionBump.None, true, CreateHistory("1.3.10", "1.3.20", false), "--hotfix", "--patch-step");

        result.Value.Should().BeFalse();
    }

    [TestCase(HotfixMode.Always, 1, VersioningMode.AutomaticLatestPatch, "1.3.0", "1.3.10", VersionBump.None, "--hotfix true needs a --patch-step of 10 or 100")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AlwaysIncrementPatch, "1.3.0", "1.3.10", VersionBump.None, "A hotfix needs the versioning mode AutomaticLatestPatch")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AutomaticLatestPatch, "1.3.0", null, VersionBump.None, "A hotfix needs a base")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AutomaticLatestPatch, "1.3.0", "1.3.10-beta", VersionBump.None, "A hotfix needs a stable base")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AutomaticLatestPatch, "1.3.0", "1.3.10", VersionBump.Minor, "A hotfix can only be a patch: the bump is minor")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AutomaticLatestPatch, "1.3.0", "1.3.10", VersionBump.Major, "A hotfix can only be a patch: the bump is major")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AutomaticLatestPatch, "1.4.0", "1.3.10", VersionBump.None, "is on a newer line than the base 1.3.10")]
    [TestCase(HotfixMode.Always, 10, VersioningMode.AutomaticLatestPatch, "2.0.0", "1.3.10", VersionBump.None, "is on a newer line than the base 1.3.10")]
    public void Decide_When_AHotfixCannotBeMade_Then_ResultShouldBeAnError(HotfixMode hotfixMode, int patchStep, VersioningMode versioningMode, string projectVersion, string? baseVersion, VersionBump bump, string expectedError)
    {
        var result = Hotfix.Decide(
            hotfixMode,
            false,
            patchStep,
            versioningMode,
            null,
            NuGetVersion.Parse(projectVersion),
            baseVersion == null ? null : NuGetVersion.Parse(baseVersion),
            bump,
            true,
            baseVersion == null ? null : CreateHistory(baseVersion, "1.3.20", false),
            "--hotfix",
            "--patch-step");

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain(expectedError);
    }

    [Test]
    public void Decide_When_HotfixIsTrueWithAVersionFormat_Then_ResultShouldBeAnError()
    {
        var result = Hotfix.Decide(HotfixMode.Always, false, 10, VersioningMode.AutomaticLatestPatch, "{0}.{1}.{2}", NuGetVersion.Parse("1.3.0"), NuGetVersion.Parse("1.3.10"), VersionBump.None, true, CreateHistory("1.3.10", "1.3.20", false), "SppHotfix", "SppPatchStep");

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("A hotfix cannot use a version format");
    }

    [TestCase(VersioningMode.AutomaticLatestPatch, "{0}.{1}.{2}", "1.3.0", VersionBump.None)]
    [TestCase(VersioningMode.AlwaysIncrementPatch, null, "1.3.0", VersionBump.None)]
    public void Decide_When_ADivergedReleaseExistsButTheBuildIsNoHotfixCandidate_Then_ItShouldBeAnOrdinaryVersion(VersioningMode versioningMode, string? versionFormat, string projectVersion, VersionBump bump)
    {
        var result = Hotfix.Decide(HotfixMode.Auto, false, 10, versioningMode, versionFormat, NuGetVersion.Parse(projectVersion), NuGetVersion.Parse("1.3.10"), bump, true, CreateHistory("1.3.10", "1.3.20", false), "--hotfix", "--patch-step");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeFalse();
    }

    [TestCase("1.3.0", VersionBump.Minor)]
    [TestCase("1.3.0", VersionBump.Major)]
    [TestCase("1.4.0", VersionBump.None)]
    [TestCase("2.0.0", VersionBump.Patch)]
    public void Decide_When_ADetectedHotfixMovesToANewerLineInAPrerelease_Then_ItShouldBeAnOrdinaryVersion(string projectVersion, VersionBump bump)
    {
        var result = Hotfix.Decide(HotfixMode.Stage, true, 10, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse(projectVersion), NuGetVersion.Parse("1.3.10"), bump, false, CreateHistory("1.3.10", "1.3.20", false), "--hotfix", "--patch-step");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeFalse();
    }

    [TestCase("1.3.0", VersionBump.Minor, "the bump is minor")]
    [TestCase("1.3.0", VersionBump.Major, "the bump is major")]
    [TestCase("1.4.0", VersionBump.None, "the project version 1.4.0 is on a newer line than the base 1.3.10")]
    [TestCase("2.0.0", VersionBump.Patch, "the project version 2.0.0 is on a newer line than the base 1.3.10")]
    public void Decide_When_ADetectedHotfixMovesToANewerLineInAStableRelease_Then_ResultShouldBeAnError(string projectVersion, VersionBump bump, string expectedReason)
    {
        var result = Hotfix.Decide(HotfixMode.Stage, true, 10, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse(projectVersion), NuGetVersion.Parse("1.3.10"), bump, true, CreateHistory("1.3.10", "1.3.20", false), "--hotfix", "--patch-step");

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("detected as a hotfix of 1.3.10: 1.3.20 is released from a commit that HEAD has diverged from")
            .And.Contain(expectedReason)
            .And.Contain("set --hotfix to false");
    }

    [Test]
    public void Decide_When_AStableReleaseOnANewerLineHasDivergedFromAMarker_Then_TheErrorShouldSayThatItIsReserved()
    {
        var result = Hotfix.Decide(HotfixMode.Stage, true, 10, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse("1.4.0"), NuGetVersion.Parse("1.3.10"), VersionBump.None, true, CreateHistory("1.3.10", "1.3.20", false, true), "--hotfix", "--patch-step");

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("detected as a hotfix of 1.3.10: 1.3.20 is reserved by a pending marker for a commit that HEAD has diverged from");
    }

    [TestCase(false, "Hotfix of 1.3.10 (patch step 10, room 1.3.11 to 1.3.19): 1.3.20 is released from a commit that HEAD has diverged from")]
    [TestCase(true, "Hotfix of 1.3.10 (patch step 10, room 1.3.11 to 1.3.19): 1.3.20 is reserved by a pending marker for a commit that HEAD has diverged from")]
    public void GetDescription_Then_ItShouldSayWhetherTheDivergedReleaseIsReleasedOrReserved(bool isReserved, string expectedDescription)
    {
        Hotfix.GetDescription(NuGetVersion.Parse("1.3.10"), 10, CreateHistory("1.3.10", "1.3.20", false, isReserved)).Should().Be(expectedDescription);
    }

    [Test]
    public void Decide_When_ADetectedHotfixMovesToANewerLineButHotfixIsFalse_Then_ItShouldBeAnOrdinaryVersion()
    {
        var result = Hotfix.Decide(HotfixMode.Never, true, 10, VersioningMode.AutomaticLatestPatch, null, NuGetVersion.Parse("1.3.0"), NuGetVersion.Parse("1.3.10"), VersionBump.Minor, true, CreateHistory("1.3.10", "1.3.20", false), "--hotfix", "--patch-step");

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeFalse();
    }

    [TestCase("1.3.10", 10, "1.3.11 to 1.3.19")]
    [TestCase("1.3.11", 10, "1.3.12 to 1.3.19")]
    [TestCase("1.3.19", 10, "empty")]
    [TestCase("1.3.0", 100, "1.3.1 to 1.3.99")]
    [TestCase("1.3.10", 1, "empty")]
    public void GetRoomText_Then_ResultShouldBeExpected(string baseVersion, int patchStep, string expectedText)
    {
        Hotfix.GetRoomText(NuGetVersion.Parse(baseVersion), patchStep).Should().Be(expectedText);
    }

    private static GitReleaseHistory CreateHistory(string baseVersion, string? unmergedRelease, bool containsHead, bool isReserved = false)
    {
        var unmergedReleases = unmergedRelease == null
            ? Array.Empty<UnmergedRelease>()
            : new[] { new UnmergedRelease(NuGetVersion.Parse(unmergedRelease), "abc", containsHead) };
        return new GitReleaseHistory(NuGetVersion.Parse(baseVersion), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>(), unmergedReleases.ToList(), null, isReserved ? unmergedReleases.Select(x => x.Version).ToList() : null);
    }
}
