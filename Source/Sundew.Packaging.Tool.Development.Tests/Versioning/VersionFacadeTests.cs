// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionFacadeTests.cs" company="Sundews">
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

[TestFixture]
public class VersionFacadeTests
{
    private const string PackageId = "Package";
    private const string ProjectFile = @"C:\repo\Source\Package\Package.csproj";
    private const string StageFilePath = @"C:\repo\artifacts\stage.json";
    private const string ProductionStageFile = @"{""schema"":1,""stage"":""production"",""versionStage"":""prod"",""buildPromotion"":""promoted"",""isStable"":true,""prefix"":"""",""postfix"":"""",""feedSource"":""https://api.nuget.org/v3/index.json"",""additionalFeedSources"":[],""pushSource"":""https://api.nuget.org/v3/index.json"",""symbolsPushSource"":null,""properties"":{""Configuration"":""Release""}}";
    private const string DevelopmentStageFile = @"{""schema"":1,""stage"":""development"",""versionStage"":""dev"",""buildPromotion"":""none"",""isStable"":false,""prefix"":"""",""postfix"":""login/form"",""feedSource"":""https://dev.example/v3/index.json"",""additionalFeedSources"":[""https://api.nuget.org/v3/index.json""],""pushSource"":""https://dev.example/api/v2/package"",""symbolsPushSource"":""https://dev.example/symbols"",""properties"":{""Configuration"":""Debug"",""DevFeedSource"":"" -s https://dev.example/v3/index.json""},""unknownField"":42}";
    private const string NoneStageFile = @"{""schema"":1,""stage"":""none"",""versionStage"":""none"",""buildPromotion"":""none"",""isStable"":false,""feedSource"":""C:\\local-feed"",""pushSource"":""C:\\local-feed"",""properties"":{""Configuration"":""Release""}}";
    private static readonly DateTime BuildDateTime = new(2026, 12, 14, 10, 20, 30);
    private readonly List<string> messages = new();
    private IFileSystem fileSystem = null!;
    private IStageBuildLogger stageBuildLogger = null!;
    private INuGetSettingsLoadCommand nuGetSettingsLoadCommand = null!;
    private IProjectPackageInfoProvider projectPackageInfoProvider = null!;
    private ILatestPackageVersionCommand latestPackageVersionCommand = null!;
    private VersionFacade testee = null!;

    [SetUp]
    public void Setup()
    {
        this.messages.Clear();
        this.fileSystem = New.Mock<IFileSystem>();
        this.stageBuildLogger = New.Mock<IStageBuildLogger>();
        this.nuGetSettingsLoadCommand = New.Mock<INuGetSettingsLoadCommand>();
        this.projectPackageInfoProvider = New.Mock<IProjectPackageInfoProvider>();
        this.latestPackageVersionCommand = New.Mock<ILatestPackageVersionCommand>();
        var dateTime = New.Mock<IDateTime>();
        dateTime.SetupGet(x => x.UtcNow).Returns(BuildDateTime);
        this.nuGetSettingsLoadCommand.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new NuGetSettings(new PackageSource(@"C:\local-feed"), New.Mock<ISettings>(), Array.Empty<PackageSource>()));
        this.stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), false, false))
            .Returns<string, IReadOnlyList<PackageSource>, NuGetVersion, bool, bool>((id, sources, version, includePatch, allowPrerelease) =>
                Task.FromResult(version.Major == 18 && version.Minor == 0 ? NuGetVersion.Parse("18.0.3") : null));
        this.ArrangeProjectVersion("18.0.0");
        this.ArrangeStageFile(ProductionStageFile);
        this.testee = new VersionFacade(
            this.projectPackageInfoProvider,
            new PackageVersioner(New.Mock<IPackageExistsCommand>(), this.latestPackageVersionCommand, New.Mock<ILogger>()),
            this.nuGetSettingsLoadCommand,
            dateTime,
            this.fileSystem,
            new PackageVersionLogger(this.stageBuildLogger, this.fileSystem),
            this.stageBuildLogger);
    }

    [TestCase("18.0.0", "18.0.3", "none", "18.0.4|none|18.0.3")]
    [TestCase("18.0.0", "18.0.3", "patch", "18.0.4|patch|18.0.3")]
    [TestCase("18.0.0", "18.0.3", "", "18.0.4|none|18.0.3")]
    [TestCase("18.0.0", "18.0.3", "minor", "18.1.0|minor|18.0.3")]
    [TestCase("18.0.0", "18.0.3", "Major", "19.0.0|major|18.0.3")]
    [TestCase("18.1.0", "18.0.3", "minor", "18.1.0|minor|18.0.3")]
    [TestCase("18.0.0", "", "none", "18.0.4|none|")]
    [TestCase("18.0.0", null, "minor", "18.1.0|minor|")]
    public async Task GetVersionAsync_When_StageIsStable_Then_VersionShouldFollowTheLineRule(string projectVersion, string? baseVersion, string bump, string expectedOutput)
    {
        this.ArrangeProjectVersion(projectVersion);

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, baseVersion, outputFormats: ["{Version}|{Bump}|{Base}"]));

        result.Should().Be(0);
        this.messages.Should().Contain(expectedOutput);
    }

    [TestCase("none", "18.0.4-u20261214-102030-dev-login-form+abc")]
    [TestCase("minor", "18.1.0-u20261214-102030-dev-login-form+abc")]
    public async Task GetVersionAsync_When_StageIsPrerelease_Then_FullVersionShouldHaveTheStageLabelAndMetadata(string bump, string expectedFullVersion)
    {
        this.ArrangeStageFile(DevelopmentStageFile);

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, "18.0.3", metadata: "abc", outputFormats: ["{FullVersion}|{Stage}|{VersionStage}|{Configuration}|{PushSource}"]));

        result.Should().Be(0);
        this.messages.Should().Contain($"{expectedFullVersion}|development|dev|Debug|https://dev.example/api/v2/package");
    }

    [Test]
    public async Task GetVersionAsync_When_PrereleaseOptionsAreSpecified_Then_TheyShouldOverrideTheStageFile()
    {
        this.ArrangeStageFile(DevelopmentStageFile);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, prereleaseFormat: "{Prefix}-u{DateTime}-{Stage}-{Postfix}", prereleasePrefix: "pre", prereleasePostfix: "post", outputFormats: ["{FullVersion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("18.0.4-pre-u20261214-102030-dev-post");
    }

    [Test]
    public async Task GetVersionAsync_When_PrereleasePrefixAndPostfixAreEmpty_Then_PrefixAndPostfixOfTheStageFileShouldBeUsed()
    {
        this.ArrangeStageFile(DevelopmentStageFile);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, prereleasePrefix: string.Empty, prereleasePostfix: string.Empty, outputFormats: ["{FullVersion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("18.0.4-u20261214-102030-dev-login-form");
    }

    [Test]
    public async Task GetVersionAsync_When_PrereleaseFormatIsSpecified_Then_PostfixShouldBeSanitized()
    {
        this.ArrangeStageFile(DevelopmentStageFile);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, prereleaseFormat: "{Prefix}-u{DateTime}-{Stage}-{Postfix}", prereleasePrefix: "a/b", outputFormats: ["{FullVersion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("18.0.4-a-b-u20261214-102030-dev-login-form");
    }

    [TestCase(VersioningMode.AutomaticLatestPatch, "18.0.4-u20261214-102030-none")]
    [TestCase(VersioningMode.NoChange, "18.0.4-u20261214-102030-none")]
    [TestCase(VersioningMode.AlwaysIncrementPatch, "18.0.4-u20261214-102030-none")]
    [TestCase(VersioningMode.IncrementPatchIfStableExistForPrerelease, "18.0.4-u20261214-102030-none")]
    public async Task GetVersionAsync_When_FeedsDoNotContainTheBase_Then_VersionShouldStillBeAboveTheBase(VersioningMode versioningMode, string expectedFullVersion)
    {
        this.ArrangeStageFile(NoneStageFile);
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync((NuGetVersion?)null);

        var result = await this.testee.GetVersionAsync(CreateVerb("patch", "18.0.3", versioningMode: versioningMode, outputFormats: ["{FullVersion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain(expectedFullVersion);
    }

    [Test]
    public async Task GetVersionAsync_When_VersionIsFourPartAndTheFeedsDoNotContainTheBase_Then_RevisionShouldBeAboveTheBase()
    {
        this.ArrangeProjectVersion("18.0.0.0");
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), true, false))
            .ReturnsAsync((NuGetVersion?)null);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", "18.0.3.2", versioningMode: VersioningMode.AutomaticLatestRevision, outputFormats: ["{FullVersion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("18.0.3.3");
    }

    [Test]
    public async Task GetVersionAsync_When_VersionFormatIsSpecifiedAndTheLineIsRaised_Then_TheFormatShouldApplyToTheRaisedLine()
    {
        var result = await this.testee.GetVersionAsync(CreateVerb("minor", "18.0.3", versionFormat: "{Major}.{Minor}.{Patch}.7", outputFormats: ["{FullVersion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("18.1.0.7");
    }

    [Test]
    public async Task GetVersionAsync_When_ForceVersionIsSpecified_Then_ItShouldWin()
    {
        var result = await this.testee.GetVersionAsync(CreateVerb("major", "18.0.3", forceVersion: "5.6.7", outputFormats: ["{Version}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("5.6.7");
    }

    [Test]
    public async Task GetVersionAsync_Then_VersionPartsPackageIdAndWorkingDirectoryShouldBeOutput()
    {
        var result = await this.testee.GetVersionAsync(CreateVerb("minor", "18.0.3", outputFormats: ["{PackageId}|{VersionMajor}.{VersionMinor}.{VersionPatch}|{WorkingDirectory}|{BuildPromotion}"]));

        result.Should().Be(0);
        this.messages.Should().Contain(@"Package|18.1.0|C:\repo\Source\Package|promoted");
        this.nuGetSettingsLoadCommand.Verify(x => x.Load(@"C:\repo\Source\Package", "Local-SPP", It.IsAny<string>()), Times.Once);
    }

    [TestCase(null, "Release")]
    [TestCase("Debug", "Debug")]
    public async Task GetVersionAsync_Then_ProjectShouldBeEvaluatedWithTheExpectedConfiguration(string? configuration, string expectedConfiguration)
    {
        await this.testee.GetVersionAsync(CreateVerb("none", null, configuration: configuration));

        this.projectPackageInfoProvider.Verify(x => x.GetPackageInfo(ProjectFile, expectedConfiguration), Times.Once);
    }

    [Test]
    public async Task GetVersionAsync_When_StageFileDoesNotExist_Then_ResultShouldBeAnError()
    {
        this.fileSystem.Setup(x => x.FileExists(StageFilePath)).Returns(false);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains("does not exist"));
    }

    [TestCase(@"{""schema"":2,""stage"":""production""}", "schema 2")]
    [TestCase(@"{""stage"":""production""}", "schema 0")]
    [TestCase(@"{""schema"":1}", "does not contain a stage")]
    [TestCase(@"{""schema"":1,""stage"":""production"",""buildPromotion"":""sometimes""}", "unknown build promotion")]
    [TestCase(@"not json", "could not be read")]
    [TestCase(@"", "could not be read")]
    public async Task GetVersionAsync_When_StageFileIsInvalid_Then_ResultShouldBeAnError(string stageFile, string expectedMessagePart)
    {
        this.ArrangeStageFile(stageFile);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains(expectedMessagePart));
    }

    [TestCase("huge", null, "Unknown bump: huge")]
    [TestCase("minor", "x.y", "Could not parse the base version: x.y")]
    public async Task GetVersionAsync_When_BumpOrBaseIsInvalid_Then_ResultShouldBeAnError(string bump, string? baseVersion, string expectedMessagePart)
    {
        var result = await this.testee.GetVersionAsync(CreateVerb(bump, baseVersion));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains(expectedMessagePart));
    }

    [Test]
    public async Task GetVersionAsync_When_StageHasADisabledSource_Then_ResultShouldBeAnError()
    {
        this.ArrangeStageFile(@"{""schema"":1,""stage"":""integration"",""versionStage"":""ci"",""feedSource"":""-"",""pushSource"":""-""}");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, outputFormats: ["{Version}"]));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains("disabled"));
    }

    [Test]
    public async Task GetVersionAsync_When_ProjectVersionCannotBeParsed_Then_ResultShouldBeAnError()
    {
        this.ArrangeProjectVersion("not-a-version");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain("Could not parse package version: not-a-version");
    }

    private static VersionVerb CreateVerb(
        string bump,
        string? baseVersion,
        string? prereleaseFormat = null,
        string? prereleasePrefix = null,
        string? prereleasePostfix = null,
        string? metadata = null,
        string? forceVersion = null,
        string? configuration = null,
        VersioningMode versioningMode = VersioningMode.AutomaticLatestPatch,
        string? versionFormat = null,
        List<string>? outputFormats = null)
    {
        return new VersionVerb(
            ProjectFile,
            StageFilePath,
            bump,
            baseVersion,
            prereleaseFormat,
            prereleasePrefix,
            prereleasePostfix,
            metadata,
            versioningMode,
            versionFormat,
            forceVersion,
            configuration,
            null,
            outputFormats);
    }

    private void ArrangeProjectVersion(string projectVersion)
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, It.IsAny<string?>())).Returns(new ProjectPackageInfo(PackageId, projectVersion));
    }

    private void ArrangeStageFile(string stageFile)
    {
        this.fileSystem.Setup(x => x.FileExists(StageFilePath)).Returns(true);
        this.fileSystem.Setup(x => x.ReadAllText(StageFilePath)).Returns(stageFile);
    }
}
