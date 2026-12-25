// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistoryTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Git;

using System;
using AwesomeAssertions;
using global::NuGet.Versioning;
using NUnit.Framework;
using Sundew.Packaging.Git;

[TestFixture]
public class GitReleaseHistoryTests
{
    private static readonly GitReleaseHistory History = new(
        NuGetVersion.Parse("18.1.2"),
        new[] { "Pending A", "Pending B" },
        new[]
        {
            new ReleaseNotesLine(18, 1, new[] { "Weak events", "MultiLock" }),
            new ReleaseNotesLine(18, 0, new[] { ".NET 11 support" }),
            new ReleaseNotesLine(17, 0, new[] { "Notifications" }),
        });

    [Test]
    public void FormatReleaseNotes_When_PendingVersionIsANewLine_Then_PendingLineShouldBeFirstWithThatLabel()
    {
        var result = History.FormatReleaseNotes(NuGetVersion.Parse("19.0.0"), "Unreleased");

        result.Should().Be("19.0 - Pending A, Pending B\n18.1 - Weak events, MultiLock\n18.0 - .NET 11 support\n17.0 - Notifications");
    }

    [Test]
    public void FormatReleaseNotes_When_PendingVersionIsInTheLineOfTheBase_Then_PendingNotesShouldBeAppendedToThatLine()
    {
        var result = History.FormatReleaseNotes(NuGetVersion.Parse("18.1.3-u20261215-101010-pre"), "Unreleased");

        result.Should().Be("18.1 - Weak events, MultiLock, Pending A, Pending B\n18.0 - .NET 11 support\n17.0 - Notifications");
    }

    [Test]
    public void FormatReleaseNotes_When_NoPendingVersion_Then_PendingNotesShouldBeLabelledWithTheLineOfTheNextPatchAfterTheBase()
    {
        var result = History.FormatReleaseNotes(null, "Unreleased");

        result.Should().StartWith("18.1 - Weak events, MultiLock, Pending A, Pending B\n");
    }

    [Test]
    public void FormatReleaseNotes_When_NoPendingVersionAndNoBase_Then_FallbackLabelShouldBeUsed()
    {
        var testee = new GitReleaseHistory(null, new[] { "First" }, Array.Empty<ReleaseNotesLine>());

        var result = testee.FormatReleaseNotes(null, "Unreleased");

        result.Should().Be("Unreleased - First");
    }

    [Test]
    public void FormatReleaseNotes_When_ThereAreNoNotes_Then_ResultShouldBeEmpty()
    {
        var testee = new GitReleaseHistory(NuGetVersion.Parse("1.0.0"), Array.Empty<string>(), Array.Empty<ReleaseNotesLine>());

        var result = testee.FormatReleaseNotes(NuGetVersion.Parse("1.0.1"), "Unreleased");

        result.Should().BeEmpty();
        testee.HasNotes.Should().BeFalse();
    }

    [TestCase(false, false, false, "1.3.30")]
    [TestCase(true, false, false, "1.3.30")]
    [TestCase(false, true, false, null)]
    [TestCase(false, false, true, null)]
    public void GetDivergedRelease_When_AnyReleaseFromTheBoundaryOnContainsHead_Then_ItShouldBeAStaleRunAndNoHotfix(bool roomContainsHead, bool boundaryContainsHead, bool highestContainsHead, string? expectedVersion)
    {
        var testee = new GitReleaseHistory(
            NuGetVersion.Parse("1.3.10"),
            Array.Empty<string>(),
            Array.Empty<ReleaseNotesLine>(),
            new[]
            {
                new UnmergedRelease(NuGetVersion.Parse("1.3.11"), "a", roomContainsHead),
                new UnmergedRelease(NuGetVersion.Parse("1.3.20"), "b", boundaryContainsHead),
                new UnmergedRelease(NuGetVersion.Parse("1.3.30"), "c", highestContainsHead),
            });

        var result = testee.GetDivergedRelease(10);

        result?.Version.ToNormalizedString().Should().Be(expectedVersion);
        (result == null).Should().Be(expectedVersion == null);
    }
}
