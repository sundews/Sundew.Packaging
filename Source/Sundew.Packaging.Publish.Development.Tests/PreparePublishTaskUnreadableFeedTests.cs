// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PreparePublishTaskUnreadableFeedTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Development.Tests;

using System;
using System.Globalization;
using AwesomeAssertions;
using Moq;
using NuGet.Configuration;
using Sundew.Base.Time;
using Sundew.Packaging.Development.Testing;
using Sundew.Packaging.Publish;
using Sundew.Packaging.Publish.Internal;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.IO;
using Sundew.Packaging.Versioning.NuGet.Configuration;
using Xunit;
using ILogger = Sundew.Packaging.Versioning.Logging.ILogger;

/// <summary>
/// Guards that a build goes on when a feed cannot be read, with the versioner the task creates itself, so that local builds work offline.
/// </summary>
public class PreparePublishTaskUnreadableFeedTests
{
    [Theory]
    [InlineData(VersioningMode.AutomaticLatestPatch)]
    [InlineData(VersioningMode.IncrementPatchIfStableExistForPrerelease)]
    public void Execute_When_AFeedCannotBeRead_Then_ItShouldSucceedWithAWarning(VersioningMode versioningMode)
    {
        using var feed = new FailingFeed("503 Service Unavailable");
        var buildDateTimeFilePath = Paths.EnsurePlatformPath(@"c:\a\BuildDateTime.path");
        var fileSystem = New.Mock<IFileSystem>();
        var settingsFactory = New.Mock<ISettingsFactory>();
        var defaultSettings = New.Mock<ISettings>();
        var dateTime = New.Mock<IDateTime>();
        var logger = New.Mock<ILogger>();
        var now = new DateTime(2016, 01, 08, 17, 36, 13, DateTimeKind.Utc);
        dateTime.SetupGet(x => x.UtcNow).Returns(now);
        fileSystem.Setup(x => x.DirectoryExists(It.IsAny<string>())).Returns(true);
        fileSystem.Setup(x => x.FileExists(buildDateTimeFilePath)).Returns(true);
        fileSystem.Setup(x => x.ReadAllText(buildDateTimeFilePath)).Returns(now.ToString(PrereleaseDateTimeProvider.UniversalDateTimeFormat, CultureInfo.InvariantCulture));
        settingsFactory.Setup(x => x.LoadDefaultSettings(It.IsAny<string>())).Returns(defaultSettings);
        settingsFactory.Setup(x => x.LoadSpecificSettings(It.IsAny<string>(), It.IsAny<string>())).Returns(New.Mock<ISettings>());
        defaultSettings.Setup(x => x.GetConfigFilePaths()).Returns(Array.Empty<string>());
        var testee = new PreparePublishTask(settingsFactory, fileSystem, null, dateTime, New.Mock<INuGetVersionProvider>(), logger)
        {
            BuildInfoFilePath = buildDateTimeFilePath,
            PublishInfoFilePath = Paths.EnsurePlatformPath(@"c:\a\PublishInfo.path"),
            VersionFilePath = Paths.EnsurePlatformPath(@"c:\a\Version.path"),
            ReferencedPackageVersionFilePath = Paths.EnsurePlatformPath(@"c:\a\ReferencedPackageVersion.path"),
            AllowLocalSource = true,
            PackageId = "Package.Id",
            SolutionDir = @"Any/LocalPackageSource",
            Version = "1.0",
            VersioningMode = versioningMode.ToString(),
            Stage = "main",
            Integration = $"main => {feed.Source.Source}",
        };

        var result = testee.Execute();

        result.Should().BeTrue();
        testee.PackageVersion.Should().Be("1.0.0-u20160108-173613-ci");
        logger.Verify(x => x.LogWarning(It.Is<string>(message => message.Contains(feed.Source.Source))), Times.Once);
        logger.Verify(x => x.LogError(It.IsAny<string>()), Times.Never);
    }
}