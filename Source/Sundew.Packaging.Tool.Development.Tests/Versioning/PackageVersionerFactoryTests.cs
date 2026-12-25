// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageVersionerFactoryTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using AwesomeAssertions;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Logging;

/// <summary>
/// Guards that stage-build and version, which both use the factory, give no version when a feed cannot be reached.
/// </summary>
[TestFixture]
public class PackageVersionerFactoryTests
{
    [TestCase(VersioningMode.AutomaticLatestPatch)]
    [TestCase(VersioningMode.AutomaticLatestRevision)]
    [TestCase(VersioningMode.IncrementPatchIfStableExistForPrerelease)]
    public void Create_When_AFeedCannotBeReached_Then_TheVersionerShouldThrow(VersioningMode versioningMode)
    {
        using var feed = new FailingFeed("503 Service Unavailable");
        var stage = new SelectedStage(new Stage(null, feed.Source.Source, null, null, null, "integration", "ci", false, feed.Source.Source, null, null, null, true, BuildPromotion.None), null, null);

        var act = () => PackageVersionerFactory.Create(New.Mock<ILogger>())
            .GetVersion("A.Package", new NuGetVersion(1, 2, 3), null, null, versioningMode, stage, [feed.Source], DateTime.UtcNow, null, null, string.Empty);

        act.Should().Throw<VersioningException>().Which.Message.Should().Contain(feed.Source.Source);
    }
}