// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseNotesFacadeTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.ReleaseNotes;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AwesomeAssertions;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Base;
using Sundew.Packaging.Git;
using Sundew.Packaging.Tool.Development.Tests.Git;
using Sundew.Packaging.Tool.ReleaseNotes;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

[TestFixture]
public class ReleaseNotesFacadeTests
{
    private const string ProjectFile = @"C:\repo\Source\Package\Package.csproj";
    private static readonly GitReleaseHistory History = new(
        NuGetVersion.Parse("18.0.3"),
        new[] { "Pending" },
        new[] { new ReleaseNotesLine(18, 0, new[] { "Released" }) });

    private readonly List<string> messages = new();
    private IProjectPackageInfoProvider projectPackageInfoProvider = null!;
    private IGitReleaseHistoryProvider gitReleaseHistoryProvider = null!;
    private IFileSystem fileSystem = null!;
    private StringWriter standardOutput = null!;
    private IStageBuildLogger logger = null!;
    private ReleaseNotesFacade testee = null!;
    private int projectEvaluations;

    [SetUp]
    public void Setup()
    {
        this.messages.Clear();
        this.projectEvaluations = 0;
        this.projectPackageInfoProvider = New.Mock<IProjectPackageInfoProvider>();
        this.gitReleaseHistoryProvider = New.Mock<IGitReleaseHistoryProvider>();
        this.fileSystem = New.Mock<IFileSystem>();
        this.standardOutput = new StringWriter();
        this.logger = New.Mock<IStageBuildLogger>();
        this.logger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        this.fileSystem.Setup(x => x.GetCurrentDirectory()).Returns(Path.GetTempPath());
        this.gitReleaseHistoryProvider.Setup(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), null)).Returns(R.Success(History));
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, null)).Returns(new ProjectPackageInfo("Package", "18.0.0", "release/{Version}", "Project-Note"));
        this.testee = new ReleaseNotesFacade(
            () =>
            {
                this.projectEvaluations++;
                return this.projectPackageInfoProvider;
            },
            this.gitReleaseHistoryProvider,
            this.fileSystem,
            this.standardOutput,
            this.logger);
    }

    [Test]
    public void WriteReleaseNotes_When_VersionIsGiven_Then_PendingNotesShouldBeLabelledWithItsLine()
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo", version: "19.0.0"));

        result.Should().Be(0);
        this.standardOutput.ToString().Should().Be("19.0 - Pending\n18.0 - Released" + Environment.NewLine);
        this.projectEvaluations.Should().Be(0);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(@"C:\repo", It.Is<ReleaseTagFormat>(f => f.Format == ReleaseTagFormat.Default), "Release-Note", null));
    }

    [Test]
    public void WriteReleaseNotes_When_NoVersionIsGiven_Then_PendingNotesShouldBeInTheLineOfTheNextPatch()
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo"));

        result.Should().Be(0);
        this.standardOutput.ToString().Should().Be("18.0 - Released, Pending" + Environment.NewLine);
    }

    [Test]
    public void WriteReleaseNotes_When_ProjectFileIsGiven_Then_ItsTagFormatTrailerAndDirectoryShouldBeUsed()
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile));

        result.Should().Be(0);
        this.projectEvaluations.Should().Be(1);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(@"C:\repo\Source\Package", It.Is<ReleaseTagFormat>(f => f.Format == "release/{Version}"), "Project-Note", null));
    }

    [Test]
    public void WriteReleaseNotes_When_TrailerIsGiven_Then_ItShouldWinOverTheProject()
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile, trailer: "Changelog"));

        result.Should().Be(0);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(@"C:\repo\Source\Package", It.Is<ReleaseTagFormat>(f => f.Format == "release/{Version}"), "Changelog", null));
    }

    [Test]
    public void WriteReleaseNotes_When_TheProjectHasNoTrailer_Then_TheDefaultTrailerShouldBeUsed()
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, null)).Returns(new ProjectPackageInfo("Package", "18.0.0", "release/{Version}"));

        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile));

        result.Should().Be(0);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(@"C:\repo\Source\Package", It.IsAny<ReleaseTagFormat>(), GitReleaseHistoryReader.DefaultTrailer, null));
    }

    [Test]
    public void WriteReleaseNotes_When_TheProjectTrailerIsInvalid_Then_ResultShouldBeAnError()
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, null)).Returns(new ProjectPackageInfo("Package", "18.0.0", "release/{Version}", "Release_Note"));

        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile));

        result.Should().Be(ReleaseNotesFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains("Release_Note"));
        this.gitReleaseHistoryProvider.Verify(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), It.IsAny<string?>()), Times.Never);
    }

    [Test]
    public void WriteReleaseNotes_When_TagFormatIsGiven_Then_ItShouldWinOverTheProject()
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile, tagFormat: "x{Version}", version: "18.1.0", trailer: "Release-Note"));

        result.Should().Be(0);
        this.projectEvaluations.Should().Be(0);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(@"C:\repo\Source\Package", It.Is<ReleaseTagFormat>(f => f.Format == "x{Version}"), "Release-Note", null));
    }

    [Test]
    public void WriteReleaseNotes_When_NoTagAndNoVersion_Then_TheProjectVersionShouldLabelThePendingNotes()
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), null))
            .Returns(R.Success(new GitReleaseHistory(null, new[] { "First" }, Array.Empty<ReleaseNotesLine>())));

        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile));

        result.Should().Be(0);
        this.standardOutput.ToString().Should().Be("18.0 - First" + Environment.NewLine);
    }

    [Test]
    public void WriteReleaseNotes_When_OutputIsGiven_Then_TheNotesShouldBeWrittenToTheFile()
    {
        var outputFilePath = Path.Combine(Path.GetTempPath(), "notes", "release-notes.md");

        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo", version: "18.0.4", outputFilePath: outputFilePath));

        result.Should().Be(0);
        this.standardOutput.ToString().Should().BeEmpty();
        this.fileSystem.Verify(x => x.WriteAllText(outputFilePath, "18.0 - Released, Pending\n", It.IsAny<Encoding>()));
    }

    [Test]
    public void WriteReleaseNotes_When_ThereAreNoNotes_Then_OutputShouldBeEmptyAndExitCodeZero()
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), null))
            .Returns(R.Success(new GitReleaseHistory(NuGetVersion.Parse("1.0.0"), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>())));
        var outputFilePath = Path.Combine(Path.GetTempPath(), "notes", "release-notes.md");

        var stdoutResult = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo"));
        var fileResult = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo", outputFilePath: outputFilePath));

        stdoutResult.Should().Be(0);
        fileResult.Should().Be(0);
        this.standardOutput.ToString().Should().BeEmpty();
        this.fileSystem.Verify(x => x.WriteAllText(outputFilePath, string.Empty, It.IsAny<Encoding>()));
    }

    [TestCase(null, "not-a-version", "Release-Note", "Could not parse the version")]
    [TestCase("v.1.0", null, "Release-Note", "must contain {Version}")]
    [TestCase(null, null, "Release Note", "trailer name")]
    public void WriteReleaseNotes_When_AnArgumentIsInvalid_Then_ResultShouldBeAnError(string? tagFormat, string? version, string trailer, string expectedMessagePart)
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo", tagFormat, version, null, trailer));

        result.Should().Be(ReleaseNotesFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains(expectedMessagePart));
    }

    [TestCase(null, null, "refs/versioneer/pending/")]
    [TestCase(null, "refs/project/", "refs/project/")]
    [TestCase("refs/option/", "refs/project/", "refs/option/")]
    public void WriteReleaseNotes_When_NoVersionIsGiven_Then_TheMarkerPrefixOfTheOptionOrTheProjectShouldBeUsed(string? markerPrefix, string? projectMarkerPrefix, string expectedMarkerPrefix)
    {
        this.projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, null)).Returns(new ProjectPackageInfo("Package", "18.0.0", ReleaseMarkerPrefix: projectMarkerPrefix));

        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(ProjectFile, tagFormat: "v.{Version}", trailer: "Release-Note", markerPrefix: markerPrefix));

        result.Should().Be(0);
        this.gitReleaseHistoryProvider.Verify(x => x.Get(It.IsAny<string>(), It.Is<ReleaseTagFormat>(f => f.MarkerPrefix == expectedMarkerPrefix), "Release-Note", null));
    }

    [TestCase(null, ReleaseNotesFacade.ErrorExitCode)]
    [TestCase("18.1.0", 0)]
    public void WriteReleaseNotes_When_TheMarkerPrefixIsInvalid_Then_ItShouldOnlyBeAnErrorWithoutAVersion(string? version, int expectedResult)
    {
        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo", version: version, markerPrefix: "refs/tags/"));

        result.Should().Be(expectedResult);
        this.messages.Any(x => x.Contains("marker prefix")).Should().Be(expectedResult != 0);
    }

    [TestCase(null, "1.4 - Added A\n1.3 - Initial release")]
    [TestCase("1.3.20", "1.3 - Initial release, Added A")]
    public void WriteReleaseNotes_When_AMarkerIsInARealRepository_Then_ItShouldOnlyDecideTheLabelWithoutAVersion(string? version, string expectedNotes)
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("One", "Initial release");
        repository.Tag("v.1.3.10");
        repository.Commit("Two", "Added A");
        repository.Mark("v.1.4.0");
        var testee = new ReleaseNotesFacade(() => this.projectPackageInfoProvider, new GitReleaseHistoryProvider(new GitCommandRunner()), this.fileSystem, this.standardOutput, this.logger);

        var result = testee.WriteReleaseNotes(new ReleaseNotesVerb(null, repository.Directory, version: version));

        result.Should().Be(0);
        this.standardOutput.ToString().Should().Be(expectedNotes + Environment.NewLine);
    }

    [Test]
    public void WriteReleaseNotes_When_GitFails_Then_ResultShouldBeAnError()
    {
        this.gitReleaseHistoryProvider.Setup(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), null)).Returns(R.Error("not a git repository"));

        var result = this.testee.WriteReleaseNotes(new ReleaseNotesVerb(null, @"C:\repo"));

        result.Should().Be(ReleaseNotesFacade.ErrorExitCode);
        this.messages.Should().Contain("not a git repository");
    }

    [Test]
    public void WriteReleaseNotes_When_RepositoryIsShallow_Then_ResultShouldBeAnError()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("One", "Initial release");
        File.WriteAllText(Path.Combine(repository.GitDirectory, "shallow"), "0000000000000000000000000000000000000000\n");
        var testee = new ReleaseNotesFacade(() => this.projectPackageInfoProvider, new GitReleaseHistoryProvider(new GitCommandRunner()), this.fileSystem, this.standardOutput, this.logger);

        var result = testee.WriteReleaseNotes(new ReleaseNotesVerb(null, repository.Directory));

        result.Should().Be(ReleaseNotesFacade.ErrorExitCode);
        this.messages.Should().Contain(x => x.Contains("shallow clone"));
    }

    [Test]
    public void WriteReleaseNotes_When_UsingARealRepository_Then_NotesShouldBeWritten()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("One", "Initial release");
        repository.Tag("v.1.0.0");
        repository.Commit("Two", "Added A", "Fixed B");
        var testee = new ReleaseNotesFacade(() => this.projectPackageInfoProvider, new GitReleaseHistoryProvider(new GitCommandRunner()), this.fileSystem, this.standardOutput, New.Mock<IStageBuildLogger>());

        var result = testee.WriteReleaseNotes(new ReleaseNotesVerb(null, repository.Directory, version: "1.1.0"));

        result.Should().Be(0);
        this.standardOutput.ToString().Should().Be("1.1 - Added A, Fixed B\n1.0 - Initial release" + Environment.NewLine);
    }
}
