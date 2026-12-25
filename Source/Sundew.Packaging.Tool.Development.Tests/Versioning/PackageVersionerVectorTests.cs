// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageVersionerVectorTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.Linq;
using AwesomeAssertions;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Logging;

/// <summary>
/// Runs the cases that were generated from <see cref="PackageVersioner"/>, and which Versioneer's copy of the logic must match.
/// A failure means that SPP versions differently than before: when that is wanted, regenerate the cases and check that Versioneer follows (see Spec/README.md).
/// </summary>
[TestFixture]
public class PackageVersionerVectorTests
{
    private static IEnumerable<string> Ids => SharedVectors.GetIds(SharedVectors.TestVectors);

    [TestCaseSource(nameof(Ids))]
    public void GetVersion_When_TheVersionsAreOnTheFeed_Then_ResultShouldMatchTheVector(string id)
    {
        VersionShouldMatchTheVector(id, isTagged: false);
    }

    [TestCaseSource(nameof(Ids))]
    public void GetVersion_When_TheVersionsAreOnlyReleaseTags_Then_ResultShouldMatchTheVector(string id)
    {
        VersionShouldMatchTheVector(id, isTagged: true);
    }

    [Test]
    public void TheVectors_Then_EveryVersioningModeShouldBeCovered()
    {
        SharedVectors.GetFormatVersion(SharedVectors.TestVectors).Should().Be(1);
        Ids.Should().OnlyHaveUniqueItems();
        Ids.Select(x => SharedVectors.GetText(SharedVectors.Get(SharedVectors.TestVectors, x).Case.GetProperty("input"), "mode"))
            .Distinct().Should().BeEquivalentTo(Enum.GetNames<VersioningMode>());
    }

    private static void VersionShouldMatchTheVector(string id, bool isTagged)
    {
        var (vector, buildDateTime) = SharedVectors.Get(SharedVectors.TestVectors, id);
        var input = vector.GetProperty("input");
        var expected = vector.GetProperty("expected");
        var knownVersions = SharedVectors.GetVersions(input, "knownVersions");
        var feed = new FeedVersionCommands(isTagged ? [] : knownVersions);
        var testee = new PackageVersioner(feed, feed, New.Mock<ILogger>());
        var stageName = SharedVectors.GetText(input, "stage")!;
        var stage = new Stage(
            null,
            "push-source",
            null,
            null,
            null,
            stageName,
            stageName,
            input.GetProperty("isStable").GetBoolean(),
            "feed-source",
            SharedVectors.GetText(input, "prereleaseFormat"),
            null,
            null,
            true,
            BuildPromotion.None);

        var result = testee.GetVersion(
            "Package",
            NuGetVersion.Parse(SharedVectors.GetText(input, "baseVersion")!),
            SharedVectors.GetText(input, "versionFormat"),
            SharedVectors.GetText(input, "forceVersion"),
            Enum.Parse<VersioningMode>(SharedVectors.GetText(input, "mode")!),
            new SelectedStage(stage, SharedVectors.GetText(input, "prefix"), SharedVectors.GetText(input, "postfix")),
            [new PackageSource("feed-source")],
            buildDateTime,
            SharedVectors.GetText(input, "metadata"),
            SharedVectors.GetText(input, "metadataFormat"),
            SharedVectors.GetText(input, "parameter") ?? string.Empty,
            takenVersions: isTagged ? knownVersions.Where(x => !x.IsPrerelease).ToList() : null);

        result.ToNormalizedString().Should().Be(SharedVectors.GetText(expected, "version"));
        result.ToFullString().Should().Be(SharedVectors.GetText(expected, "fullVersion"));
        NuGetVersion.TryParse(result.ToFullString(), out _).Should().Be(expected.GetProperty("isValidNuGetVersion").GetBoolean());
    }
}
