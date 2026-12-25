// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionFacadePendingMarkerTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AwesomeAssertions;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Base.Time;
using Sundew.Packaging.Git;
using Sundew.Packaging.Tool.Development.Tests.Git;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.Logging;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

/// <summary>
/// Tests from the tags and pending markers of a real git repository to the version. Unless a test says otherwise, the project is at 1.3.0 with patch step 10,
/// HEAD has the tag v.1.3.10 in its history, and the feed does not have any later release yet.
/// </summary>
[TestFixture]
public class VersionFacadePendingMarkerTests
{
    private const string PackageId = "Package";
    private const string StageFilePath = @"C:\repo\artifacts\stage.json";
    private const string StableStageFile = @"{""schema"":1,""stage"":""production"",""versionStage"":""prod"",""buildPromotion"":""none"",""isStable"":true,""feedSource"":""https://api.nuget.org/v3/index.json"",""pushSource"":""https://api.nuget.org/v3/index.json"",""properties"":{}}";
    private const string StableHotfixBranchStageFile = @"{""schema"":1,""stage"":""production"",""versionStage"":""prod"",""buildPromotion"":""none"",""isStable"":true,""hotfixBranch"":true,""feedSource"":""https://api.nuget.org/v3/index.json"",""pushSource"":""https://api.nuget.org/v3/index.json"",""properties"":{}}";
    private const string PrereleaseStageFile = @"{""schema"":1,""stage"":""none"",""versionStage"":""none"",""buildPromotion"":""none"",""isStable"":false,""feedSource"":""C:\\local-feed"",""pushSource"":""C:\\local-feed"",""properties"":{}}";
    private const string PrereleaseHotfixBranchStageFile = @"{""schema"":1,""stage"":""none"",""versionStage"":""none"",""buildPromotion"":""none"",""isStable"":false,""hotfixBranch"":true,""feedSource"":""C:\\local-feed"",""pushSource"":""C:\\local-feed"",""properties"":{}}";
    private readonly List<string> messages = new();
    private readonly List<NuGetVersion> feedVersions = new();
    private string stageFileContent = StableStageFile;
    private GitTestRepository repository = null!;
    private IProjectPackageInfoProvider projectPackageInfoProvider = null!;
    private VersionFacade testee = null!;

    private string ProjectFile => Path.Combine(this.repository.Directory, "Package.csproj");

    [SetUp]
    public void Setup()
    {
        this.repository = GitTestRepository.Create();
        this.messages.Clear();
        this.feedVersions.Clear();
        this.feedVersions.Add(NuGetVersion.Parse("1.3.10"));
        this.stageFileContent = StableStageFile;
        var fileSystem = New.Mock<IFileSystem>();
        var stageBuildLogger = New.Mock<IStageBuildLogger>();
        var nuGetSettingsLoadCommand = New.Mock<INuGetSettingsLoadCommand>();
        var latestPackageVersionCommand = New.Mock<ILatestPackageVersionCommand>();
        var dateTime = New.Mock<IDateTime>();
        this.projectPackageInfoProvider = New.Mock<IProjectPackageInfoProvider>();
        dateTime.SetupGet(x => x.UtcNow).Returns(new DateTime(2026, 12, 20, 10, 20, 30));
        nuGetSettingsLoadCommand.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new NuGetSettings(new PackageSource(@"C:\local-feed"), New.Mock<ISettings>(), Array.Empty<PackageSource>()));
        stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), It.IsAny<bool>(), false))
            .Returns<string, IReadOnlyList<PackageSource>, NuGetVersion, bool, bool>((_, _, version, _, _) => Task.FromResult(this.GetFeedVersions(version).FirstOrDefault()));
        latestPackageVersionCommand.Setup(x => x.GetMajorMinorVersions(PackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), false))
            .Returns<string, IReadOnlyList<PackageSource>, NuGetVersion, bool>((_, _, version, _) => Task.FromResult<IReadOnlyList<NuGetVersion>>(this.GetFeedVersions(version)));
        fileSystem.Setup(x => x.FileExists(StageFilePath)).Returns(true);
        fileSystem.Setup(x => x.ReadAllText(StageFilePath)).Returns(() => this.stageFileContent);
        this.ArrangeProject();
        this.testee = new VersionFacade(
            this.projectPackageInfoProvider,
            new PackageVersioner(New.Mock<IPackageExistsCommand>(), latestPackageVersionCommand, New.Mock<ILogger>()),
            nuGetSettingsLoadCommand,
            dateTime,
            fileSystem,
            new PackageVersionLogger(stageBuildLogger, fileSystem),
            stageBuildLogger,
            new GitReleaseHistoryProvider(new GitCommandRunner()));
    }

    [TearDown]
    public void TearDown()
    {
        this.repository.Dispose();
    }

    [TestCase(StableStageFile, true, "1.3.30")]
    [TestCase(StableStageFile, false, "1.3.30")]
    [TestCase(PrereleaseStageFile, true, "1.3.30-u20261220-102030-none")]
    public async Task GetVersionAsync_When_AMarkerIsInTheHistoryOfHead_Then_ItShouldBeTheBase(string stageFile, bool isAnnotated, string expectedVersion)
    {
        this.stageFileContent = stageFile;
        this.CommitWithTag("v.1.3.10");
        this.repository.Commit("Release");
        this.repository.Mark("v.1.3.20", isAnnotated: isAnnotated);
        this.repository.Commit("Feature");

        await this.VersionShouldBe(expectedVersion);

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.20 from marker refs/versioneer/pending/v.1.3.20)"));
    }

    [TestCase(StableStageFile, "1.3.30")]
    [TestCase(PrereleaseStageFile, "1.3.30-u20261220-102030-none")]
    public async Task GetVersionAsync_When_AMarkerIsNotInTheHistoryOfHead_Then_ItsVersionShouldNotBeTaken(string stageFile, string expectedVersion)
    {
        this.stageFileContent = stageFile;
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.3.20"));
        this.repository.Commit("Feature");

        await this.VersionShouldBe(expectedVersion);

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.10 from tag v.1.3.10)"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task GetVersionAsync_When_AReleaseTagIsNotInTheHistoryOfHeadAndNotOnTheFeed_Then_ItsVersionShouldNotBeTaken(bool hasLeftoverMarker)
    {
        // vnr complete pushes the tag before it deletes the marker, and a clone keeps a completed marker until it prunes: the version must not get lost between the two.
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() =>
        {
            this.repository.Tag("v.1.3.20");
            if (hasLeftoverMarker)
            {
                this.repository.Mark("v.1.3.20");
            }
        });
        this.repository.Commit("Feature");

        await this.VersionShouldBe("1.3.30");
    }

    [TestCase(true, "10", "1.4.10")]
    [TestCase(true, "1", "1.4.1")]
    [TestCase(false, "10", "1.4.10")]
    public async Task GetVersionAsync_When_ThereIsNoBaseAndTheNewLineIsTaken_Then_ItsVersionShouldNotBeTaken(bool hasLeftoverMarker, string patchStep, string expectedVersion)
    {
        this.repository.Commit("Initial");
        this.OnOtherBranch(() =>
        {
            this.repository.Tag("v.1.4.0");
            if (hasLeftoverMarker)
            {
                this.repository.Mark("v.1.4.0");
            }
        });

        await this.VersionShouldBe(expectedVersion, bump: "minor", patchStep: patchStep);

        this.messages.Should().Contain("No stable release tag matching v.* or pending marker matching refs/versioneer/pending/v.* is merged into HEAD.");
        this.messages.Should().Contain(x => x.EndsWith("base: none)"));
    }

    [TestCase("1.4.0", "none", "10", "1.4.10")]
    [TestCase("1.4.0", "none", "1", "1.4.1")]
    [TestCase("1.3.0", "minor", "10", "1.4.10")]
    public async Task GetVersionAsync_When_ThereIsNoBaseAndAMarkerIsOnTheTargetLine_Then_ItsVersionShouldNotBeTaken(string projectVersion, string bump, string patchStep, string expectedVersion)
    {
        this.ArrangeProject(projectVersion);
        this.repository.Commit("Initial");
        this.OnOtherBranch(() => this.repository.Mark("v.1.4.0"));

        await this.VersionShouldBe(expectedVersion, bump: bump, patchStep: patchStep);
    }

    [TestCase("1.4.0", "none")]
    [TestCase("1.3.0", "minor")]
    public async Task GetVersionAsync_When_TheBuildMovesToALineWithAMarker_Then_ItsVersionShouldNotBeTaken(string projectVersion, string bump)
    {
        this.ArrangeProject(projectVersion);
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.4.0"));

        await this.VersionShouldBe("1.4.10", bump: bump);
    }

    [Test]
    public async Task GetVersionAsync_When_AMarkerInTheHistoryOfHeadIsTaggedOnAnotherCommit_Then_ItShouldNotBeTheBaseButItsVersionShouldStayTaken()
    {
        this.CommitWithTag("v.1.3.10");
        this.repository.Commit("Release");
        this.repository.Mark("v.1.3.20");
        this.OnOtherBranch(() => this.repository.Tag("v.1.3.20.0"));

        await this.VersionShouldBe("1.3.30");

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.10 from tag v.1.3.10)"));
    }

    [Test]
    public async Task GetVersionAsync_When_ATagAndItsMarkerAreInTheHistoryOfHead_Then_TheTagShouldBeTheBase()
    {
        this.CommitWithTag("v.1.3.10");
        this.CommitWithTag("v.1.3.20");
        this.repository.Mark("v.1.3.20");

        await this.VersionShouldBe("1.3.30");

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.20 from tag v.1.3.20)"));
    }

    [Test]
    public async Task GetVersionAsync_When_LogDecorateIsFull_Then_TagsShouldStillBeFound()
    {
        this.repository.Git("config", "log.decorate", "full");
        this.CommitWithTag("v.1.3.10");
        this.CommitWithTag("v.1.3.20");
        this.repository.Mark("v.1.3.20");

        await this.VersionShouldBe("1.3.30");

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.20 from tag v.1.3.20)"));
    }

    [Test]
    public async Task GetVersionAsync_When_AFailedReleaseLeftItsMarkerAndTheNextOneIsTagged_Then_TheTagShouldBeTheBase()
    {
        this.CommitWithTag("v.1.3.10");
        this.repository.Commit("Failed release");
        this.repository.Mark("v.1.3.20");
        this.CommitWithTag("v.1.3.30");

        await this.VersionShouldBe("1.3.40");

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.30 from tag v.1.3.30)"));
    }

    [Test]
    public async Task GetVersionAsync_When_ForceVersionIsTheOwnMarker_Then_ItShouldWin()
    {
        this.CommitWithTag("v.1.3.10");
        this.repository.Commit("Release");
        this.repository.Mark("v.1.3.20");

        await this.VersionShouldBe("1.3.20", forceVersion: "1.3.20");
    }

    [Test]
    public async Task GetVersionAsync_When_BaseIsGiven_Then_MarkersShouldNotBeRead()
    {
        this.CommitWithTag("v.1.3.10");
        this.repository.Mark("v.1.3.20");

        await this.VersionShouldBe("1.3.20", baseVersion: "1.3.10");
    }

    [TestCase(StableHotfixBranchStageFile, "1.3.11")]
    [TestCase(PrereleaseHotfixBranchStageFile, "1.3.11-u20261220-102030-none")]
    public async Task GetVersionAsync_When_AHotfixBranchHasDivergedFromAMarker_Then_VersionShouldBeAHotfix(string stageFile, string expectedVersion)
    {
        this.stageFileContent = stageFile;
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.3.20"));
        this.repository.Commit("Fix");

        await this.VersionShouldBe(expectedVersion, true);

        this.messages.Should().Contain("Hotfix of 1.3.10 (patch step 10, room 1.3.11 to 1.3.19): 1.3.20 is reserved by a pending marker for a commit that HEAD has diverged from");
    }

    [Test]
    public async Task GetVersionAsync_When_AHotfixBranchIsInTheHistoryOfAMarker_Then_VersionShouldBeAnOrdinaryPatch()
    {
        this.stageFileContent = StableHotfixBranchStageFile;
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.3.20"));

        await this.VersionShouldBe("1.3.30");
    }

    [Test]
    public async Task GetVersionAsync_When_AStaleBuildHasDivergedFromAHigherMarker_Then_VersionShouldStillBeAnOrdinaryPatch()
    {
        // HEAD is an older commit of the history of v.1.3.20. The marker of 1.3.30 on another branch must not turn it into a hotfix.
        this.stageFileContent = StableHotfixBranchStageFile;
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.3.30"));
        this.repository.Commit("Stale");
        this.OnOtherBranch(() => this.repository.Tag("v.1.3.20"));

        await this.VersionShouldBe("1.3.40");
    }

    [Test]
    public async Task GetVersionAsync_When_AMarkerIsInTheRoomOfTheBase_Then_AnOrdinaryVersionShouldBeTheNextPatchOfTheStep()
    {
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.3.11"));
        this.repository.Commit("Feature");

        await this.VersionShouldBe("1.3.20");
    }

    [Test]
    public async Task GetVersionAsync_When_AMarkerIsInTheRoomOfTheBase_Then_AHotfixShouldBeRefused()
    {
        this.stageFileContent = StableHotfixBranchStageFile;
        this.CommitWithTag("v.1.3.10");
        this.OnOtherBranch(() => this.repository.Mark("v.1.3.11"));
        this.OnOtherBranch(() => this.repository.Tag("v.1.3.20"));
        this.repository.Commit("Fix");

        var result = await this.testee.GetVersionAsync(this.CreateVerb());

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.StartsWith("A hotfix of 1.3.10 is refused: 1.3.11 (reserved by a pending marker) already is in its room"));
    }

    [Test]
    public async Task GetVersionAsync_When_AMarkerBelongsToAnotherUnit_Then_ItShouldNotCount()
    {
        this.CommitWithTag("v.1.3.10");
        this.repository.Mark("Unit/v.1.3.20");

        await this.VersionShouldBe("1.3.20");
    }

    [Test]
    public async Task GetVersionAsync_When_TheTagFormatHasAUnit_Then_OnlyTheMarkersOfTheUnitShouldCount()
    {
        this.CommitWithTag("Unit/v.1.3.10");
        this.repository.Mark("v.1.3.40");
        this.repository.Mark("Unit/v.1.3.20");

        await this.VersionShouldBe("1.3.30", tagFormat: "Unit/v.{Version}");

        this.messages.Should().Contain(x => x.EndsWith("base: 1.3.20 from marker refs/versioneer/pending/Unit/v.1.3.20)"));
    }

    [TestCase("refs/release/pending/", null, "1.3.40")]
    [TestCase("refs/other/", "refs/release/pending/", "1.3.40")]
    [TestCase("refs/other/", null, "1.3.20")]
    [TestCase(null, null, "1.3.30")]
    public async Task GetVersionAsync_When_AMarkerPrefixIsSet_Then_OnlyItsMarkersShouldCountAndTheOptionShouldWinOverTheProject(string? projectMarkerPrefix, string? markerPrefix, string expectedVersion)
    {
        this.ArrangeProject(markerPrefix: projectMarkerPrefix);
        this.CommitWithTag("v.1.3.10");
        this.repository.Mark("v.1.3.20");
        this.repository.Mark("v.1.3.30", prefix: "refs/release/pending/");

        await this.VersionShouldBe(expectedVersion, markerPrefix: markerPrefix);
    }

    [TestCase("refs/versioneer/pending", null)]
    [TestCase(null, "refs/tags/pending/")]
    [TestCase("refs/ok/", "refs/worktree/pending/")]
    public async Task GetVersionAsync_When_TheMarkerPrefixIsInvalid_Then_ResultShouldBeAnError(string? projectMarkerPrefix, string? markerPrefix)
    {
        this.ArrangeProject(markerPrefix: projectMarkerPrefix);
        this.CommitWithTag("v.1.3.10");

        var result = await this.testee.GetVersionAsync(this.CreateVerb(markerPrefix: markerPrefix));

        result.Should().Be(VersionFacade.ErrorExitCode);
        this.messages.Should().ContainSingle().Which.Should().StartWith("The marker prefix must be a folder below refs/").And.EndWith(": " + (markerPrefix ?? projectMarkerPrefix));
    }

    private void CommitWithTag(string tagName)
    {
        this.repository.Commit("Release " + tagName);
        this.repository.Tag(tagName);
    }

    private void OnOtherBranch(Action action)
    {
        this.repository.Git("checkout", "-q", "-b", "other-" + Guid.NewGuid().ToString("N"));
        this.repository.Commit("Release from another branch");
        action();
        this.repository.Git("checkout", "-q", "main");
    }

    private async Task VersionShouldBe(
        string expectedVersion,
        bool expectedHotfix = false,
        string bump = "none",
        string? baseVersion = null,
        string? patchStep = null,
        string? forceVersion = null,
        string? tagFormat = null,
        string? markerPrefix = null)
    {
        var result = await this.testee.GetVersionAsync(this.CreateVerb(bump, baseVersion, patchStep, forceVersion, tagFormat, markerPrefix));

        result.Should().Be(0);
        this.messages.Should().Contain($"{expectedVersion}|{(expectedHotfix ? "true" : "false")}");
    }

    private VersionVerb CreateVerb(string bump = "none", string? baseVersion = null, string? patchStep = null, string? forceVersion = null, string? tagFormat = null, string? markerPrefix = null)
    {
        return new VersionVerb(this.ProjectFile, StageFilePath, bump, baseVersion, forceVersion: forceVersion, outputFormats: ["{Version}|{Hotfix}"], tagFormat: tagFormat, patchStep: patchStep, markerPrefix: markerPrefix);
    }

    private void ArrangeProject(string projectVersion = "1.3.0", string? markerPrefix = null)
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(this.ProjectFile, It.IsAny<string?>()))
            .Returns(new ProjectPackageInfo(PackageId, projectVersion, "v.{Version}", PatchStep: "10", ReleaseMarkerPrefix: markerPrefix));
    }

    private List<NuGetVersion> GetFeedVersions(NuGetVersion version)
    {
        return this.feedVersions.Where(x => x.Major == version.Major && x.Minor == version.Minor).OrderByDescending(x => x).ToList();
    }
}
