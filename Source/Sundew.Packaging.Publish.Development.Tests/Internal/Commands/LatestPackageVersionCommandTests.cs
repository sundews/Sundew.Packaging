// --------------------------------------------------------------------------------------------------------------------
// <copyright file="LatestPackageVersionCommandTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Development.Tests.Internal.Commands;

using System;
using System.IO;
using System.Threading.Tasks;
using AwesomeAssertions;
using Moq;
using NuGet.Configuration;
using NuGet.Frameworks;
using NuGet.Packaging;
using NuGet.Packaging.Core;
using NuGet.Versioning;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Xunit;
using ILogger = Sundew.Packaging.Versioning.Logging.ILogger;

public sealed class LatestPackageVersionCommandTests : IDisposable
{
    private const string APackageId = "A.Package";
    private readonly ILogger logger = New.Mock<ILogger>();
    private readonly LatestPackageVersionCommand testee;
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"spp-feed-{Guid.NewGuid():N}");
    private FailingFeed? failingFeed;

    public LatestPackageVersionCommandTests()
    {
        this.testee = new LatestPackageVersionCommand(this.logger, New.Mock<NuGet.Common.ILogger>());
        Directory.CreateDirectory(this.folder);
    }

    public void Dispose()
    {
        this.failingFeed?.Dispose();
        Directory.Delete(this.folder, true);
    }

    [Theory]
    [InlineData("Serilog", "2.7", true, false, "2.7.2-dev-01041")]
    [InlineData("Serilog", "2.7", false, false, "2.7.1")]
    [InlineData("Serilog", "2.2", false, false, "2.2.1")]
    [InlineData("Serilog", "2.2.0", false, true, "2.2.0")]
    public async Task GetLatestVersion_Then_ResultShouldBeExpectedResult(string packageId, string version, bool allowPrerelease, bool includePatchInMatch, string expectedVersion)
    {
        var result = await this.testee.GetLatestMajorMinorVersion(
            packageId,
            new[] { new PackageSource(NuGetConstants.V3FeedUrl) },
            NuGetVersion.Parse(version),
            includePatchInMatch,
            allowPrerelease);

        result.Should().Be(NuGetVersion.Parse(expectedVersion));
    }

    [Fact]
    public async Task GetLatestMajorMinorVersion_When_ASourceIsUnreachableAndItMustNotBe_Then_VersioningExceptionShouldNameTheSource()
    {
        var unreachableSource = this.GetUnreachableSource();
        this.AddPackageToFolder("1.2.3");

        var action = () => this.CreateFailingTestee().GetLatestMajorMinorVersion(APackageId, new[] { new PackageSource(this.folder), unreachableSource }, new NuGetVersion(1, 2, 0), false, false);

        (await action.Should().ThrowAsync<VersioningException>()).Which.Message.Should().Contain(APackageId).And.Contain(unreachableSource.Source).And.NotContain(this.folder);
    }

    [Fact]
    public async Task GetMajorMinorVersions_When_ASourceIsUnreachableAndItMustNotBe_Then_VersioningExceptionShouldBeThrown()
    {
        var action = () => this.CreateFailingTestee().GetMajorMinorVersions(APackageId, new[] { this.StartServer("503 Service Unavailable") }, new NuGetVersion(1, 2, 0), false);

        await action.Should().ThrowAsync<VersioningException>();
    }

    [Fact]
    public async Task GetLatestMajorMinorVersion_When_ASourceIsUnreachableInALocalBuild_Then_TheOtherSourcesShouldCountWithAWarning()
    {
        var unreachableSource = this.StartServer("503 Service Unavailable");
        this.AddPackageToFolder("1.2.3");

        var result = await this.testee.GetLatestMajorMinorVersion(APackageId, new[] { new PackageSource(this.folder), unreachableSource }, new NuGetVersion(1, 2, 0), false, false);

        result.Should().Be(new NuGetVersion(1, 2, 3));
        this.logger.Verify(x => x.LogWarning(It.Is<string>(message => message.Contains(unreachableSource.Source))), Times.Once);
    }

    [Theory]
    [InlineData("400 Bad Request", false)]
    [InlineData("401 Unauthorized", false)]
    [InlineData("404 Not Found", false)]
    [InlineData("405 Method Not Allowed", false)]
    [InlineData("200 OK", true)]
    [InlineData("403 Forbidden", true)]
    [InlineData("429 Too Many Requests", true)]
    [InlineData("503 Service Unavailable", true)]
    public async Task GetLatestMajorMinorVersion_When_ASourceAnswersWithAnError_Then_OnlyASetupErrorShouldNotThrow(string status, bool expectedToThrow)
    {
        var source = this.StartServer(status);

        var action = () => this.CreateFailingTestee().GetLatestMajorMinorVersion(APackageId, new[] { source }, new NuGetVersion(1, 2, 0), false, false);

        if (expectedToThrow)
        {
            await action.Should().ThrowAsync<VersioningException>();
        }
        else
        {
            (await action.Should().NotThrowAsync()).Which.Should().BeNull();
            this.logger.Verify(x => x.LogWarning(It.Is<string>(message => message.Contains(source.Source))), Times.Once);
        }
    }

    [Fact]
    public async Task GetLatestMajorMinorVersion_When_TheSourceDoesNotHaveThePackage_Then_ResultShouldBeNullWithoutAWarning()
    {
        var result = await this.CreateFailingTestee().GetLatestMajorMinorVersion(APackageId, new[] { new PackageSource(this.folder) }, new NuGetVersion(1, 2, 0), false, false);

        result.Should().BeNull();
        this.logger.Verify(x => x.LogWarning(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetLatestMajorMinorVersion_When_AnUnreadableSourceIsListedUnderTwoNames_Then_ThereShouldBeOneWarning()
    {
        var source = this.StartServer("503 Service Unavailable");

        await this.testee.GetLatestMajorMinorVersion(APackageId, new[] { source, new PackageSource(source.Source, "Feed") }, new NuGetVersion(1, 2, 0), false, false);

        this.logger.Verify(x => x.LogWarning(It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task GetLatestMajorMinorVersion_When_ADisabledSourceCannotBeRead_Then_ThereShouldBeNoWarning()
    {
        var source = this.StartServer("404 Not Found");
        source.IsEnabled = false;

        var result = await this.testee.GetLatestMajorMinorVersion(APackageId, new[] { source }, new NuGetVersion(1, 2, 0), false, false);

        result.Should().BeNull();
        this.logger.Verify(x => x.LogWarning(It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData("503 Service Unavailable", true, true)]
    [InlineData("503 Service Unavailable", false, false)]
    [InlineData("404 Not Found", true, false)]
    public void GetVersion_When_IncrementPatchIfStableExistAndASourceCannotBeRead_Then_ItShouldThrowOrWarnLikeTheOtherModes(string status, bool failOnUnreachableSource, bool expectedToThrow)
    {
        var source = this.StartServer(status);
        this.AddPackageToFolder("1.2.3");
        var versioner = new PackageVersioner(new PackageExistsCommand(New.Mock<NuGet.Common.ILogger>(), this.logger, failOnUnreachableSource), New.Mock<ILatestPackageVersionCommand>(), this.logger);
        var stage = new SelectedStage(new Stage(null, source.Source, null, null, null, "integration", "ci", false, source.Source, null, null, null, true, BuildPromotion.None), null, null);

        var action = () => versioner.GetVersion(APackageId, new NuGetVersion(1, 2, 3), null, null, VersioningMode.IncrementPatchIfStableExistForPrerelease, stage, new[] { new PackageSource(this.folder), source }, DateTime.UtcNow, null, null, string.Empty);

        if (expectedToThrow)
        {
            action.Should().Throw<VersioningException>().Which.Message.Should().Contain(source.Source);
        }
        else
        {
            action.Should().NotThrow().Which.Patch.Should().Be(4);
            this.logger.Verify(x => x.LogWarning(It.Is<string>(message => message.Contains(source.Source))), Times.Once);
        }
    }

    private LatestPackageVersionCommand CreateFailingTestee()
    {
        return new LatestPackageVersionCommand(this.logger, New.Mock<NuGet.Common.ILogger>(), true);
    }

    private PackageSource GetUnreachableSource()
    {
        // Nothing listens on the port any more once the feed is disposed.
        using var feed = new FailingFeed("200 OK");
        return feed.Source;
    }

    private PackageSource StartServer(string status)
    {
        this.failingFeed = new FailingFeed(status);
        return this.failingFeed.Source;
    }

    private void AddPackageToFolder(string version)
    {
        var builder = new PackageBuilder { Id = APackageId, Version = NuGetVersion.Parse(version), Description = "A package" };
        builder.Authors.Add("Author");
        builder.DependencyGroups.Add(new PackageDependencyGroup(NuGetFramework.AnyFramework, new[] { new PackageDependency("B.Package") }));
        using var stream = File.Create(Path.Combine(this.folder, $"{APackageId}.{version}.nupkg"));
        builder.Save(stream);
    }
}