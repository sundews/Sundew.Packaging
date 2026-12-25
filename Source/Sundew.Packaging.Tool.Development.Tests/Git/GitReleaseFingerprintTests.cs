// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseFingerprintTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Git;

using System;
using System.IO;
using AwesomeAssertions;
using NUnit.Framework;
using Sundew.Packaging.Git;

[TestFixture]
public class GitReleaseFingerprintTests
{
    private const string Format = "v.{Version}";
    private const string MarkerPrefix = ReleaseTagFormat.DefaultMarkerPrefix;
    private const string Trailer = "Release-Note";
    private GitTestRepository repository = null!;

    [SetUp]
    public void Setup()
    {
        this.repository = GitTestRepository.Create();
        this.repository.Commit("One");
        this.repository.Tag("v.1.0.0");
        this.repository.Commit("Two");
    }

    [TearDown]
    public void TearDown()
    {
        this.repository.Dispose();
    }

    [Test]
    public void Compute_When_NothingChanged_Then_KeyShouldBeStable()
    {
        var first = this.Compute();
        var second = this.Compute();

        first.Should().NotBeNullOrEmpty();
        second.Should().Be(first);
    }

    [Test]
    public void Compute_When_FormatMarkerPrefixOrTrailerDiffers_Then_KeyShouldChange()
    {
        var gitRepository = GitRepository.Find(this.repository.Directory)!;

        var key = GitReleaseFingerprint.Compute(gitRepository, Format, MarkerPrefix, Trailer);

        GitReleaseFingerprint.Compute(gitRepository, "release/{Version}", MarkerPrefix, Trailer).Should().NotBe(key);
        GitReleaseFingerprint.Compute(gitRepository, Format, MarkerPrefix, "Changelog").Should().NotBe(key);
        GitReleaseFingerprint.Compute(gitRepository, Format, "refs/pending/", Trailer).Should().NotBe(key);
    }

    [Test]
    public void Compute_When_ACommitIsMade_Then_KeyShouldChange()
    {
        var before = this.Compute();

        this.repository.Commit("Three");

        this.Compute().Should().NotBe(before);
    }

    [Test]
    public void Compute_When_HeadMovesToAnotherBranch_Then_KeyShouldChange()
    {
        this.repository.Git("branch", "other", "HEAD~1");
        var before = this.Compute();

        this.repository.Git("checkout", "-q", "other");

        this.Compute().Should().NotBe(before);
    }

    [Test]
    public void Compute_When_HeadIsDetached_Then_KeyShouldChangeAndStillBeComputed()
    {
        var before = this.Compute();

        this.repository.Git("checkout", "-q", "--detach", "HEAD~1");

        var after = this.Compute();
        after.Should().NotBeNull();
        after.Should().NotBe(before);
    }

    [Test]
    public void Compute_When_ATagIsAdded_Then_KeyShouldChange()
    {
        var before = this.Compute();

        this.repository.Tag("v.1.0.1");

        this.Compute().Should().NotBe(before);
    }

    [Test]
    public void Compute_When_ATagIsDeleted_Then_KeyShouldChange()
    {
        var before = this.Compute();

        this.repository.Git("tag", "-d", "v.1.0.0");

        this.Compute().Should().NotBe(before);
    }

    [Test]
    public void Compute_When_AMarkerIsAddedPackedOrDeleted_Then_KeyShouldChangeEachTime()
    {
        var before = this.Compute();

        this.repository.Mark("Unit/v.1.0.1");
        var added = this.Compute();
        this.repository.Git("pack-refs", "--all");
        var packed = this.Compute();
        this.repository.Git("update-ref", "-d", MarkerPrefix + "Unit/v.1.0.1");
        var deleted = this.Compute();

        new[] { before, added, packed, deleted }.Should().OnlyHaveUniqueItems().And.NotContainNulls();
    }

    [Test]
    public void Compute_When_ALooseMarkerIsDeleted_Then_KeyShouldBeAsBeforeIt()
    {
        var before = this.Compute();
        this.repository.Mark("v.1.0.1", isAnnotated: false);
        var added = this.Compute();

        this.repository.Git("update-ref", "-d", MarkerPrefix + "v.1.0.1");

        added.Should().NotBe(before);
        this.Compute().Should().Be(before);
    }

    [Test]
    public void Compute_When_TheShallowFileIsRemoved_Then_KeyShouldChange()
    {
        var shallowFilePath = Path.Combine(this.repository.GitDirectory, "shallow");
        File.WriteAllText(shallowFilePath, this.repository.Git("rev-parse", "HEAD") + "\n");
        var shallow = this.Compute();

        File.Delete(shallowFilePath);

        this.Compute().Should().NotBe(shallow);
    }

    [Test]
    public void Compute_When_RefsArePacked_Then_KeyShouldChange()
    {
        var before = this.Compute();

        this.repository.Git("pack-refs", "--all");
        var packed = this.Compute();
        File.AppendAllText(Path.Combine(this.repository.GitDirectory, "packed-refs"), string.Empty);
        File.SetLastWriteTimeUtc(Path.Combine(this.repository.GitDirectory, "packed-refs"), DateTime.UtcNow.AddMinutes(1));

        packed.Should().NotBeNull();
        packed.Should().NotBe(before);
        this.Compute().Should().NotBe(packed);
    }

    [Test]
    public void Compute_When_BranchIsOnlyInPackedRefs_Then_ACommitShouldStillChangeTheKey()
    {
        this.repository.Git("pack-refs", "--all");
        var before = this.Compute();

        this.repository.Commit("Three");

        this.Compute().Should().NotBe(before);
    }

    [Test]
    public void Compute_When_InALinkedWorkTree_Then_TheGitFileShouldBeFollowedAndACommitThereShouldChangeTheKey()
    {
        var workTreeDirectory = Path.Combine(this.repository.RootDirectory, "worktree");
        this.repository.Git("worktree", "add", "-q", "-b", "feature", workTreeDirectory);
        var gitRepository = GitRepository.Find(Path.Combine(workTreeDirectory))!;
        var before = GitReleaseFingerprint.Compute(gitRepository, Format, MarkerPrefix, Trailer);

        this.repository.CommitIn(workTreeDirectory, "In work tree");

        File.Exists(Path.Combine(workTreeDirectory, ".git")).Should().BeTrue();
        gitRepository.WorkTreeRoot.Should().Be(workTreeDirectory);
        Path.GetFullPath(gitRepository.CommonDirectory!).TrimEnd(Path.DirectorySeparatorChar).Should().Be(Path.GetFullPath(this.repository.GitDirectory));
        gitRepository.GitDirectory.Should().NotBe(gitRepository.CommonDirectory);
        before.Should().NotBeNull();
        GitReleaseFingerprint.Compute(gitRepository, Format, MarkerPrefix, Trailer).Should().NotBe(before);
    }

    [Test]
    public void Compute_When_TheGitFileIsNotRecognized_Then_KeyShouldBeNull()
    {
        var directory = Path.Combine(this.repository.RootDirectory, "unknown");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, ".git"), "something else");

        var gitRepository = GitRepository.Find(directory)!;

        gitRepository.CanReadReferences.Should().BeFalse();
        GitReleaseFingerprint.Compute(gitRepository, Format, MarkerPrefix, Trailer).Should().BeNull();
    }

    [Test]
    public void Compute_When_ConfigSaysReftable_Then_KeyShouldBeNull()
    {
        File.AppendAllText(Path.Combine(this.repository.GitDirectory, "config"), "[extensions]\n\trefStorage = reftable\n");

        var gitRepository = GitRepository.Find(this.repository.Directory)!;

        gitRepository.UsesReftable.Should().BeTrue();
        GitReleaseFingerprint.Compute(gitRepository, Format, MarkerPrefix, Trailer).Should().BeNull();
    }

    [Test]
    public void Get_When_RepositoryUsesReftable_Then_NoCacheShouldBeWrittenAndGitShouldStillBeUsed()
    {
        using var reftableRepository = GitTestRepository.Create("--ref-format=reftable");
        reftableRepository.Commit("One", "First");
        reftableRepository.Tag("v.1.0.0");
        reftableRepository.Commit("Two", "Second");
        reftableRepository.Mark("v.1.0.1");
        var cacheFilePath = Path.Combine(reftableRepository.RootDirectory, "cache.spprh");

        var result = new GitReleaseHistoryProvider(new GitCommandRunner()).Get(reftableRepository.Directory, ReleaseTagFormat.Create(Format).Value!, Trailer, cacheFilePath);

        GitRepository.Find(reftableRepository.Directory)!.UsesReftable.Should().BeTrue();
        result.Value!.BaseVersion!.ToNormalizedString().Should().Be("1.0.1");
        result.Value.ReservedVersions.Should().ContainSingle();
        result.Value.PendingNotes.Should().Equal("Second");
        File.Exists(cacheFilePath).Should().BeFalse();
    }

    private string? Compute()
    {
        return GitReleaseFingerprint.Compute(GitRepository.Find(this.repository.Directory)!, Format, MarkerPrefix, Trailer);
    }
}
