// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionFacadeReleaseTagTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AwesomeAssertions;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Base;
using Sundew.Base.Time;
using Sundew.Packaging.Git;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.Logging;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

[TestFixture]
public class VersionFacadeReleaseTagTests
{
    private const string PackageId = "Package";
    private const string ProjectFile = @"C:\repo\Source\Package\Package.csproj";
    private const string ProjectDirectory = @"C:\repo\Source\Package";
    private const string StageFilePath = @"C:\repo\artifacts\stage.json";
    private const string ProductionStageFile = @"{""schema"":1,""stage"":""production"",""versionStage"":""prod"",""buildPromotion"":""promoted"",""isStable"":true,""prefix"":"""",""postfix"":"""",""feedSource"":""https://api.nuget.org/v3/index.json"",""additionalFeedSources"":[],""pushSource"":""https://api.nuget.org/v3/index.json"",""symbolsPushSource"":null,""properties"":{""Configuration"":""Release""}}";
    private const string ProductionHotfixBranchStageFile = @"{""schema"":1,""stage"":""production"",""versionStage"":""prod"",""buildPromotion"":""none"",""isStable"":true,""hotfixBranch"":true,""prefix"":"""",""postfix"":"""",""feedSource"":""https://api.nuget.org/v3/index.json"",""additionalFeedSources"":[],""pushSource"":""https://api.nuget.org/v3/index.json"",""symbolsPushSource"":null,""properties"":{""Configuration"":""Release""}}";
    private const string NoneHotfixBranchStageFile = @"{""schema"":1,""stage"":""none"",""versionStage"":""none"",""buildPromotion"":""none"",""isStable"":false,""hotfixBranch"":true,""feedSource"":""C:\\local-feed"",""pushSource"":""C:\\local-feed"",""properties"":{""Configuration"":""Release""}}";
    private const string NoneStageFile = @"{""schema"":1,""stage"":""none"",""versionStage"":""none"",""buildPromotion"":""none"",""isStable"":false,""feedSource"":""C:\\local-feed"",""pushSource"":""C:\\local-feed"",""properties"":{""Configuration"":""Release""}}";
    private readonly List<string> messages = new();
    private readonly List<NuGetVersion> feedVersions = new();
    private string stageFileContent = ProductionStageFile;
    private IProjectPackageInfoProvider projectPackageInfoProvider = null!;
    private IGitReleaseHistoryProvider gitReleaseHistoryProvider = null!;
    private VersionFacade testee = null!;

    [SetUp]
    public void Setup()
    {
        this.messages.Clear();
        this.stageFileContent = ProductionStageFile;
        var fileSystem = New.Mock<IFileSystem>();
        var stageBuildLogger = New.Mock<IStageBuildLogger>();
        var nuGetSettingsLoadCommand = New.Mock<INuGetSettingsLoadCommand>();
        var latestPackageVersionCommand = New.Mock<ILatestPackageVersionCommand>();
        var dateTime = New.Mock<IDateTime>();
        this.projectPackageInfoProvider = New.Mock<IProjectPackageInfoProvider>();
        this.gitReleaseHistoryProvider = New.Mock<IGitReleaseHistoryProvider>();
        dateTime.SetupGet(x => x.UtcNow).Returns(new DateTime(2026, 12, 15, 10, 20, 30));
        nuGetSettingsLoadCommand.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new NuGetSettings(new PackageSource(@"C:\local-feed"), New.Mock<ISettings>(), Array.Empty<PackageSource>()));
        stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        this.feedVersions.Clear();
        this.feedVersions.Add(NuGetVersion.Parse("18.0.1"));
        latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), false, false))
            .Returns<string, IReadOnlyList<PackageSource>, NuGetVersion, bool, bool>((_, _, version, _, _) =>
                Task.FromResult(this.GetFeedVersions(version).FirstOrDefault()));
        latestPackageVersionCommand.Setup(x => x.GetMajorMinorVersions(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), false))
            .Returns<string, IReadOnlyList<PackageSource>, NuGetVersion, bool>((_, _, version, _) => Task.FromResult<IReadOnlyList<NuGetVersion>>(this.GetFeedVersions(version)));
        fileSystem.Setup(x => x.FileExists(StageFilePath)).Returns(true);
        fileSystem.Setup(x => x.ReadAllText(StageFilePath)).Returns(() => this.stageFileContent);
        this.ArrangeProject("v.{Version}");
        this.ArrangeTag("18.0.5");
        this.testee = new VersionFacade(
            this.projectPackageInfoProvider,
            new PackageVersioner(New.Mock<IPackageExistsCommand>(), latestPackageVersionCommand, New.Mock<ILogger>()),
            nuGetSettingsLoadCommand,
            dateTime,
            fileSystem,
            new PackageVersionLogger(stageBuildLogger, fileSystem),
            stageBuildLogger,
            this.gitReleaseHistoryProvider);
    }

    [TestCase("none", "18.0.6")]
    [TestCase("minor", "18.1.0")]
    [TestCase("major", "19.0.0")]
    public async Task GetVersionAsync_When_ProjectHasATagFormatAndNoBaseIsGiven_Then_TheHighestTagShouldBeTheBase(string bump, string expectedVersion)
    {
        var result = await this.testee.GetVersionAsync(CreateVerb(bump, null));

        result.Should().Be(0);
        this.messages.Should().Contain(x => x.StartsWith($"Version: {expectedVersion} ") && x.Contains("base: 18.0.5 from tag v.18.0.5"));
    }

    [Test]
    public async Task GetVersionAsync_When_BaseIsGiven_Then_ItShouldWinAndTagsShouldNotBeRead()
    {
        var result = await this.testee.GetVersionAsync(CreateVerb("none", "18.0.2"));

        result.Should().Be(0);
        this.messages.Should().Contain(x => x.StartsWith("Version: 18.0.3 "));
        this.gitReleaseHistoryProvider.Verify(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Test]
    public async Task GetVersionAsync_When_TagFormatIsGiven_Then_ItShouldWinOverTheProject()
    {
        this.ArrangeProject(null);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, "release/{Version}"));

        result.Should().Be(0);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(ProjectDirectory, It.Is<ReleaseTagFormat>(f => f.Format == "release/{Version}"), "Release-Note", null));
    }

    [Test]
    public async Task GetVersionAsync_When_NoTagFormatIsKnown_Then_TagsShouldNotBeRead()
    {
        this.ArrangeProject(null);

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null));

        result.Should().Be(0);
        this.messages.Should().Contain(x => x.StartsWith("Version: 18.0.2 "));
        this.gitReleaseHistoryProvider.Verify(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Test]
    public async Task GetVersionAsync_When_GitFails_Then_VersionShouldBeAsWithoutBase()
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(ProjectDirectory, It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), null)).Returns(R.Error("not a git repository"));

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null));

        result.Should().Be(0);
        this.messages.Should().Contain(x => x.Contains("not a git repository"));
        this.messages.Should().Contain(x => x.StartsWith("Version: 18.0.2 "));
    }

    [Test]
    public async Task GetVersionAsync_When_TagFormatIsInvalid_Then_ResultShouldBeAnError()
    {
        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, "v.1.0"));

        result.Should().Be(VersionFacade.ErrorExitCode);
    }

    [Test]
    public async Task GetVersionAsync_When_AReleaseAboveTheBoundaryIsNotMergedAndHeadHasDiverged_Then_VersionShouldBeAHotfix()
    {
        this.stageFileContent = ProductionHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", "1.3.0", "10");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.0", "1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, outputFormats: ["{Version}|{Base}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("Hotfix: on hotfix branch (stage production matched Hotfix), detecting");
        this.messages.Should().Contain(x => x.StartsWith("Hotfix of 1.3.10 (patch step 10, room 1.3.11 to 1.3.19): 1.3.20 is released"));
        this.messages.Should().Contain(x => x.StartsWith("Version: 1.3.11 ") && x.EndsWith("from tag v.1.3.10, hotfix)"));
        this.messages.Should().Contain("1.3.11|1.3.10|true");
    }

    [TestCase("none", "18.0.10")]
    [TestCase("minor", "18.1.0")]
    public async Task GetVersionAsync_When_PatchStepIsGiven_Then_ItShouldWinOverTheProjectAndTheVersionShouldBeTheNextMultipleOfTheStep(string bump, string expectedVersion)
    {
        this.ArrangeProject("v.{Version}", "18.0.0", "100");

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, null, patchStep: "10", outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain($"{expectedVersion}|false");
    }

    [Test]
    public async Task GetVersionAsync_When_HotfixIsTrueWithABase_Then_VersionShouldBeTheNextPatchOfTheBase()
    {
        this.ArrangeProject(null, "1.3.0");
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("patch", "1.3.10", patchStep: "10", hotfix: "true", outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("1.3.11|true");
    }

    [TestCase("minor", "1.3.0", "1.4.0-u20261215-102030-none|false")]
    [TestCase("none", "1.4.0", "1.4.0-u20261215-102030-none|false")]
    public async Task GetVersionAsync_When_ADivergedReleaseExistsButAPrereleaseMovesToANewerLine_Then_VersionShouldBeAnOrdinaryVersion(string bump, string projectVersion, string expectedOutput)
    {
        this.stageFileContent = NoneHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", projectVersion, "10");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, null, outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain(expectedOutput);
    }

    [TestCase("minor", "1.3.0", "the bump is minor")]
    [TestCase("none", "1.4.0", "the project version 1.4.0 is on a newer line than the base 1.3.10")]
    public async Task GetVersionAsync_When_ADivergedReleaseExistsButAStableReleaseMovesToANewerLine_Then_ItShouldFail(string bump, string projectVersion, string expectedReason)
    {
        this.stageFileContent = ProductionHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", projectVersion, "10");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, null, outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().NotBe(0);
        this.messages.Should().Contain(x => x.Contains("detected as a hotfix of 1.3.10") && x.Contains(expectedReason) && x.Contains("set --hotfix to false"));
    }

    [Test]
    public async Task GetVersionAsync_When_ADivergedReleaseExistsAndAStableReleaseMovesToANewerLineWithHotfixFalse_Then_VersionShouldBeAnOrdinaryVersion()
    {
        this.stageFileContent = ProductionHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", "1.3.0", "10");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("minor", null, hotfix: "false", outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("1.4.0|false");
    }

    [Test]
    public async Task GetVersionAsync_When_HotfixIsFalse_Then_ItShouldWinOverTheProjectAndTheDetection()
    {
        this.stageFileContent = ProductionHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", "1.3.0", "10", "true");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, hotfix: "false", outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("1.3.30|false");
        this.messages.Should().Contain("Hotfix: --hotfix false: not a hotfix, although on hotfix branch (stage production matched Hotfix)");
    }

    [TestCase("none", "1.3.0", "1.3.30|false")]
    [TestCase("minor", "1.3.0", "1.4.0|false")]
    [TestCase("none", "1.4.0", "1.4.0|false")]
    public async Task GetVersionAsync_When_ADivergedReleaseExistsButTheStageFileIsNotOnAHotfixBranch_Then_VersionShouldBeAnOrdinaryVersion(string bump, string projectVersion, string expectedOutput)
    {
        this.ArrangeProject("v.{Version}", projectVersion, "10");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, null, outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain(expectedOutput);
        this.messages.Should().Contain("Hotfix: not a hotfix branch, so not a hotfix");
    }

    [TestCase("auto", null)]
    [TestCase(null, "Auto")]
    public async Task GetVersionAsync_When_HotfixIsAutoAndTheStageFileIsNotOnAHotfixBranch_Then_VersionShouldBeADetectedHotfix(string? hotfix, string? projectHotfix)
    {
        this.ArrangeProject("v.{Version}", "1.3.0", "10", projectHotfix);
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, hotfix: hotfix, outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("1.3.11|true");
        this.messages.Should().Contain("Hotfix: --hotfix auto: detecting although not a hotfix branch");
    }

    [Test]
    public async Task GetVersionAsync_When_APrereleaseStageFileIsOnAHotfixBranch_Then_VersionShouldBeAPrereleaseOfTheHotfix()
    {
        this.stageFileContent = NoneHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", "1.3.0", "10");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("1.3.11-u20261215-102030-none|true");
    }

    [Test]
    public async Task GetVersionAsync_When_TheStageFileIsOnAHotfixBranchWithPatchStep1_Then_VersionShouldBeAnOrdinaryPatchWithoutAnError()
    {
        this.stageFileContent = ProductionHotfixBranchStageFile;
        this.ArrangeProject("v.{Version}", "1.3.0", "1");
        this.ArrangeTag("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb("none", null, outputFormats: ["{Version}|{Hotfix}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("1.3.21|false");
        this.messages.Should().NotContain(x => x.StartsWith("Hotfix"));
    }

    [TestCase("none", "1.3.10", "3", null, "The patch step must be 1, 10 or 100: 3")]
    [TestCase("none", "1.3.10", "10", "maybe", "The hotfix must be empty (as the stage says: detected on a hotfix branch), auto (detected), true or false: maybe")]
    [TestCase("none", "1.3.10", "1", "true", "--hotfix true needs a --patch-step of 10 or 100")]
    [TestCase("minor", "1.3.10", "10", "true", "A hotfix can only be a patch: the bump is minor")]
    [TestCase("none", null, "10", "true", "A hotfix needs a base")]
    [TestCase("none", "1.3.19", "10", "true", "room is full")]
    [TestCase("none", "1.3.10", "10", "true", "1.3.11 already is in its room (1.3.11 to 1.3.19): 1.3.10 already has a hotfix. " + Hotfix.RoomAdvice)]
    public async Task GetVersionAsync_When_AHotfixCannotBeMade_Then_ResultShouldBeAnErrorWithAClearMessage(string bump, string? baseVersion, string patchStep, string? hotfix, string expectedMessage)
    {
        this.ArrangeProject(null, "1.3.0");
        this.ArrangeFeed("1.3.10", "1.3.11", "1.3.20");

        var result = await this.testee.GetVersionAsync(CreateVerb(bump, baseVersion, patchStep: patchStep, hotfix: hotfix));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains(expectedMessage));
    }

    private static VersionVerb CreateVerb(string bump, string? baseVersion, string? tagFormat = null, string? patchStep = null, string? hotfix = null, List<string>? outputFormats = null)
    {
        return new VersionVerb(ProjectFile, StageFilePath, bump, baseVersion, tagFormat: tagFormat, patchStep: patchStep, hotfix: hotfix, outputFormats: outputFormats);
    }

    private void ArrangeProject(string? releaseTagFormat, string projectVersion = "18.0.0", string? patchStep = null, string? hotfix = null)
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, It.IsAny<string?>())).Returns(new ProjectPackageInfo(PackageId, projectVersion, releaseTagFormat, null, patchStep, hotfix));
    }

    private void ArrangeTag(string version, params (string Version, bool ContainsHead)[] unmergedReleases)
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(ProjectDirectory, It.IsAny<ReleaseTagFormat>(), "Release-Note", null))
            .Returns(R.Success(new GitReleaseHistory(
                NuGetVersion.Parse(version),
                Array.Empty<string>(),
                Array.Empty<ReleaseNotesLine>(),
                unmergedReleases.Select(x => new UnmergedRelease(NuGetVersion.Parse(x.Version), "sha", x.ContainsHead)).ToList())));
    }

    private void ArrangeFeed(params string[] versions)
    {
        this.feedVersions.Clear();
        this.feedVersions.AddRange(versions.Select(NuGetVersion.Parse));
    }

    private List<NuGetVersion> GetFeedVersions(NuGetVersion version)
    {
        return this.feedVersions.Where(x => x.Major == version.Major && x.Minor == version.Minor && !x.IsPrerelease).OrderByDescending(x => x).ToList();
    }
}
