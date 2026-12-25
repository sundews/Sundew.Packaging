// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PreparePublishTaskReleaseTagTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Development.Tests;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AwesomeAssertions;
using Moq;
using NuGet.Configuration;
using NuGet.Versioning;
using Sundew.Base;
using Sundew.Base.Time;
using Sundew.Packaging.Development.Testing;
using Sundew.Packaging.Git;
using Sundew.Packaging.Publish;
using Sundew.Packaging.Publish.Internal;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.IO;
using Sundew.Packaging.Versioning.NuGet.Configuration;
using Xunit;
using ILogger = Sundew.Packaging.Versioning.Logging.ILogger;

public class PreparePublishTaskReleaseTagTests
{
    private const string APackageId = "Package.Id";
    private const string ProjectDirectory = @"c:\repo\Source\Package";
    private const string StableHotfixBranch = "refs/heads/hotfix/1.3";
    private const string PrereleaseHotfixBranch = "refs/heads/fix/1.3";
    private const string MainRelease = "refs/tags/release";
    private static readonly string BuildDateTimeFilePath = Paths.EnsurePlatformPath(@"c:\a\BuildDateTime.path");
    private static readonly string ReleaseNotesFilePath = Paths.EnsurePlatformPath(@"c:\repo\release-notes.md");
    private readonly PreparePublishTask testee;
    private readonly ILatestPackageVersionCommand latestPackageVersionCommand = New.Mock<ILatestPackageVersionCommand>();
    private readonly IDateTime dateTime = New.Mock<IDateTime>();
    private readonly ISettings defaultSettings = New.Mock<ISettings>();
    private readonly IFileSystem fileSystem = New.Mock<IFileSystem>();
    private readonly ISettingsFactory settingsFactory = New.Mock<ISettingsFactory>();
    private readonly IGitReleaseHistoryProvider gitReleaseHistoryProvider = New.Mock<IGitReleaseHistoryProvider>();
    private readonly Dictionary<string, string> latestVersions = new();
    private readonly List<NuGetVersion> feedVersions = new();
    private readonly ILogger logger = New.Mock<ILogger>();

    public PreparePublishTaskReleaseTagTests()
    {
        this.testee = new PreparePublishTask(
            this.settingsFactory,
            this.fileSystem,
            new PackageVersioner(New.Mock<IPackageExistsCommand>(), this.latestPackageVersionCommand, this.logger),
            this.dateTime,
            New.Mock<INuGetVersionProvider>(),
            this.logger,
            this.gitReleaseHistoryProvider)
        {
            BuildInfoFilePath = BuildDateTimeFilePath,
            PublishInfoFilePath = Paths.EnsurePlatformPath(@"c:\a\PublishInfo.path"),
            VersionFilePath = Paths.EnsurePlatformPath(@"c:\a\Version.path"),
            ReferencedPackageVersionFilePath = Paths.EnsurePlatformPath(@"c:\a\ReferencedPackageVersion.path"),
            AllowLocalSource = true,
            PackageId = APackageId,
            SolutionDir = @"Any/LocalPackageSource",
            Version = "1.0",
            Stage = "local-stable",
            Production = @"refs/(heads/release/.+|tags/release|heads/(?<Hotfix>hotfix/.+)) => https://production.example/v3/index.json",
            Development = @"refs/heads/(?:feature/(?<Postfix>.+)|(?<Hotfix>fix/.+)) => https://development.example/v3/index.json",
            ReleaseTagFormat = "v.{Version}",
            ProjectDirectory = ProjectDirectory,
            ReleaseHistoryCacheFilePath = @"c:\repo\obj\Package.spprh",
        };

        this.dateTime.SetupGet(x => x.UtcNow).Returns(new DateTime(2016, 01, 08, 17, 36, 13));
        this.fileSystem.Setup(x => x.DirectoryExists(It.IsAny<string>())).Returns(true);
        this.fileSystem.Setup(x => x.FileExists(BuildDateTimeFilePath)).Returns(true);
        this.fileSystem.Setup(x => x.ReadAllText(BuildDateTimeFilePath)).Returns(new DateTime(2016, 01, 08, 17, 36, 13, DateTimeKind.Utc).ToString(PrereleaseDateTimeProvider.UniversalDateTimeFormat, CultureInfo.InvariantCulture));
        this.latestPackageVersionCommand.Setup(x => x.GetLatestMajorMinorVersion(APackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync<string, IReadOnlyList<PackageSource>, NuGetVersion, bool, bool, ILatestPackageVersionCommand, NuGetVersion?>(
                (_, _, version, _, _) => this.latestVersions.TryGetValue($"{version.Major}.{version.Minor}", out var latest) ? NuGetVersion.Parse(latest) : null);
        this.latestPackageVersionCommand.Setup(x => x.GetMajorMinorVersions(APackageId, It.IsAny<IReadOnlyList<PackageSource>>(), It.IsAny<NuGetVersion>(), It.IsAny<bool>()))
            .ReturnsAsync<string, IReadOnlyList<PackageSource>, NuGetVersion, bool, ILatestPackageVersionCommand, IReadOnlyList<NuGetVersion>>(
                (_, _, version, _) => this.feedVersions.Where(x => x.Major == version.Major && x.Minor == version.Minor).OrderByDescending(x => x).ToList());
        this.settingsFactory.Setup(x => x.LoadDefaultSettings(It.IsAny<string>())).Returns(this.defaultSettings);
        this.defaultSettings.Setup(x => x.GetConfigFilePaths()).Returns(Array.Empty<string>());
        this.settingsFactory.Setup(x => x.LoadSpecificSettings(It.IsAny<string>(), It.IsAny<string>())).Returns(New.Mock<ISettings>());
    }

    [Theory]
    [InlineData("1.0", "1.0.7", null, "1.0.8")]
    [InlineData("1.0", "1.0.7", "1.0.9", "1.0.10")]
    [InlineData("1.0", "1.0.7", "1.0.3", "1.0.8")]
    [InlineData("1.0", "1.2.3", null, "1.2.4")]
    [InlineData("1.0.9", "1.0.7", null, "1.0.8")]
    [InlineData("2.0", "1.2.3", null, "2.0.0")]
    [InlineData("2.0", "1.2.3", "2.0.4", "2.0.5")]
    public void Execute_When_ReleaseTagFormatIsSet_Then_VersionShouldBeAboveTheMaxOfTheProjectVersionAndTheTag(string projectVersion, string tagVersion, string? latestVersion, string expectedVersion)
    {
        this.testee.Version = projectVersion;
        if (latestVersion != null)
        {
            var version = NuGetVersion.Parse(latestVersion);
            this.latestVersions[$"{version.Major}.{version.Minor}"] = latestVersion;
        }

        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse(tagVersion), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be(expectedVersion);
        this.testee.ReleaseNotes.Should().BeNull();
    }

    [Fact]
    public void Execute_When_ReleaseTagFormatIsSetAndPrerelease_Then_VersionShouldBeTheNextPatchAfterTheTag()
    {
        this.testee.Stage = null;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().StartWith("1.0.8-u20160108-173613-");
    }

    [Fact]
    public void Execute_When_GitFails_Then_VersionShouldBeAsWithoutReleaseTagFormat()
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(ProjectDirectory, It.IsAny<ReleaseTagFormat>(), GitReleaseHistoryReader.DefaultTrailer, It.IsAny<string?>()))
            .Returns(R.Error("not a git repository"));
        this.latestVersions["1.0"] = "1.0.2";

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.0.3");
    }

    [Fact]
    public void Execute_When_NoTagIsMergedIntoHead_Then_VersionShouldBeAsWithoutReleaseTagFormat()
    {
        this.ArrangeHistory(new GitReleaseHistory(null, new[] { "Note" }, Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.0.0");
    }

    [Fact]
    public void Execute_When_ReleaseTagFormatIsNotSet_Then_GitShouldNotBeUsed()
    {
        this.testee.ReleaseTagFormat = null;
        this.testee.GenerateReleaseNotes = true;

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.0.0");
        this.testee.ReleaseNotes.Should().BeNull();
        this.gitReleaseHistoryProvider.Verify(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public void Execute_When_ForceVersionIsSet_Then_ItShouldWinAndGitShouldNotBeUsedWithoutReleaseNotes()
    {
        this.testee.ForceVersion = "3.1.4";

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("3.1.4");
        this.gitReleaseHistoryProvider.Verify(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Fact]
    public void Execute_When_GenerateReleaseNotes_Then_ReleaseNotesShouldBeLabelledWithTheLineOfThePackageVersion()
    {
        this.testee.GenerateReleaseNotes = true;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "Fixed B" }, new[] { new ReleaseNotesLine(1, 0, new[] { "Added A" }), new ReleaseNotesLine(0, 9, new[] { "Initial" }) }));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.ReleaseNotes.Should().Be("1.0 - Added A, Fixed B\n0.9 - Initial");
    }

    [Fact]
    public void Execute_When_GenerateReleaseNotesWithForceVersion_Then_ReleaseNotesShouldBeLabelledWithTheForcedVersion()
    {
        this.testee.GenerateReleaseNotes = true;
        this.testee.ForceVersion = "2.0.0";
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "Breaking C" }, new[] { new ReleaseNotesLine(1, 0, new[] { "Added A" }) }));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("2.0.0");
        this.testee.ReleaseNotes.Should().Be("2.0 - Breaking C\n1.0 - Added A");
    }

    [Fact]
    public void Execute_When_ReleaseNotesFileExists_Then_ItsTextShouldBeTheReleaseNotes()
    {
        this.testee.GenerateReleaseNotes = true;
        this.testee.ReleaseNotesFile = ReleaseNotesFilePath;
        this.fileSystem.Setup(x => x.FileExists(ReleaseNotesFilePath)).Returns(true);
        this.fileSystem.Setup(x => x.ReadAllText(ReleaseNotesFilePath)).Returns("1.1 - From the file\n");
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "From git" }, Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.ReleaseNotes.Should().Be("1.1 - From the file");
    }

    [Fact]
    public void Execute_When_ReleaseNotesFileExistsWithoutReleaseTagFormat_Then_ItsTextShouldBeTheReleaseNotes()
    {
        this.testee.ReleaseTagFormat = null;
        this.testee.ReleaseNotesFile = ReleaseNotesFilePath;
        this.fileSystem.Setup(x => x.FileExists(ReleaseNotesFilePath)).Returns(true);
        this.fileSystem.Setup(x => x.ReadAllText(ReleaseNotesFilePath)).Returns("1.0 - From the file");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.ReleaseNotes.Should().Be("1.0 - From the file");
    }

    [Fact]
    public void Execute_When_ReleaseNotesFileDoesNotExist_Then_ReleaseNotesShouldBeGenerated()
    {
        this.testee.GenerateReleaseNotes = true;
        this.testee.ReleaseNotesFile = ReleaseNotesFilePath;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "From git" }, Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.ReleaseNotes.Should().Be("1.0 - From git");
    }

    [Fact]
    public void Execute_When_GenerateReleaseNotesIsFalse_Then_ReleaseNotesShouldBeNull()
    {
        this.testee.GenerateReleaseNotes = false;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "From git" }, Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.ReleaseNotes.Should().BeNull();
    }

    [Fact]
    public void Execute_When_ReleaseNoteTrailerIsSet_Then_ItShouldBeUsed()
    {
        this.testee.ReleaseNoteTrailer = "Changelog";
        this.testee.GenerateReleaseNotes = true;
        this.gitReleaseHistoryProvider.Setup(x => x.Get(ProjectDirectory, It.IsAny<ReleaseTagFormat>(), "Changelog", @"c:\repo\obj\Package.spprh"))
            .Returns(R.Success(new GitReleaseHistory(null, new[] { "Changed" }, Array.Empty<ReleaseNotesLine>())));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.ReleaseNotes.Should().Be("1.0 - Changed");
    }

    [Theory]
    [InlineData("Release_Note")]
    [InlineData("Release Note")]
    public void Execute_When_ReleaseNoteTrailerIsInvalid_Then_TheTagBaseShouldStillBeUsedWithoutReleaseNotesAndAWarningLogged(string trailer)
    {
        this.testee.ReleaseNoteTrailer = trailer;
        this.testee.GenerateReleaseNotes = true;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "From git" }, Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.0.8");
        this.testee.ReleaseNotes.Should().BeNull();
        this.logger.Verify(x => x.LogWarning(It.Is<string>(message => message.Contains(trailer))), Times.Once);
    }

    [Fact]
    public void Execute_When_ReleaseNoteTrailerIsInvalidAndReleaseNotesAreOff_Then_TheTagBaseShouldBeUsedWithoutAWarning()
    {
        this.testee.ReleaseNoteTrailer = "Release_Note";
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), new[] { "From git" }, Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.0.8");
        this.testee.ReleaseNotes.Should().BeNull();
        this.logger.Verify(x => x.LogWarning(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("1.3.10", null, "10", "1.3.20")]
    [InlineData("1.3.10", "1.3.11", "10", "1.3.20")]
    [InlineData("1.3.11", null, "10", "1.3.20")]
    [InlineData("1.3.0", "1.3.0", "10", "1.3.10")]
    [InlineData("1.3.0", null, "100", "1.3.100")]
    [InlineData("1.3.7", "1.3.9", "1", "1.3.10")]
    [InlineData("1.3.7", "1.3.9", "", "1.3.10")]
    [InlineData("1.3.7", "1.3.9", null, "1.3.10")]
    public void Execute_When_PatchStepIsSet_Then_VersionShouldBeTheNextMultipleOfTheStepAfterTheMaxOfTheFeedAndTheTag(string tagVersion, string? latestVersion, string? patchStep, string expectedVersion)
    {
        this.testee.Version = "1.3";
        this.testee.PatchStep = patchStep;
        this.ArrangeFeed(latestVersion == null ? Array.Empty<string>() : new[] { latestVersion });
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse(tagVersion), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be(expectedVersion);
    }

    [Fact]
    public void Execute_When_AReleaseAboveTheBoundaryOfTheBaseIsNotMergedAndHeadHasDiverged_Then_VersionShouldBeAHotfixOfTheBase()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.0", "1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.11");
        this.logger.Verify(x => x.LogInfo("SPP: Hotfix: on hotfix branch (stage production matched Hotfix), detecting"), Times.Once);
        this.logger.Verify(x => x.LogImportant(It.Is<string>(message => message.Contains("Hotfix of 1.3.10") && message.Contains("1.3.20 is released"))), Times.Once);
    }

    [Fact]
    public void Execute_When_HotfixIsAPrerelease_Then_VersionShouldBeAPrereleaseOfTheNextPatchOfTheBase()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.testee.Stage = PrereleaseHotfixBranch;
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.11-u20160108-173613-dev");
        this.logger.Verify(x => x.LogInfo("SPP: Hotfix: on hotfix branch (stage development matched Hotfix), detecting"), Times.Once);
    }

    [Theory]
    [InlineData(MainRelease)]
    [InlineData("refs/heads/release/1.3")]
    [InlineData("local-stable")]
    public void Execute_When_ADivergedReleaseExistsButTheBuildIsNotOnAHotfixBranch_Then_VersionShouldBeTheNextOrdinaryPatch(string stage)
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.testee.Stage = stage;
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.30");
        this.logger.Verify(x => x.LogInfo("SPP: Hotfix: not a hotfix branch, so not a hotfix"), Times.Once);
        this.logger.Verify(x => x.LogImportant(It.Is<string>(message => message.Contains("Hotfix of"))), Times.Never);
    }

    [Fact]
    public void Execute_When_MainIsOnANewerLineAfterASquashMergedBranchRelease_Then_VersionShouldBeAnOrdinaryVersionOfTheNewerLineWithoutAnError()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.testee.Stage = MainRelease;
        this.ArrangeFeed("1.3.10", "1.3.20");
        this.testee.Version = "1.4";

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.4.0");
        this.logger.Verify(x => x.LogError(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("auto")]
    [InlineData(" Auto ")]
    public void Execute_When_HotfixIsAutoAndTheBuildIsNotOnAHotfixBranch_Then_VersionShouldBeADetectedHotfix(string hotfix)
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.testee.Stage = MainRelease;
        this.testee.Hotfix = hotfix;
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.11");
        this.logger.Verify(x => x.LogInfo("SPP: Hotfix: SppHotfix auto: detecting although not a hotfix branch"), Times.Once);
    }

    [Fact]
    public void Execute_When_HeadIsAnAncestorOfTheHigherRelease_Then_ItShouldBeAStaleRunAndNoHotfix()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", true));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.30");
    }

    [Fact]
    public void Execute_When_OnlyAHotfixOfTheBaseIsNotMerged_Then_VersionShouldBeTheNextOrdinaryPatch()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.11", false));
        this.ArrangeFeed("1.3.10", "1.3.11");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.20");
    }

    [Fact]
    public void Execute_When_PatchStepIs1AndAHigherReleaseIsNotMerged_Then_VersionShouldBeAsWithoutPatchStep()
    {
        this.testee.PatchStep = "1";
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.21");
        this.logger.Verify(x => x.LogInfo(It.Is<string>(message => message.Contains("Hotfix:"))), Times.Never);
        this.logger.Verify(x => x.LogError(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void Execute_When_HotfixIsFalse_Then_VersionShouldBeTheNextOrdinaryPatch()
    {
        this.testee.Hotfix = "false";
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.30");
        this.logger.Verify(x => x.LogInfo("SPP: Hotfix: SppHotfix false: not a hotfix, although on hotfix branch (stage production matched Hotfix)"), Times.Once);
    }

    [Fact]
    public void Execute_When_HotfixIsTrue_Then_VersionShouldBeAHotfixWithoutAHigherRelease()
    {
        this.testee.Hotfix = "True";
        this.ArrangeHotfixBranch("1.3.10");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.11");
    }

    [Theory]
    [InlineData("1.3.10", new[] { "1.3.20", "1.3.11" }, new string[0], "1.3.11 already is in its room")]
    [InlineData("1.3.10", new[] { "1.3.20" }, new[] { "1.3.12" }, "1.3.12 already is in its room")]
    [InlineData("1.3.19", new[] { "1.3.20" }, new string[0], "room is full")]
    public void Execute_When_TheRoomOfTheHotfixIsTakenOrFull_Then_ResultShouldBeFalseAndTheErrorShouldSayWhatToDo(string baseVersion, string[] unmergedReleases, string[] feedVersionsInRoom, string expectedMessage)
    {
        this.ArrangeHotfixBranch(baseVersion, unmergedReleases.Select(x => (x, false)).ToArray());
        this.ArrangeFeed(new[] { baseVersion, "1.3.20" }.Concat(feedVersionsInRoom).ToArray());

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.Contains(expectedMessage) && message.Contains(Hotfix.RoomAdvice))), Times.Once);
    }

    [Fact]
    public void Execute_When_TheBaseIsAMarker_Then_VersionShouldBeAboveItAndTheMessageShouldSayIt()
    {
        this.testee.Version = "1.3";
        this.testee.PatchStep = "10";
        this.ArrangeHistory(CreateHistory("1.3.20", new[] { "1.3.20", "1.3.10" }, new[] { "1.3.20" }));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.30");
        this.logger.Verify(x => x.LogInfo(It.Is<string>(message => message.StartsWith("SPP: Release tag base (pending marker): 1.3.20, "))), Times.Once);
    }

    [Theory]
    [InlineData("1.3.10", "1.3", new[] { "1.3.20", "1.3.10" }, new[] { "1.3.20" }, "1.3.30")]
    [InlineData("1.3.10", "1.3", new[] { "1.3.20", "1.3.10" }, new string[0], "1.3.30")]
    [InlineData("1.3.10", "1.4", new[] { "1.4.0", "1.3.10" }, new[] { "1.4.0" }, "1.4.10")]
    [InlineData(null, "1.4", new[] { "1.4.0" }, new[] { "1.4.0" }, "1.4.10")]
    [InlineData(null, "1.4", new[] { "1.4.0" }, new string[0], "1.4.10")]
    public void Execute_When_AVersionIsTakenOnAnotherHistory_Then_ItShouldNotBeTakenAgain(string? baseVersion, string projectVersion, string[] takenVersions, string[] reservedVersions, string expectedVersion)
    {
        this.testee.Version = projectVersion;
        this.testee.PatchStep = "10";
        this.ArrangeHistory(CreateHistory(baseVersion, takenVersions, reservedVersions));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be(expectedVersion);
        this.logger.Verify(
            x => x.LogMessage(It.Is<string>(message => message.Contains("is merged into HEAD, versioning without a base, above the taken versions of the line (1 release tags and pending markers are not merged)"))),
            baseVersion == null ? Times.Once : Times.Never);
    }

    [Theory]
    [InlineData(null, "refs/versioneer/pending/")]
    [InlineData("", "refs/versioneer/pending/")]
    [InlineData("refs/release/pending/", "refs/release/pending/")]
    public void Execute_When_ReleaseMarkerPrefixIsValid_Then_ItShouldBeUsed(string? markerPrefix, string expectedMarkerPrefix)
    {
        this.testee.ReleaseMarkerPrefix = markerPrefix;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.0.7"), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.gitReleaseHistoryProvider.Verify(x => x.Get(ProjectDirectory, It.Is<ReleaseTagFormat>(f => f.MarkerPrefix == expectedMarkerPrefix), It.IsAny<string>(), It.IsAny<string?>()), Times.Once);
    }

    [Theory]
    [InlineData("refs/versioneer/pending")]
    [InlineData("refs/tags/pending/")]
    [InlineData("/")]
    public void Execute_When_ReleaseMarkerPrefixIsInvalid_Then_ResultShouldBeFalseWithAClearError(string markerPrefix)
    {
        this.testee.ReleaseMarkerPrefix = markerPrefix;

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.StartsWith("SPP: SppReleaseMarkerPrefix must be a folder below refs/") && message.EndsWith(": " + markerPrefix))), Times.Once);
    }

    [Theory]
    [InlineData("5", null, "SppPatchStep must be 1, 10 or 100: 5")]
    [InlineData("ten", null, "SppPatchStep must be 1, 10 or 100: ten")]
    [InlineData("10", "yes", "SppHotfix must be empty (as the stage says: detect it on a hotfix branch), auto (detect it), true or false: yes")]
    [InlineData("1", "true", "SppHotfix true needs a SppPatchStep of 10 or 100")]
    [InlineData(null, "true", "SppHotfix true needs a SppPatchStep of 10 or 100")]
    public void Execute_When_PatchStepOrHotfixIsInvalid_Then_ResultShouldBeFalseWithAClearError(string? patchStep, string? hotfix, string expectedMessage)
    {
        this.testee.Version = "1.3";
        this.testee.PatchStep = patchStep;
        this.testee.Hotfix = hotfix;
        this.ArrangeHistory(new GitReleaseHistory(NuGetVersion.Parse("1.3.10"), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>()));

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.Contains(expectedMessage))), Times.Once);
    }

    [Fact]
    public void Execute_When_HotfixIsTrueWithoutReleaseTagFormat_Then_ResultShouldBeFalseBecauseAHotfixNeedsABase()
    {
        this.testee.ReleaseTagFormat = null;
        this.testee.PatchStep = "10";
        this.testee.Hotfix = "true";

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.Contains("A hotfix needs a base"))), Times.Once);
    }

    [Fact]
    public void Execute_When_ADivergedReleaseExistsAndAPrereleaseIsOnANewerLine_Then_VersionShouldBeAnOrdinaryVersionOfTheNewerLine()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.testee.Stage = PrereleaseHotfixBranch;
        this.ArrangeFeed("1.3.10", "1.3.20");
        this.testee.Version = "1.4";

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().StartWith("1.4.0-u20160108-173613-");
        this.logger.Verify(x => x.LogError(It.IsAny<string>()), Times.Never);
        this.logger.Verify(x => x.LogImportant(It.Is<string>(message => message.Contains("Hotfix of"))), Times.Never);
    }

    [Fact]
    public void Execute_When_ADivergedReleaseExistsAndAStableReleaseIsOnANewerLine_Then_ResultShouldBeFalse()
    {
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");
        this.testee.Version = "1.4";

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.Contains("detected as a hotfix of 1.3.10") && message.Contains("is on a newer line than the base 1.3.10") && message.Contains("set SppHotfix to false"))), Times.Once);
    }

    [Fact]
    public void Execute_When_ADivergedReleaseExistsAndAStableReleaseIsOnANewerLineWithHotfixFalse_Then_VersionShouldBeAnOrdinaryVersionOfTheNewerLine()
    {
        this.testee.Hotfix = "false";
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.20");
        this.testee.Version = "1.4";

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.4.0");
    }

    [Fact]
    public void Execute_When_HotfixIsTrueButTheProjectVersionIsOnANewerLine_Then_ResultShouldBeFalse()
    {
        this.testee.Hotfix = "true";
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.testee.Version = "1.4";

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.Contains("A hotfix can only be a patch"))), Times.Once);
    }

    [Fact]
    public void Execute_When_ADivergedReleaseExistsButAVersionFormatIsSet_Then_VersionShouldNotBeAHotfix()
    {
        this.testee.VersionFormat = "{0}.{1}.{2}";
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.11", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().NotBe("1.3.11");
        this.logger.Verify(x => x.LogImportant(It.Is<string>(message => message.Contains("Hotfix of"))), Times.Never);
    }

    [Fact]
    public void Execute_When_HotfixIsTrueAndAVersionFormatIsSet_Then_ResultShouldBeFalse()
    {
        this.testee.Hotfix = "true";
        this.testee.VersionFormat = "{0}.{1}.{2}";
        this.ArrangeHotfixBranch("1.3.10", ("1.3.20", false));
        this.ArrangeFeed("1.3.10", "1.3.11", "1.3.20");

        var result = this.testee.Execute();

        result.Should().BeFalse();
        this.logger.Verify(x => x.LogError(It.Is<string>(message => message.Contains("A hotfix cannot use a version format"))), Times.Once);
    }

    [Fact]
    public void Execute_When_HotfixIsTrueAndForceVersionIsSet_Then_ForceVersionShouldWin()
    {
        this.testee.PatchStep = "10";
        this.testee.Hotfix = "true";
        this.testee.ForceVersion = "1.3.15";

        var result = this.testee.Execute();

        result.Should().BeTrue();
        this.testee.PackageVersion.Should().Be("1.3.15");
    }

    private static GitReleaseHistory CreateHistory(string? baseVersion, string[] takenVersions, string[] reservedVersions)
    {
        return new GitReleaseHistory(
            baseVersion == null ? null : NuGetVersion.Parse(baseVersion),
            Array.Empty<string>(),
            Array.Empty<ReleaseNotesLine>(),
            null,
            takenVersions.Select(NuGetVersion.Parse).ToList(),
            reservedVersions.Select(NuGetVersion.Parse).ToList());
    }

    private void ArrangeHotfixBranch(string baseVersion, params (string Version, bool ContainsHead)[] unmergedReleases)
    {
        this.testee.Stage = StableHotfixBranch;
        this.testee.Version = "1.3";
        this.testee.PatchStep ??= "10";
        this.ArrangeHistory(new GitReleaseHistory(
            NuGetVersion.Parse(baseVersion),
            Array.Empty<string>(),
            Array.Empty<ReleaseNotesLine>(),
            unmergedReleases.Select(x => new UnmergedRelease(NuGetVersion.Parse(x.Version), "sha" + x.Version, x.ContainsHead)).ToList()));
    }

    private void ArrangeFeed(params string[] versions)
    {
        this.feedVersions.Clear();
        this.feedVersions.AddRange(versions.Select(NuGetVersion.Parse));
        foreach (var line in this.feedVersions.GroupBy(x => $"{x.Major}.{x.Minor}"))
        {
            this.latestVersions[line.Key] = line.Max()!.ToNormalizedString();
        }
    }

    private void ArrangeHistory(GitReleaseHistory gitReleaseHistory)
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(ProjectDirectory, It.Is<ReleaseTagFormat>(f => f.Format == "v.{Version}"), GitReleaseHistoryReader.DefaultTrailer, @"c:\repo\obj\Package.spprh"))
            .Returns(R.Success(gitReleaseHistory));
    }
}
