// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageVersionerTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Development.Tests.Internal;

using System;
using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using Moq;
using NuGet.Configuration;
using NuGet.Versioning;
using Sundew.Base.Time;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.Logging;
using Xunit;

public class PackageVersionerTests
{
    private const string AnyPackageId = "Package.Id";
    private const string AnyPushSource = @"Ignored => c:\temp\ignored";
    private static readonly DateTime BuildDateTime = new(2016, 01, 08, 17, 36, 13);
    private readonly IDateTime dateTime = New.Mock<IDateTime>();
    private readonly PackageVersioner testee;
    private readonly ILatestPackageVersionCommand latestPackageVersionCommand;

    public PackageVersionerTests()
    {
        this.latestPackageVersionCommand = New.Mock<ILatestPackageVersionCommand>();
        this.testee = new PackageVersioner(New.Mock<IPackageExistsCommand>(), this.latestPackageVersionCommand, New.Mock<ILogger>());
        this.dateTime.SetupGet(x => x.UtcNow).Returns(new DateTime(2016, 01, 08, 17, 36, 13));
    }

    [Theory]
    [InlineData("1.2.3")]
    [InlineData("1.2.3-pre")]
    public void GetVersion_When_ForceVersionIsSet_Then_ResultShouldBeExpectedVersion(string expectedVersion)
    {
        var result = this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse("4.5.6"),
            null,
            expectedVersion,
            VersioningMode.AlwaysIncrementPatch,
            new SelectedStage(Stage.Parse(AnyPushSource, "beta", "beta", false, null, null, null, null, true, BuildPromotion.None)!),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty);

        result.ToNormalizedString().Should().Be(expectedVersion);
    }

    [Theory]
    [InlineData("1.0.1", VersioningMode.NoChange, "dev", "1.0.1-u20160108-173613-dev")]
    [InlineData("2.0.0", VersioningMode.NoChange, "pre", "2.0.0-u20160108-173613-pre")]
    [InlineData("3.0.2", VersioningMode.NoChange, "ci", "3.0.2-u20160108-173613-ci")]
    [InlineData("1.0.1", VersioningMode.AlwaysIncrementPatch, "dev", "1.0.2-u20160108-173613-dev")]
    [InlineData("2.0.0", VersioningMode.AlwaysIncrementPatch, "pre", "2.0.1-u20160108-173613-pre")]
    [InlineData("3.0.2", VersioningMode.AlwaysIncrementPatch, "ci", "3.0.3-u20160108-173613-ci")]
    [InlineData("3.0", VersioningMode.AlwaysIncrementPatch, "ci", "3.0.1-u20160108-173613-ci")]
    public void GetVersion_Then_ResultToFullStringShouldBeExpectedResult(string versionNumber, VersioningMode versioningMode, string stage, string expectedResult)
    {
        var result = this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse(versionNumber),
            null,
            null,
            versioningMode,
            new SelectedStage(Stage.Parse(AnyPushSource, stage, stage, false, null, null, null, null, true, BuildPromotion.None)!),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Theory]
    [InlineData("3.0", VersioningMode.AutomaticLatestPatch, "ci", null, "3.0.0-u20160108-173613-ci")]
    [InlineData("3.0", VersioningMode.AutomaticLatestPatch, "ci", "3.0.2", "3.0.3-u20160108-173613-ci")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "ci", null, "3.0.1-u20160108-173613-ci")]
    [InlineData("3.0", VersioningMode.AutomaticLatestRevision, "ci", "3.0.2", "3.0.2.1-u20160108-173613-ci")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "ci", "3.0.1.10", "3.0.1.11-u20160108-173613-ci")]
    public void GetVersion_When_UsingAutomaticVersioning_Then_ResultToFullStringShouldBeExpectedResult(string versionNumber, VersioningMode versioningMode, string stage, string? latestVersion, string expectedResult)
    {
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(
                AnyPackageId,
                It.IsAny<IReadOnlyList<PackageSource>>(),
                It.IsAny<NuGetVersion>(),
                It.IsAny<bool>(),
                It.IsAny<bool>()))
            .ReturnsAsync(latestVersion == null ? null : NuGetVersion.Parse(latestVersion));

        var result = this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse(versionNumber),
            null,
            null,
            versioningMode,
            new SelectedStage(Stage.Parse(AnyPushSource, stage, stage, false, null, null, null, null, true, BuildPromotion.None)!),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Theory]
    [InlineData("3.0", VersioningMode.AutomaticLatestPatch, null, "3.0.0")]
    [InlineData("3.0", VersioningMode.AutomaticLatestPatch, "3.0.2", "3.0.3")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, null, "3.0.1")]
    [InlineData("3.0", VersioningMode.AutomaticLatestRevision, "3.0.3", "3.0.3.1")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "3.0.1.10", "3.0.1.11")]
    public void GetVersion_When_UsingAutomaticVersioningAndIsStable_Then_ResultToFullStringShouldBeExpectedResult(string versionNumber, VersioningMode versioningMode, string? latestVersion, string expectedResult)
    {
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(
                AnyPackageId,
                It.IsAny<IReadOnlyList<PackageSource>>(),
                It.IsAny<NuGetVersion>(),
                It.IsAny<bool>(),
                It.IsAny<bool>()))
            .ReturnsAsync(latestVersion == null ? null : NuGetVersion.Parse(latestVersion));

        var result = this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse(versionNumber),
            null,
            null,
            versioningMode,
            new SelectedStage(Stage.Parse(AnyPushSource, "ci", "ci", true, null, null, null, null, true, BuildPromotion.None)!),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Theory]
    [InlineData("3.0", VersioningMode.AutomaticLatestPatch, "ci", null, "3.0.0-u20160108-173613-ci")]
    [InlineData("3.0", VersioningMode.AutomaticLatestPatch, "ci", "3.0.2", "3.0.3-u20160108-173613-ci")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "ci", null, "3.0.1-u20160108-173613-ci")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "ci", "3.0.1.0", "3.0.1.1-u20160108-173613-ci")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "ci", "3.0.1", "3.0.1.1-u20160108-173613-ci")]
    [InlineData("3.0", VersioningMode.AutomaticLatestRevision, "ci", "3.0.2", "3.0.2.1-u20160108-173613-ci")]
    [InlineData("3.0.1", VersioningMode.AutomaticLatestRevision, "ci", "3.0.1.10", "3.0.1.11-u20160108-173613-ci")]
    public void GetVersion_When_UsingFallbackPrereleaseFormat_Then_ResultToFullStringShouldBeExpectedResult(string versionNumber, VersioningMode versioningMode, string stage, string? latestVersion, string expectedResult)
    {
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(
                AnyPackageId,
                It.IsAny<IReadOnlyList<PackageSource>>(),
                It.IsAny<NuGetVersion>(),
                It.IsAny<bool>(),
                It.IsAny<bool>()))
            .ReturnsAsync(latestVersion == null ? null : NuGetVersion.Parse(latestVersion));

        var result = this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse(versionNumber),
            null,
            null,
            versioningMode,
            new SelectedStage(Stage.Parse(AnyPushSource, stage, stage, false, "u{1}-{3}-{4}-{5}-{0}", null, null, null, true, BuildPromotion.None)!),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Theory]
    [InlineData("{1}-{3}-{4}-{5}-{0}", "metadata", "3.0.1.11-u20160108-173613-metadata-ci+20160108-173613-metadata-ci")]
    [InlineData("{1}-{3}-{4}-{5}-{0}", "", "3.0.1.11-u20160108-173613-ci+20160108-173613-ci")]
    [InlineData("{1}-{3}-{4}-{5}-{0}", null, "3.0.1.11-u20160108-173613-ci+20160108-173613-ci")]
    public void GetVersion_When_UsingFallbackPrereleaseFormat1_Then_ResultToFullStringShouldBeExpectedResult(string metadataFormat, string? metadata, string expectedResult)
    {
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(
                AnyPackageId,
                It.IsAny<IReadOnlyList<PackageSource>>(),
                It.IsAny<NuGetVersion>(),
                It.IsAny<bool>(),
                It.IsAny<bool>()))
            .ReturnsAsync(NuGetVersion.Parse("3.0.1.10"));
        var result = this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse("3.0.1"),
            null,
            null,
            VersioningMode.AutomaticLatestRevision,
            new SelectedStage(Stage.Parse(AnyPushSource, "ci", "ci", false, "u{1}-{3}-{4}-{5}-{0}", null, null, null, true, BuildPromotion.None)!),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            metadata,
            metadataFormat,
            string.Empty);

        result.ToFullString().Should().Be(expectedResult);
    }

    [Theory]
    [InlineData("1.3", "1.3.0", null, 10, "1.3.10")]
    [InlineData("1.3", "1.3.10", null, 10, "1.3.20")]
    [InlineData("1.3", "1.3.11", null, 10, "1.3.20")]
    [InlineData("1.3", "1.3.19", null, 10, "1.3.20")]
    [InlineData("1.3", null, "1.3.11", 10, "1.3.20")]
    [InlineData("1.3", "1.3.10", "1.3.11", 10, "1.3.20")]
    [InlineData("1.3", null, null, 10, "1.3.0")]
    [InlineData("1.3.5", null, null, 10, "1.3.5")]
    [InlineData("1.3", "1.3.0", null, 100, "1.3.100")]
    [InlineData("1.3", "1.3.150", null, 100, "1.3.200")]
    [InlineData("0.1", "0.1.0", null, 10, "0.1.10")]
    [InlineData("1.3", "1.3.11", null, 1, "1.3.12")]
    [InlineData("1.3", "1.3.9", "1.3.7", 1, "1.3.10")]
    public void GetVersion_When_AutomaticLatestPatchHasAPatchStep_Then_ResultShouldBeTheNextMultipleOfTheStepAfterTheLatest(string versionNumber, string? latestVersion, string? releasedVersion, int patchStep, string expectedResult)
    {
        this.ArrangeLatestVersion(latestVersion);

        var result = this.GetVersion(versionNumber, "ci", true, releasedVersion, patchStep);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Fact]
    public void GetVersion_When_AutomaticLatestPatchHasAPatchStepAndIsPrerelease_Then_ResultShouldBeAPrereleaseOfTheNextMultipleOfTheStep()
    {
        this.ArrangeLatestVersion("1.3.11");

        var result = this.GetVersion("1.3", "ci", false, null, 10);

        result.ToNormalizedString().Should().Be("1.3.20-u20160108-173613-ci");
    }

    [Theory]
    [InlineData(VersioningMode.AlwaysIncrementPatch, "3.0.2", "3.0.3")]
    [InlineData(VersioningMode.NoChange, "3.0.2", "3.0.2")]
    [InlineData(VersioningMode.IncrementPatchIfStableExistForPrerelease, "3.0.2", "3.0.2")]
    public void GetVersion_When_VersioningModeIsNotAutomaticLatestPatch_Then_PatchStepShouldBeIgnored(VersioningMode versioningMode, string versionNumber, string expectedResult)
    {
        var result = this.testee.GetVersion(AnyPackageId, NuGetVersion.Parse(versionNumber), null, null, versioningMode, CreateStage("ci", true), new[] { new PackageSource(AnyPushSource) }, BuildDateTime, null, null, string.Empty, null, 10);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(1000)]
    public void GetVersion_When_PatchStepIsInvalid_Then_ArgumentOutOfRangeExceptionShouldBeThrown(int patchStep)
    {
        var action = () => this.GetVersion("1.3", "ci", true, null, patchStep);

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(true, "1.3.11")]
    [InlineData(false, "1.3.11-u20160108-173613-ci")]
    public void GetVersion_When_Hotfix_Then_ResultShouldBeTheNextPatchOfTheBaseEvenWhenTheFeedHasAHigherVersion(bool isStable, string expectedResult)
    {
        this.ArrangeLatestVersion("1.3.20");
        this.ArrangeVersions("1.3.20", "1.3.10", "1.3.0");

        var result = this.GetVersion("1.3", "ci", isStable, "1.3.10", 10, true);

        result.ToNormalizedString().Should().Be(expectedResult);
    }

    [Fact]
    public void GetVersion_When_HotfixAndTheRoomHasOnlyPrereleases_Then_ResultShouldBeTheNextPatchOfTheBase()
    {
        this.ArrangeVersions("1.3.20", "1.3.11-beta", "1.3.10");

        var result = this.GetVersion("1.3", "ci", true, "1.3.10", 10, true);

        result.ToNormalizedString().Should().Be("1.3.11");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GetVersion_When_HotfixAndTheFeedHasAVersionInTheRoom_Then_VersioningExceptionShouldBeThrown(bool isStable)
    {
        this.ArrangeVersions("1.3.20", "1.3.11", "1.3.10");

        var action = () => this.GetVersion("1.3", "ci", isStable, "1.3.10", 10, true);

        action.Should().Throw<VersioningException>().Which.Message.Should().Contain("1.3.11").And.Contain("1.3.11 to 1.3.19").And.Contain(Hotfix.RoomAdvice);
    }

    [Fact]
    public void GetVersion_When_HotfixAndAReleaseTagIsInTheRoom_Then_VersioningExceptionShouldBeThrown()
    {
        this.ArrangeVersions("1.3.20", "1.3.10");

        var action = () => this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse("1.3"),
            null,
            null,
            VersioningMode.AutomaticLatestPatch,
            CreateStage("ci", true),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty,
            NuGetVersion.Parse("1.3.10"),
            10,
            true,
            new[] { NuGetVersion.Parse("1.3.20"), NuGetVersion.Parse("1.3.12") });

        action.Should().Throw<VersioningException>().Which.Message.Should().Contain("1.3.12 already is in its room");
    }

    [Theory]
    [InlineData("1.3.19", 10)]
    [InlineData("1.3.99", 100)]
    public void GetVersion_When_HotfixAndTheRoomIsFull_Then_VersioningExceptionShouldBeThrown(string baseVersion, int patchStep)
    {
        this.ArrangeVersions();

        var action = () => this.GetVersion("1.3", "ci", true, baseVersion, patchStep, true);

        action.Should().Throw<VersioningException>().Which.Message.Should().Contain("room is full").And.Contain(Hotfix.RoomAdvice);
    }

    [Fact]
    public void GetVersion_When_HotfixWithoutBase_Then_VersioningExceptionShouldBeThrown()
    {
        var action = () => this.GetVersion("1.3", "ci", true, null, 10, true);

        action.Should().Throw<VersioningException>();
    }

    [Fact]
    public void GetVersion_When_HotfixWithAVersionFormat_Then_VersioningExceptionShouldBeThrown()
    {
        this.ArrangeVersions();

        var action = () => this.testee.GetVersion(AnyPackageId, NuGetVersion.Parse("1.3.11"), "{0}.{1}.{2}", null, VersioningMode.AutomaticLatestPatch, CreateStage("ci", true), new[] { new PackageSource(AnyPushSource) }, BuildDateTime, null, null, string.Empty, NuGetVersion.Parse("1.3.10"), 10, true);

        action.Should().Throw<VersioningException>().Which.Message.Should().Contain("A hotfix cannot use a version format");
    }

    [Fact]
    public void GetVersion_When_HotfixAndForceVersionIsSet_Then_ForceVersionShouldWin()
    {
        var result = this.testee.GetVersion(AnyPackageId, NuGetVersion.Parse("1.3"), null, "1.3.20", VersioningMode.AutomaticLatestPatch, CreateStage("ci", true), new[] { new PackageSource(AnyPushSource) }, BuildDateTime, null, null, string.Empty, NuGetVersion.Parse("1.3.10"), 10, true);

        result.ToNormalizedString().Should().Be("1.3.20");
    }

    private static SelectedStage CreateStage(string stage, bool isStable)
    {
        return new SelectedStage(Stage.Parse(AnyPushSource, stage, stage, isStable, null, null, null, null, true, BuildPromotion.None)!);
    }

    private NuGetVersion GetVersion(string versionNumber, string stage, bool isStable, string? releasedVersion, int patchStep, bool isHotfix = false)
    {
        return this.testee.GetVersion(
            AnyPackageId,
            NuGetVersion.Parse(versionNumber),
            null,
            null,
            VersioningMode.AutomaticLatestPatch,
            CreateStage(stage, isStable),
            new[] { new PackageSource(AnyPushSource) },
            BuildDateTime,
            null,
            null,
            string.Empty,
            releasedVersion == null ? null : NuGetVersion.Parse(releasedVersion),
            patchStep,
            isHotfix);
    }

    private void ArrangeLatestVersion(string? latestVersion)
    {
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(
                AnyPackageId,
                It.IsAny<IReadOnlyList<PackageSource>>(),
                It.IsAny<NuGetVersion>(),
                It.IsAny<bool>(),
                It.IsAny<bool>()))
            .ReturnsAsync(latestVersion == null ? null : NuGetVersion.Parse(latestVersion));
    }

    private void ArrangeVersions(params string[] versions)
    {
        this.latestPackageVersionCommand.Setup(x => x.GetMajorMinorVersions(
                AnyPackageId,
                It.IsAny<IReadOnlyList<PackageSource>>(),
                It.IsAny<NuGetVersion>(),
                false))
            .ReturnsAsync(versions.Select(NuGetVersion.Parse).ToList());
    }
}