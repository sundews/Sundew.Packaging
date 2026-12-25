// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageBuildFacadeTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AwesomeAssertions;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Base.Time;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.Logging;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

/// <summary>
/// Guards the behaviour of stage-build, which shares the stage options, the output options and the logger with spt stage and spt version.
/// </summary>
[TestFixture]
public class StageBuildFacadeTests
{
    private const string PackageId = "Package";
    private const string ProjectFile = @"C:\repo\Source\Package\Package.csproj";
    private const string WorkingDirectory = @"C:\repo\Source\Package";
    private const string LocalSource = @"C:\local-feed";
    private const string PromotionRegex = @"=>\s*release";
    private const string VersionFormats = "{Version}|{FullVersion}|{Stage}|{VersionStage}|{BuildPromotion}|{Configuration}|{PushSource}";
    private static readonly DateTime BuildDateTime = new(2026, 12, 14, 10, 20, 30);
    private readonly List<string> messages = new();
    private IFileSystem fileSystem = null!;
    private IStageBuildLogger stageBuildLogger = null!;
    private INuGetSettingsInitializationCommand nuGetSettingsInitializationCommand = null!;
    private IProjectPackageInfoProvider projectPackageInfoProvider = null!;
    private ILatestPackageVersionCommand latestPackageVersionCommand = null!;
    private StageBuildFacade testee = null!;

    [SetUp]
    public void Setup()
    {
        this.messages.Clear();
        this.fileSystem = New.Mock<IFileSystem>();
        this.stageBuildLogger = New.Mock<IStageBuildLogger>();
        this.nuGetSettingsInitializationCommand = New.Mock<INuGetSettingsInitializationCommand>();
        this.projectPackageInfoProvider = New.Mock<IProjectPackageInfoProvider>();
        this.latestPackageVersionCommand = New.Mock<ILatestPackageVersionCommand>();
        var dateTime = New.Mock<IDateTime>();
        dateTime.SetupGet(x => x.UtcNow).Returns(BuildDateTime);
        this.nuGetSettingsInitializationCommand.Setup(x => x.Initialize(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new NuGetSettings(new PackageSource(LocalSource), New.Mock<ISettings>(), Array.Empty<PackageSource>()));
        this.stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), false, false))
            .Returns<string, IReadOnlyList<PackageSource>, NuGetVersion, bool, bool>((id, sources, version, includePatch, allowPrerelease) =>
                Task.FromResult(version.Major == 18 && version.Minor == 0 ? NuGetVersion.Parse("18.0.3") : null));
        this.ArrangeProjectVersion("18.0.0");
        this.testee = new StageBuildFacade(
            this.projectPackageInfoProvider,
            new PackageVersioner(New.Mock<IPackageExistsCommand>(), this.latestPackageVersionCommand, New.Mock<ILogger>()),
            this.nuGetSettingsInitializationCommand,
            dateTime,
            this.fileSystem,
            new PackageVersionLogger(this.stageBuildLogger, this.fileSystem),
            this.stageBuildLogger);
    }

    [TestCase("refs/heads/release/18.1", "18.0.4|18.0.4|production|prod|none|Release|https://api.nuget.org/v3/index.json")]
    [TestCase("refs/heads/main", "18.0.4-u20261214-102030-ci|18.0.4-u20261214-102030-ci|integration|ci|none|Debug|https://api.nuget.org/v3/index.json")]
    [TestCase("refs/heads/feature/login/form", "18.0.4-u20261214-102030-dev-login-form|18.0.4-u20261214-102030-dev-login-form|development|dev|none|Debug|https://dev.example/api/v2/package")]
    [TestCase("refs/pull/12/merge", @"18.0.4-u20261214-102030-none|18.0.4-u20261214-102030-none|none|none|none|Release|C:\local-feed")]
    public async Task GetVersionAsync_Then_OutputShouldDescribeTheStageAndVersion(string stage, string expectedOutput)
    {
        await this.testee.GetVersionAsync(CreateVerb(stage, outputFormats: [VersionFormats]));

        this.messages.Should().Equal(expectedOutput);
    }

    [Test]
    public async Task GetVersionAsync_When_CommitMessageMatchesThePromotionRegex_Then_ProductionShouldBePromotedAndStable()
    {
        await this.testee.GetVersionAsync(CreateVerb("refs/heads/main", "Fixed something => release", PromotionRegex, outputFormats: [VersionFormats]));

        this.messages.Should().Equal(
            @"Matching ""Fixed something => release"" to ""=>\s*release"" with result: build promoted",
            "18.0.4|18.0.4|production|prod|promoted|Release|https://api.nuget.org/v3/index.json");
    }

    [Test]
    public async Task GetVersionAsync_Then_ApiKeysMetadataAndVersionPartsShouldBeOutput()
    {
        await this.testee.GetVersionAsync(CreateVerb("refs/heads/feature/login/form", metadata: "abc", outputFormats: ["{PackageId}|{FullVersion}|{Metadata}|{ApiKey}|{SymbolsApiKey}|{SymbolsPushSource}|{VersionMajor}.{VersionMinor}.{VersionPatch}|{VersionRelease}|{WorkingDirectory}|{DevFeedSource}"]));

        this.messages.Should().Equal(@"Package|18.0.4-u20261214-102030-dev-login-form+abc|abc|DEV-KEY|DEV-KEY|https://dev.example/symbols|18.0.4|u20261214-102030-dev-login-form|C:\repo\Source\Package| -s https://dev.example/v3/index.json");
    }

    [TestCase("refs/heads/develop", "post", "18.0.4-u20261214-102030-dev-post")]
    [TestCase("refs/heads/feature/login/form", "post", "18.0.4-u20261214-102030-dev-login-form")]
    [TestCase("refs/heads/feature/login/form", "", "18.0.4-u20261214-102030-dev-login-form")]
    public async Task GetVersionAsync_When_PrereleasePostfixIsSpecified_Then_ItShouldOnlyBeUsedWhenTheStageRegexHasNoPostfix(string stage, string prereleasePostfix, string expectedFullVersion)
    {
        await this.testee.GetVersionAsync(CreateVerb(stage, prereleasePostfix: prereleasePostfix, outputFormats: ["{FullVersion}"]));

        this.messages.Should().Equal(expectedFullVersion);
    }

    [Test]
    public async Task GetVersionAsync_When_PrereleaseFormatIsSpecified_Then_PostfixShouldNotBeSanitized()
    {
        await this.testee.GetVersionAsync(CreateVerb("refs/heads/feature/login/form", prereleaseFormat: "u{DateTime}-{Stage}-{Postfix}", outputFormats: ["{FullVersion}"]));

        this.messages.Should().Equal("18.0.4-u20261214-102030-dev-login/form");
    }

    [Test]
    public async Task GetVersionAsync_Then_NuGetSettingsShouldBeInitializedInTheWorkingDirectory()
    {
        await this.testee.GetVersionAsync(CreateVerb("refs/heads/main"));

        this.nuGetSettingsInitializationCommand.Verify(x => x.Initialize(WorkingDirectory, "Local-SPP", It.IsAny<string>()), Times.Once);
        this.projectPackageInfoProvider.Verify(x => x.GetPackageInfo(ProjectFile, "Release"), Times.Once);
    }

    [Test]
    public async Task GetVersionAsync_When_ProjectVersionCannotBeParsed_Then_OnlyAMessageShouldBeReported()
    {
        this.ArrangeProjectVersion("not-a-version");

        await this.testee.GetVersionAsync(CreateVerb("refs/heads/main", outputFormats: [VersionFormats]));

        this.messages.Should().Equal("Could not parse package version: not-a-version");
    }

    [Test]
    public async Task GetVersionAsync_When_ProjectCannotBeEvaluated_Then_ExceptionShouldBeReportedAndRethrown()
    {
        var exception = new InvalidOperationException("No project");
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(It.IsAny<string>(), It.IsAny<string?>())).Throws(exception);

        var act = () => this.testee.GetVersionAsync(CreateVerb("refs/heads/main"));

        await act.Should().ThrowAsync<InvalidOperationException>();
        this.stageBuildLogger.Verify(x => x.Exception(exception), Times.Once);
    }

    [TestCase("10", null, "18.0.10")]
    [TestCase(null, "100", "18.0.100")]
    [TestCase("10", "100", "18.0.10")]
    [TestCase(null, null, "18.0.4")]
    [TestCase("", "1", "18.0.4")]
    public async Task GetVersionAsync_When_PatchStepIsSet_Then_VersionShouldBeTheNextMultipleOfTheStep(string? patchStep, string? projectPatchStep, string expectedVersion)
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, It.IsAny<string?>())).Returns(new ProjectPackageInfo(PackageId, "18.0.0", PatchStep: projectPatchStep));

        await this.testee.GetVersionAsync(CreateVerb("refs/heads/release/18.1", outputFormats: ["{Version}"], patchStep: patchStep));

        this.messages.Should().Equal(expectedVersion);
    }

    [Test]
    public async Task GetVersionAsync_When_AFeedCannotBeReached_Then_VersioningExceptionShouldBeThrownWithoutOutput()
    {
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), false, false))
            .ThrowsAsync(new VersioningException("unreachable"));

        var act = () => this.testee.GetVersionAsync(CreateVerb("refs/heads/release/18.0"));

        (await act.Should().ThrowAsync<VersioningException>()).Which.Message.Should().Be("unreachable");
        this.messages.Should().BeEmpty();
        this.stageBuildLogger.Verify(x => x.Exception(It.IsAny<Exception>()), Times.Never);
    }

    [Test]
    public async Task GetVersionAsync_When_PatchStepIsInvalid_Then_VersioningExceptionShouldBeThrown()
    {
        var act = () => this.testee.GetVersionAsync(CreateVerb("refs/heads/release/18.1", patchStep: "7"));

        (await act.Should().ThrowAsync<VersioningException>()).Which.Message.Should().Contain("1, 10 or 100: 7");
    }

    private static StageBuildVerb CreateVerb(
        string stage,
        string? buildPromotionInput = null,
        string? buildPromotionRegex = null,
        string? prereleasePostfix = null,
        string? prereleaseFormat = null,
        string? metadata = null,
        List<string>? outputFormats = null,
        string? patchStep = null)
    {
        return new StageBuildVerb(
            ProjectFile,
            stage,
            StageFacadeTests.Production,
            StageFacadeTests.Integration,
            StageFacadeTests.Development,
            StageFacadeTests.NoStage,
            buildPromotionInput,
            buildPromotionRegex,
            "Release",
            WorkingDirectory,
            VersioningMode.AutomaticLatestPatch,
            null,
            prereleasePostfix,
            prereleaseFormat,
            metadata,
            null,
            null,
            outputFormats,
            patchStep);
    }

    private void ArrangeProjectVersion(string projectVersion)
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, It.IsAny<string?>())).Returns(new ProjectPackageInfo(PackageId, projectVersion));
    }
}
