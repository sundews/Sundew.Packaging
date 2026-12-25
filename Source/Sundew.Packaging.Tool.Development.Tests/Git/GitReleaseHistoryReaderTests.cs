// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistoryReaderTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Git;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AwesomeAssertions;
using global::NuGet.Versioning;
using NUnit.Framework;
using Sundew.Packaging.Git;
using Sundew.Packaging.Versioning;

[TestFixture]
public class GitReleaseHistoryReaderTests
{
    private static readonly ReleaseTagFormat Format = ReleaseTagFormat.Create("v.{Version}").Value!;

    [Test]
    public void Parse_Then_BaseShouldBeTheHighestStableMatchingTagMergedIntoHead()
    {
        var log = new Log()
            .Add("h3", "h2", "HEAD")
            .Add("x1", "h2", "tag: v.9.0.0")
            .Add("h2", "h1", "tag: v.1.1.0-beta, tag: other-2.0.0")
            .Add("h1", "h0", "tag: v.1.0.1, tag: v.1.0.0")
            .Add("h0", string.Empty, "tag: v.0.9.0");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.IsSuccess.Should().BeTrue();
        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.0.1");
    }

    [Test]
    public void Parse_When_NoTagIsMergedIntoHead_Then_BaseShouldBeNullAndAllNotesPending()
    {
        var log = new Log()
            .Add("h2", "h1", "HEAD -> main", "Second")
            .Add("h1", string.Empty, string.Empty, "First");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.Value!.BaseVersion.Should().BeNull();
        result.Value.PendingNotes.Should().Equal("First", "Second");
        result.Value.ReleasedLines.Should().BeEmpty();
    }

    [Test]
    public void Parse_Then_NotesShouldBeGroupedByTheLowestReleaseThatContainsThem()
    {
        // main: h0 (v.1.0.0) - h1 [A, B] - h2 (v.1.1.0) - h3 [C] - h5 merge of maintenance - h6 [D] = HEAD
        // maintenance: from h0 - m1 [Fix] (v.1.0.1) merged into main at h5, also shipped in v.2.0.0 at h5.
        var log = new Log()
            .Add("h6", "h5", "HEAD -> main", "D")
            .Add("h5", "h3 m1", "tag: v.2.0.0")
            .Add("m1", "h0", "tag: v.1.0.1", "Fix")
            .Add("h3", "h2", string.Empty, "C")
            .Add("h2", "h1", "tag: v.1.1.0")
            .Add("h1", "h0", string.Empty, "A", "B")
            .Add("h0", string.Empty, "tag: v.1.0.0", "Initial");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("2.0.0");
        result.Value.PendingNotes.Should().Equal("D");
        result.Value.ReleasedLines.Select(x => $"{x.Major}.{x.Minor}: {string.Join("|", x.Notes)}").Should().Equal(
            "2.0: C",
            "1.1: A|B",
            "1.0: Initial|Fix");
    }

    [Test]
    public void Parse_Then_DuplicateNotesShouldBeRemovedAndOrderShouldBeOldestFirst()
    {
        var log = new Log()
            .Add("h3", "h2", "HEAD", "Second", "First")
            .Add("h2", "h1", string.Empty, "Second")
            .Add("h1", string.Empty, string.Empty, "First");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.Value!.PendingNotes.Should().Equal("First", "Second");
    }

    [Test]
    public void Parse_When_ATagIsOutsideTheHistoryOfHead_Then_ItShouldStillShipTheCommitsItContains()
    {
        // A release branch r1 was cut from h1 and released as v.3.0.0 without being merged back.
        var log = new Log()
            .Add("h2", "h1", "HEAD -> main", "Later")
            .Add("r1", "h1", "tag: v.3.0.0")
            .Add("h1", string.Empty, string.Empty, "Shipped");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.Value!.BaseVersion.Should().BeNull();
        result.Value.PendingNotes.Should().Equal("Later");
        result.Value.ReleasedLines.Should().ContainSingle().Which.Notes.Should().Equal("Shipped");
    }

    [Test]
    public void Parse_When_HeadIsGivenAsSha_Then_ItShouldBeUsed()
    {
        var log = new Log()
            .Add("h2", "h1", string.Empty, "Two")
            .Add("h1", string.Empty, "tag: v.1.0.0", "One");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, "H2");

        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.0.0");
        result.Value.PendingNotes.Should().Equal("Two");
    }

    [Test]
    public void Parse_When_HeadIsNotFound_Then_ResultShouldBeAnError()
    {
        var log = new Log().Add("h1", string.Empty, "tag: v.1.0.0");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.IsSuccess.Should().BeFalse();
    }

    [Test]
    public void Parse_When_AReleaseOnTheLineOfTheBaseIsNotMerged_Then_ItShouldBeListedWithWhetherHeadIsItsAncestor()
    {
        // main: h0 (v.1.3.10) - h1 - h2 (v.1.3.20); hotfix: from h0 - f1 (v.1.3.11) - f2 = HEAD; other: x1 (v.2.0.0) from h2.
        var log = new Log()
            .Add("x1", "h2", "tag: v.2.0.0")
            .Add("f2", "f1", "HEAD")
            .Add("f1", "h0", "tag: v.1.3.11")
            .Add("h2", "h1", "tag: v.1.3.20")
            .Add("h1", "h0", string.Empty)
            .Add("h0", string.Empty, "tag: v.1.3.10");

        var result = GitReleaseHistoryReader.Parse(log.ToString(), Format, null);

        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.3.11");
        result.Value.UnmergedReleases.Select(x => $"{x.Version.ToNormalizedString()} {x.Commit} {x.ContainsHead}").Should().Equal("1.3.20 h2 False");
    }

    [Test]
    public void Read_When_HeadIsOnAHotfixBranchAndMainReleasedTheNextOrdinaryPatch_Then_HeadShouldBeAHotfix()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.0");
        repository.Commit("Feature");
        repository.Tag("v.1.3.10");
        repository.Git("branch", "hotfix/1.3.10");
        repository.Commit("Next feature");
        var releaseCommit = repository.Commit("Release");
        repository.Tag("v.1.3.20");
        repository.Git("checkout", "-q", "hotfix/1.3.10");
        repository.Commit("Fix");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.UnmergedReleases.Should().ContainSingle().Which.Should().Be(new UnmergedRelease(NuGetVersion.Parse("1.3.20"), releaseCommit, false));
        result.GetDivergedRelease(10)!.Version.ToNormalizedString().Should().Be("1.3.20");
        result.GetDivergedRelease(1).Should().BeNull();
        result.GetReleasesInRoom(10).Should().BeEmpty();
    }

    [Test]
    public void Read_When_HeadIsAnAncestorOfTheHigherRelease_Then_ItShouldBeAStaleRunAndNoHotfix()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        var staleCommit = repository.Commit("Feature");
        repository.Commit("Release");
        repository.Tag("v.1.3.20");
        repository.Git("checkout", "-q", staleCommit);

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.HighestUnmergedRelease!.ContainsHead.Should().BeTrue();
        result.GetDivergedRelease(10).Should().BeNull();
    }

    [Test]
    public void Read_When_AHotfixIsMergedBackIntoMain_Then_ItShouldBeTheBaseAndHeadNoHotfix()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Git("branch", "hotfix/1.3.10");
        repository.Commit("Feature");
        repository.Git("checkout", "-q", "hotfix/1.3.10");
        repository.Commit("Fix");
        repository.Tag("v.1.3.11");
        repository.Git("checkout", "-q", "main");
        repository.Git("merge", "-q", "--no-ff", "-m", "Merge hotfix/1.3.10", "hotfix/1.3.10");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.11");
        result.UnmergedReleases.Should().BeEmpty();
        result.GetDivergedRelease(10).Should().BeNull();
    }

    [Test]
    public void Read_When_AnotherHotfixOfTheBaseExists_Then_ItShouldBeInTheRoom()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Git("branch", "hotfix/a");
        repository.Git("branch", "hotfix/b");
        repository.Commit("Release");
        repository.Tag("v.1.3.20");
        repository.Git("checkout", "-q", "hotfix/a");
        repository.Commit("Fix A");
        repository.Tag("v.1.3.11");
        repository.Git("checkout", "-q", "hotfix/b");
        repository.Commit("Fix B");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.UnmergedReleases.Select(x => x.Version.ToNormalizedString()).Should().Equal("1.3.20", "1.3.11");
        result.GetDivergedRelease(10)!.Version.ToNormalizedString().Should().Be("1.3.20");
        result.GetReleasesInRoom(10).Select(x => x.ToNormalizedString()).Should().Equal("1.3.11");
    }

    [Test]
    public void Read_When_TheBaseIsTheLastPatchOfItsRoom_Then_HeadShouldBeAHotfixWithAFullRoom()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Git("branch", "hotfix/1.3.10");
        repository.Commit("Release");
        repository.Tag("v.1.3.20");
        repository.Git("checkout", "-q", "hotfix/1.3.10");
        repository.Commit("Last fix");
        repository.Tag("v.1.3.19");
        repository.Commit("One more fix");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.19");
        result.GetDivergedRelease(10)!.Version.ToNormalizedString().Should().Be("1.3.20");
        Hotfix.GetRoomText(result.BaseVersion, 10).Should().Be("empty");
    }

    [Test]
    public void Read_When_HeadIsOnMainWithAnUnmergedHotfixOfTheBase_Then_HeadShouldNotBeAHotfix()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Git("branch", "hotfix/1.3.10");
        repository.Git("checkout", "-q", "hotfix/1.3.10");
        repository.Commit("Fix");
        repository.Tag("v.1.3.11");
        repository.Git("checkout", "-q", "main");
        repository.Commit("Feature");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.UnmergedReleases.Select(x => x.Version.ToNormalizedString()).Should().Equal("1.3.11");
        result.GetDivergedRelease(10).Should().BeNull();
        result.GetReleasesInRoom(10).Select(x => x.ToNormalizedString()).Should().Equal("1.3.11");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Read_When_AMarkerIsInTheHistoryOfHead_Then_ItShouldBeTheBaseButNotReleaseTheNotes(bool isAnnotated)
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial", "Initial release");
        repository.Tag("v.1.3.10");
        repository.Commit("Release", "Added A");
        repository.Mark("v.1.3.20", isAnnotated: isAnnotated);
        repository.Commit("Feature", "Added B");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.20");
        result.IsReserved(result.BaseVersion).Should().BeTrue();
        GetTexts(result.TakenVersions).Should().Equal("1.3.20", "1.3.10");
        GetTexts(result.ReservedVersions).Should().Equal("1.3.20");
        result.UnmergedReleases.Should().BeEmpty();
        result.PendingNotes.Should().Equal("Added A", "Added B");
        result.ReleasedLines.Should().ContainSingle().Which.Notes.Should().Equal("Initial release");
    }

    [Test]
    public void Read_When_TheOwnMarkerIsAtHead_Then_TheNotesShouldBeThoseSinceTheLastTag()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial", "Initial release");
        repository.Tag("v.1.3.10");
        repository.Commit("Release", "Added A");
        repository.Mark("v.1.3.20");

        var result = Read(repository);

        result.FormatReleaseNotes(NuGetVersion.Parse("1.4.0"), "Unreleased").Should().Be("1.4 - Added A\n1.3 - Initial release");
    }

    [TestCase("v.1.3.20", true)]
    [TestCase("v.1.3.20", false)]
    [TestCase("v.1.3.20.0", true)]
    public void Read_When_AMarkerInTheHistoryOfHeadHasATagOnAnotherCommit_Then_OnlyTheTagShouldCountWhereverItIs(string tagName, bool isAnnotated)
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Commit("Release");
        repository.Mark("v.1.3.20", isAnnotated: isAnnotated);
        repository.Git("checkout", "-q", "-b", "other", "v.1.3.10");
        var tagCommit = repository.Commit("Other release");
        repository.Tag(tagName);
        repository.Git("checkout", "-q", "main");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.ReservedVersions.Should().BeEmpty();
        GetTexts(result.TakenVersions).Should().Equal("1.3.20", "1.3.10");
        result.UnmergedReleases.Should().ContainSingle().Which.Commit.Should().Be(tagCommit);
    }

    [Test]
    public void Read_When_AMarkerIsNotInTheHistoryOfHead_Then_ItShouldBeAnUnmergedReleaseOfTheLineAndTakenOnEveryLine()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        var head = repository.Commit("Feature");
        var descendant = repository.Commit("Release");
        repository.Mark("v.1.3.20");
        repository.Git("checkout", "-q", "-b", "other", "v.1.3.10");
        var diverged = repository.Commit("Other release");
        repository.Mark("v.1.3.30");
        repository.Mark("v.1.4.0");
        repository.Tag("v.2.0.0");
        repository.Git("checkout", "-q", head);

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.UnmergedReleases.Should().Equal(
            new UnmergedRelease(NuGetVersion.Parse("1.3.30"), diverged, false),
            new UnmergedRelease(NuGetVersion.Parse("1.3.20"), descendant, true));
        GetTexts(result.TakenVersions).Should().Equal("2.0.0", "1.4.0", "1.3.30", "1.3.20", "1.3.10");
        GetTexts(result.ReservedVersions).Should().Equal("1.4.0", "1.3.30", "1.3.20");
        result.GetDivergedRelease(10).Should().BeNull();
    }

    [Test]
    public void Read_When_NoTagOrMarkerIsInTheHistoryOfHead_Then_TheOthersShouldStillBeTaken()
    {
        using var repository = GitTestRepository.Create();
        var head = repository.Commit("Initial");
        repository.Commit("Release");
        repository.Mark("v.1.4.0");
        repository.Tag("v.1.3.0");
        repository.Git("checkout", "-q", head);

        var result = Read(repository);

        result.BaseVersion.Should().BeNull();
        result.UnmergedReleases.Should().BeEmpty();
        GetTexts(result.TakenVersions).Should().Equal("1.4.0", "1.3.0");
        GetTexts(result.ReservedVersions).Should().Equal("1.4.0");
    }

    [Test]
    public void Read_When_AFailedReleaseLeftItsMarker_Then_ItsNotesShouldBelongToTheReleaseThatShippedThem()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial", "Initial release");
        repository.Tag("v.1.3.10");
        repository.Commit("Failed release", "Added A");
        repository.Mark("v.1.4.0");
        repository.Commit("Release", "Fixed B");
        repository.Tag("v.1.5.0");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.5.0");
        GetTexts(result.ReservedVersions).Should().Equal("1.4.0");
        result.FormatReleaseNotes(null, "Unreleased").Should().Be("1.5 - Added A, Fixed B\n1.3 - Initial release");
    }

    [Test]
    public void Read_When_AMarkerIsNotAStableVersionOfTheFormat_Then_ItShouldNotCount()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Mark("v.1.3.20-beta");
        repository.Mark("v.next");
        repository.Mark("Unit/v.1.3.20");
        repository.Mark("v.1.3.20", "HEAD:file0.txt", false);

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.10");
        result.ReservedVersions.Should().BeEmpty();
        GetTexts(result.TakenVersions).Should().Equal("1.3.10");
    }

    [Test]
    public void Read_When_MarkersArePackedOrReadFromALinkedWorkTree_Then_TheyShouldCount()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Mark("v.1.3.20");
        repository.Git("pack-refs", "--all");
        var workTreeDirectory = Path.Combine(repository.RootDirectory, "worktree");
        repository.Git("worktree", "add", "-q", "-b", "feature", workTreeDirectory);

        File.Exists(Path.Combine(repository.GitDirectory, "refs", "versioneer", "pending", "v.1.3.20")).Should().BeFalse();
        Read(repository).BaseVersion!.ToNormalizedString().Should().Be("1.3.20");
        Read(workTreeDirectory, Format).BaseVersion!.ToNormalizedString().Should().Be("1.3.20");
    }

    [Test]
    public void Read_When_TheObjectOfAMarkerIsMissing_Then_ResultShouldBeAnError()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v.1.3.10");
        repository.Mark("v.1.3.20");
        File.WriteAllText(Path.Combine(repository.GitDirectory, "refs", "versioneer", "pending", "v.1.3.20"), "1234567890123456789012345678901234567890\n");

        var result = new GitReleaseHistoryReader(new GitCommandRunner()).Read(GitRepository.Find(repository.Directory)!, Format, GitReleaseHistoryReader.DefaultTrailer);

        result.IsSuccess.Should().BeFalse();
    }

    [Test]
    public void Read_When_LogDecorateIsFull_Then_TagsShouldStillBeFoundAndReleaseTheirNotes()
    {
        using var repository = GitTestRepository.Create();
        repository.Git("config", "log.decorate", "full");
        repository.Commit("Initial", "Initial release");
        repository.Tag("v.1.3.10");
        repository.Commit("Release", "Added A");
        repository.Tag("v.1.3.20");
        repository.Mark("v.1.3.20");

        var result = Read(repository);

        result.BaseVersion!.ToNormalizedString().Should().Be("1.3.20");
        result.ReservedVersions.Should().BeEmpty();
        result.PendingNotes.Should().BeEmpty();
    }

    [Test]
    public void Read_When_NamesHaveACommaAndACommitHasSeveral_Then_TheyShouldAllBeFound()
    {
        using var repository = GitTestRepository.Create();
        repository.Commit("Initial");
        repository.Tag("v,1.3.10");
        repository.Mark("v,1.3.20", prefix: "refs/a,b/");
        repository.Mark("v,1.3.30", isAnnotated: false, prefix: "refs/a,b/");

        var result = Read(repository.Directory, ReleaseTagFormat.Create("v,{Version}", "refs/a,b/").Value!);

        GetTexts(result.TakenVersions).Should().Equal("1.3.30", "1.3.20", "1.3.10");
        GetTexts(result.ReservedVersions).Should().Equal("1.3.30", "1.3.20");
    }

    [Test]
    public void GetLogArguments_Then_TheTrailerAndTagGlobShouldBeUsed()
    {
        var result = GitReleaseHistoryReader.GetLogArguments(Format, "Release-Note");

        result.Should().Contain("--glob=refs/versioneer/pending/v.*").And.Contain("--decorate-refs=refs/versioneer/pending/v.*").And.Contain("log.decorate=short");
        result.Should().Contain("--topo-order").And.Contain("--tags=v.*").And.Contain("--decorate-refs=refs/tags/v.*").And.Contain("HEAD");
        result.Should().Contain(x => x.Contains("%(trailers:key=Release-Note,valueonly,unfold,separator=%x1f)"));
    }

    [TestCase("Release-Note", true)]
    [TestCase("Changelog", true)]
    [TestCase("", false)]
    [TestCase("-Note", false)]
    [TestCase("Release Note", false)]
    [TestCase("Note,valueonly", false)]
    public void IsValidTrailer_Then_ResultShouldBeExpected(string trailer, bool expectedResult)
    {
        GitReleaseHistoryReader.IsValidTrailer(trailer).Should().Be(expectedResult);
    }

    private static GitReleaseHistory Read(GitTestRepository repository)
    {
        return Read(repository.Directory, Format);
    }

    private static GitReleaseHistory Read(string directory, ReleaseTagFormat releaseTagFormat)
    {
        var gitRepository = GitRepository.Find(directory)!;
        var result = new GitReleaseHistoryReader(new GitCommandRunner()).Read(gitRepository, releaseTagFormat, GitReleaseHistoryReader.DefaultTrailer);
        result.IsSuccess.Should().BeTrue();
        return result.Value!;
    }

    private static IEnumerable<string> GetTexts(IEnumerable<NuGetVersion> versions)
    {
        return versions.Select(x => x.ToNormalizedString());
    }

    private sealed class Log
    {
        private readonly StringBuilder stringBuilder = new();

        public Log Add(string sha, string parents, string decorations, params string[] notes)
        {
            this.stringBuilder.Append(sha).Append('\u001f').Append(parents).Append('\u001f').Append(decorations).Append('\u001f').Append(string.Join("\u001f", notes)).Append('\u001e').Append('\n');
            return this;
        }

        public override string ToString()
        {
            return this.stringBuilder.ToString();
        }
    }
}
