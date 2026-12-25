// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistoryProviderTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Git;

using System.Collections.Generic;
using System.IO;
using AwesomeAssertions;
using NUnit.Framework;
using Sundew.Base;
using Sundew.Packaging.Git;

[TestFixture]
public class GitReleaseHistoryProviderTests
{
    private static readonly ReleaseTagFormat Format = ReleaseTagFormat.Create("v.{Version}").Value!;
    private GitTestRepository repository = null!;
    private CountingGitCommandRunner gitCommandRunner = null!;
    private GitReleaseHistoryProvider testee = null!;
    private string cacheFilePath = null!;

    [SetUp]
    public void Setup()
    {
        this.repository = GitTestRepository.Create();
        this.gitCommandRunner = new CountingGitCommandRunner();
        this.testee = new GitReleaseHistoryProvider(this.gitCommandRunner);
        this.cacheFilePath = Path.Combine(this.repository.RootDirectory, "obj", "Project.spprh");
    }

    [TearDown]
    public void TearDown()
    {
        this.repository.Dispose();
    }

    [Test]
    public void Get_When_RepositoryHasAMaintenanceLine_Then_NotesShouldBeListedOnceUnderTheReleaseThatShippedThemFirst()
    {
        this.repository.Commit("Initial", "Initial release");
        this.repository.Tag("v.1.0.0");
        this.repository.Git("branch", "release/1.0");
        this.repository.Commit("Feature", "Added A", "Added B");
        this.repository.Tag("v.1.1.0");
        this.repository.Git("checkout", "-q", "release/1.0");
        this.repository.Commit("Fix", "Fixed C");
        this.repository.Tag("v.1.0.1");
        this.repository.Git("checkout", "-q", "main");
        this.repository.Git("merge", "-q", "--no-ff", "-m", "Merge release/1.0", "release/1.0");
        this.repository.Commit("Pending", "Added D");
        this.repository.Tag("v.2.0.0-beta");

        var result = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, null);

        result.IsSuccess.Should().BeTrue();
        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.1.0");
        result.Value.FormatReleaseNotes(global::NuGet.Versioning.NuGetVersion.Parse("1.2.0"), "Unreleased").Should().Be(
            "1.2 - Added D\n1.1 - Added A, Added B\n1.0 - Initial release, Fixed C");
    }

    [Test]
    public void Get_When_NoTagExists_Then_BaseShouldBeNullAndNotesPending()
    {
        this.repository.Commit("One", "First");
        this.repository.Commit("Two");

        var result = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, null);

        result.Value!.BaseVersion.Should().BeNull();
        result.Value.PendingNotes.Should().Equal("First");
    }

    [Test]
    public void Get_When_DirectoryIsNotInARepository_Then_ResultShouldBeAnError()
    {
        var directory = Path.Combine(this.repository.RootDirectory, "outside");
        Directory.CreateDirectory(directory);

        var result = this.testee.Get(directory, Format, GitReleaseHistoryReader.DefaultTrailer, null);

        result.IsSuccess.Should().BeFalse();
        this.gitCommandRunner.Count.Should().Be(0);
    }

    [Test]
    public void Get_When_HeadIsUnborn_Then_ResultShouldBeAnError()
    {
        var result = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, null);

        result.IsSuccess.Should().BeFalse();
    }

    [Test]
    public void Get_When_CachedAndNothingChanged_Then_GitShouldNotRunAgain()
    {
        this.repository.Commit("One", "First");
        this.repository.Tag("v.1.0.0");

        var first = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);
        var countAfterFirst = this.gitCommandRunner.Count;
        var second = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        countAfterFirst.Should().Be(1);
        this.gitCommandRunner.Count.Should().Be(countAfterFirst);
        second.Value!.BaseVersion.Should().Be(first.Value!.BaseVersion!);
        second.Value.ReleasedLines.Should().BeEquivalentTo(first.Value.ReleasedLines);
        File.Exists(this.cacheFilePath).Should().BeTrue();
    }

    [Test]
    public void Get_When_CachedWithUnmergedReleases_Then_TheyShouldBeReadFromTheCache()
    {
        this.repository.Commit("Initial");
        this.repository.Tag("v.1.3.10");
        this.repository.Git("branch", "hotfix/1.3.10");
        this.repository.Commit("Release");
        this.repository.Tag("v.1.3.20");
        this.repository.Git("checkout", "-q", "hotfix/1.3.10");
        this.repository.Commit("Fix");

        var first = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);
        var countAfterFirst = this.gitCommandRunner.Count;
        var second = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        this.gitCommandRunner.Count.Should().Be(countAfterFirst);
        first.Value!.UnmergedReleases.Should().ContainSingle();
        second.Value!.UnmergedReleases.Should().Equal(first.Value.UnmergedReleases);
        second.Value.GetDivergedRelease(10)!.Version.ToNormalizedString().Should().Be("1.3.20");
    }

    [Test]
    public void Get_When_CachedWithMarkers_Then_TakenAndReservedVersionsShouldBeReadFromTheCacheWithoutAnotherGitProcess()
    {
        this.repository.Commit("Initial");
        this.repository.Tag("v.1.3.10");
        this.repository.Mark("v.1.3.20");
        this.repository.Mark("v.2.0.0.1");

        var first = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);
        var second = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        this.gitCommandRunner.Count.Should().Be(1);
        second.Should().NotBeSameAs(first);
        first.Value!.TakenVersions.Should().HaveCount(3);
        second.Value!.TakenVersions.Should().Equal(first.Value.TakenVersions);
        second.Value.ReservedVersions.Should().Equal(first.Value.ReservedVersions).And.HaveCount(2);
        second.Value.BaseVersion!.ToNormalizedString().Should().Be("2.0.0.1");
    }

    [Test]
    public void Get_When_CachedAndAMarkerIsAddedAndCompleted_Then_TheNewHistoryShouldBeRead()
    {
        this.repository.Commit("One", "First");
        this.repository.Tag("v.1.0.0");
        this.repository.Commit("Two", "Second");
        this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        this.repository.Mark("v.1.0.1");
        var marked = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);
        this.repository.Tag("v.1.0.1");
        this.repository.Git("update-ref", "-d", "refs/versioneer/pending/v.1.0.1");
        var completed = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        marked.Value!.IsReserved(marked.Value.BaseVersion!).Should().BeTrue();
        marked.Value.PendingNotes.Should().Equal("Second");
        completed.Value!.BaseVersion.Should().Be(marked.Value.BaseVersion!);
        completed.Value.ReservedVersions.Should().BeEmpty();
        completed.Value.PendingNotes.Should().BeEmpty();
    }

    [Test]
    public void Get_When_CachedAndACommitAndATagAreAdded_Then_TheNewHistoryShouldBeRead()
    {
        this.repository.Commit("One", "First");
        this.repository.Tag("v.1.0.0");
        this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        this.repository.Commit("Two", "Second");
        var afterCommit = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);
        this.repository.Tag("v.1.0.1");
        var afterTag = this.testee.Get(this.repository.Directory, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        afterCommit.Value!.PendingNotes.Should().Equal("Second");
        afterTag.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.0.1");
        afterTag.Value.PendingNotes.Should().BeEmpty();
    }

    [Test]
    public void Get_When_RepositoryIsAShallowClone_Then_ResultShouldBeAnErrorAndNothingShouldBeCached()
    {
        var shallowClone = this.CreateShallowClone();

        var result = this.testee.Get(shallowClone, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Contain("shallow clone");
        this.gitCommandRunner.Count.Should().Be(0);
        File.Exists(this.cacheFilePath).Should().BeFalse();
    }

    [Test]
    public void Get_When_AShallowCloneIsUnshallowed_Then_TheFullHistoryShouldBeRead()
    {
        var shallowClone = this.CreateShallowClone();
        this.testee.Get(shallowClone, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        this.repository.GitIn(shallowClone, "fetch", "-q", "--unshallow", "--tags");
        var result = this.testee.Get(shallowClone, Format, GitReleaseHistoryReader.DefaultTrailer, this.cacheFilePath);

        result.IsSuccess.Should().BeTrue();
        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.1.0");
        result.Value.FormatReleaseNotes(global::NuGet.Versioning.NuGetVersion.Parse("1.1.1"), "Unreleased").Should().Be(
            "1.1 - Added B, Fixed C\n1.0 - Initial release");
    }

    private string CreateShallowClone()
    {
        this.repository.Commit("Initial", "Initial release");
        this.repository.Tag("v.1.0.0");
        this.repository.Commit("Feature", "Added B");
        this.repository.Tag("v.1.1.0");
        this.repository.Commit("Fix", "Fixed C");
        var shallowClone = Path.Combine(this.repository.RootDirectory, "shallow");
        this.repository.GitIn(this.repository.RootDirectory, "clone", "-q", "--depth", "1", "--no-local", this.repository.Directory, shallowClone);
        File.Exists(Path.Combine(shallowClone, ".git", "shallow")).Should().BeTrue();
        return shallowClone;
    }

    private sealed class CountingGitCommandRunner : IGitCommandRunner
    {
        private readonly GitCommandRunner gitCommandRunner = new();

        public int Count { get; private set; }

        public R<string, string> Run(string workingDirectory, IReadOnlyList<string> arguments)
        {
            this.Count++;
            return this.gitCommandRunner.Run(workingDirectory, arguments);
        }
    }
}
