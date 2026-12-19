// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionLineTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using AwesomeAssertions;
using global::NuGet.Versioning;
using NUnit.Framework;
using Sundew.Packaging.Versioning;

[TestFixture]
public class VersionLineTests
{
    [TestCase("18.0.0", "18.0.3", VersionBump.None, "18.0.4")]
    [TestCase("18.0.0", "18.0.3", VersionBump.Patch, "18.0.4")]
    [TestCase("18.0.0", "18.0.3", VersionBump.Minor, "18.1.0")]
    [TestCase("18.0.0", "18.0.3", VersionBump.Major, "19.0.0")]
    [TestCase("18.1.0", "18.0.3", VersionBump.Minor, "18.1.0")]
    [TestCase("18.1.0", "18.0.3", VersionBump.None, "18.1.0")]
    [TestCase("18.1.0", "18.0.3", VersionBump.Major, "19.0.0")]
    [TestCase("19.0.0", "18.0.3", VersionBump.Major, "19.0.0")]
    [TestCase("18.0.2", "18.0.3", VersionBump.None, "18.0.4")]
    [TestCase("18.0.5", "18.0.3", VersionBump.None, "18.0.5")]
    [TestCase("18.0.0", "18.1.2", VersionBump.None, "18.1.3")]
    [TestCase("18.0.0", "18.1.2", VersionBump.Minor, "18.2.0")]
    [TestCase("18.0.0", null, VersionBump.None, "18.0.0")]
    [TestCase("18.0.0", null, VersionBump.Minor, "18.1.0")]
    [TestCase("18.0.0", null, VersionBump.Major, "19.0.0")]
    [TestCase("18.0.0", "17.4.0", VersionBump.Minor, "18.0.0")]
    public void GetVersion_Then_ResultShouldBeMaxOfProjectLineAndBumpedBaseLineAndAboveTheBase(string projectVersion, string? baseVersion, VersionBump bump, string expectedVersion)
    {
        var result = VersionLine.GetVersion(NuGetVersion.Parse(projectVersion), baseVersion == null ? null : NuGetVersion.Parse(baseVersion), bump, VersioningMode.AutomaticLatestPatch);

        result.ToNormalizedString().Should().Be(expectedVersion);
    }

    [TestCase(VersioningMode.AutomaticLatestPatch, "18.0.3", "18.0.4")]
    [TestCase(VersioningMode.NoChange, "18.0.3", "18.0.4")]
    [TestCase(VersioningMode.IncrementPatchIfStableExistForPrerelease, "18.0.3", "18.0.4")]
    [TestCase(VersioningMode.AlwaysIncrementPatch, "18.0.3", "18.0.3")]
    [TestCase(VersioningMode.AutomaticLatestRevision, "18.0.3.2", "18.0.3.3")]
    [TestCase(VersioningMode.AutomaticLatestRevision, "18.0.3", "18.0.3.1")]
    [TestCase(VersioningMode.AutomaticLatestPatch, "18.0.4-beta", "18.0.4")]
    [TestCase(VersioningMode.AlwaysIncrementPatch, "18.0.4-beta", "18.0.4")]
    public void GetVersion_When_ProjectVersionIsBelowTheBase_Then_ResultShouldBeTheMinimumVersionOfTheVersioningMode(VersioningMode versioningMode, string baseVersion, string expectedVersion)
    {
        var result = VersionLine.GetVersion(NuGetVersion.Parse("18.0.0"), NuGetVersion.Parse(baseVersion), VersionBump.None, versioningMode);

        result.ToNormalizedString().Should().Be(expectedVersion);
    }

    [Test]
    public void GetVersion_When_LineIsRaised_Then_MetadataOfProjectVersionShouldBeKept()
    {
        var result = VersionLine.GetVersion(NuGetVersion.Parse("18.0.0+abc"), NuGetVersion.Parse("18.0.3"), VersionBump.Minor, VersioningMode.AutomaticLatestPatch);

        result.ToFullString().Should().Be("18.1.0+abc");
    }

    [Test]
    public void GetVersion_When_ProjectVersionIsRaisedAboveTheBase_Then_ReleaseLabelsAndMetadataOfProjectVersionShouldBeKept()
    {
        var result = VersionLine.GetVersion(NuGetVersion.Parse("18.0.0-beta+abc"), NuGetVersion.Parse("18.0.3"), VersionBump.Patch, VersioningMode.AutomaticLatestPatch);

        result.ToFullString().Should().Be("18.0.4-beta+abc");
    }

    [TestCase("1.3.0", "1.3.10", VersionBump.None, 10, "1.3.20")]
    [TestCase("1.3.0", "1.3.11", VersionBump.None, 10, "1.3.20")]
    [TestCase("1.3.0", "1.3.11", VersionBump.Patch, 10, "1.3.20")]
    [TestCase("1.3.0", "1.3.0", VersionBump.None, 100, "1.3.100")]
    [TestCase("1.3.0", "1.3.10", VersionBump.Minor, 10, "1.4.0")]
    [TestCase("1.3.0", "1.3.10", VersionBump.Major, 10, "2.0.0")]
    [TestCase("1.3.25", "1.3.10", VersionBump.None, 10, "1.3.25")]
    [TestCase("0.1.0", "0.1.0", VersionBump.None, 10, "0.1.10")]
    [TestCase("1.3.0", "1.3.10", VersionBump.None, 1, "1.3.11")]
    public void GetVersion_When_PatchStepIsSet_Then_ResultShouldBeAtLeastTheNextOrdinaryPatchAfterTheBase(string projectVersion, string baseVersion, VersionBump bump, int patchStep, string expectedVersion)
    {
        var result = VersionLine.GetVersion(NuGetVersion.Parse(projectVersion), NuGetVersion.Parse(baseVersion), bump, VersioningMode.AutomaticLatestPatch, patchStep);

        result.ToNormalizedString().Should().Be(expectedVersion);
    }

    [TestCase("1.3.0", "1.3.10", VersionBump.None, "1.3.11")]
    [TestCase("1.3.0", "1.3.10", VersionBump.Patch, "1.3.11")]
    [TestCase("1.3.25", "1.3.10", VersionBump.None, "1.3.11")]
    [TestCase("1.3.0-beta", "1.3.10", VersionBump.None, "1.3.11-beta")]
    public void GetVersion_When_Hotfix_Then_ResultShouldBeTheNextPatchOfTheBase(string projectVersion, string baseVersion, VersionBump bump, string expectedVersion)
    {
        var result = VersionLine.GetVersion(NuGetVersion.Parse(projectVersion), NuGetVersion.Parse(baseVersion), bump, VersioningMode.AutomaticLatestPatch, 10, true);

        result.ToNormalizedString().Should().Be(expectedVersion);
    }

    [TestCase(VersionBump.Minor)]
    [TestCase(VersionBump.Major)]
    public void GetVersion_When_HotfixHasAMinorOrMajorBump_Then_ArgumentExceptionShouldBeThrown(VersionBump bump)
    {
        var action = () => VersionLine.GetVersion(NuGetVersion.Parse("1.3.0"), NuGetVersion.Parse("1.3.10"), bump, VersioningMode.AutomaticLatestPatch, 10, true);

        action.Should().Throw<ArgumentException>();
    }

    [Test]
    public void GetVersion_When_HotfixHasNoBase_Then_ArgumentNullExceptionShouldBeThrown()
    {
        var action = () => VersionLine.GetVersion(NuGetVersion.Parse("1.3.0"), null, VersionBump.None, VersioningMode.AutomaticLatestPatch, 10, true);

        action.Should().Throw<ArgumentNullException>();
    }

    [TestCase(VersioningMode.AutomaticLatestPatch, "1.3.10", 10, false, "1.3.20.0")]
    [TestCase(VersioningMode.AutomaticLatestPatch, "1.3.11", 10, false, "1.3.20.0")]
    [TestCase(VersioningMode.AutomaticLatestPatch, "1.3.10", 10, true, "1.3.11.0")]
    [TestCase(VersioningMode.AutomaticLatestPatch, "1.3.10", 100, false, "1.3.100.0")]
    [TestCase(VersioningMode.AutomaticLatestPatch, "1.3.10", 1, false, "1.3.11.0")]
    [TestCase(VersioningMode.AutomaticLatestPatch, "1.3.20-beta", 10, false, "1.3.20.0")]
    [TestCase(VersioningMode.NoChange, "1.3.10", 10, false, "1.3.11.0")]
    [TestCase(VersioningMode.IncrementPatchIfStableExistForPrerelease, "1.3.10", 10, false, "1.3.11.0")]
    [TestCase(VersioningMode.AlwaysIncrementPatch, "1.3.10", 10, false, "1.3.10.0")]
    [TestCase(VersioningMode.AutomaticLatestRevision, "1.3.10", 10, false, "1.3.10.1")]
    public void GetMinimumVersion_Then_ResultShouldBeExpected(VersioningMode versioningMode, string baseVersion, int patchStep, bool isHotfix, string expectedVersion)
    {
        var result = VersionLine.GetMinimumVersion(NuGetVersion.Parse(baseVersion), versioningMode, patchStep, isHotfix);

        result.ToString().Should().Be(expectedVersion);
    }

    [TestCase(null, VersionBump.None)]
    [TestCase("", VersionBump.None)]
    [TestCase(" ", VersionBump.None)]
    [TestCase("none", VersionBump.None)]
    [TestCase("Patch", VersionBump.Patch)]
    [TestCase("MINOR", VersionBump.Minor)]
    [TestCase(" major ", VersionBump.Major)]
    public void TryParseBump_When_BumpIsKnown_Then_ResultShouldBeExpectedBump(string? bumpText, VersionBump expectedBump)
    {
        var result = VersionLine.TryParseBump(bumpText, out var bump);

        result.Should().BeTrue();
        bump.Should().Be(expectedBump);
    }

    [TestCase("1")]
    [TestCase("minor2")]
    [TestCase("revision")]
    public void TryParseBump_When_BumpIsUnknown_Then_ResultShouldBeFalse(string bumpText)
    {
        var result = VersionLine.TryParseBump(bumpText, out _);

        result.Should().BeFalse();
    }
}
