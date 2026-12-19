// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PackageVersionLoggerTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.Text;
using AwesomeAssertions;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Tool.Versioning;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

/// <summary>
/// Guards the output of stage-build, which goes through the nine-argument <see cref="PackageVersionLogger.Log(IReadOnlyList{string}?, string, PublishInfo, string, string, NuGetVersion?, IReadOnlyDictionary{string, string}?, string?, string?)"/>.
/// </summary>
[TestFixture]
public class PackageVersionLoggerTests
{
    private const string PackageId = "Package";
    private const string WorkingDirectory = @"C:\repo\Source\Package";
    private const string FullVersion = "18.0.4-u20261214-102030-dev+abc";
    private readonly List<string> messages = new();
    private readonly List<(string Path, string Contents, Encoding Encoding)> appendedFiles = new();
    private IFileSystem fileSystem = null!;
    private PackageVersionLogger testee = null!;

    [SetUp]
    public void Setup()
    {
        this.messages.Clear();
        this.appendedFiles.Clear();
        this.fileSystem = New.Mock<IFileSystem>();
        var stageBuildLogger = New.Mock<IStageBuildLogger>();
        stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        this.fileSystem.Setup(x => x.AppendAllText(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Encoding>())).Callback<string, string, Encoding>((path, contents, encoding) => this.appendedFiles.Add((path, contents, encoding)));
        this.testee = new PackageVersionLogger(stageBuildLogger, this.fileSystem);
    }

    [Test]
    public void Log_Then_AllStandardNamesShouldBeFormatted()
    {
        this.Log(["{PackageId}|{Version}|{FullVersion}|{Stage}|{VersionStage}|{BuildPromotion}|{PushSource}|{ApiKey}|{FeedSource}|{SymbolsPushSource}|{SymbolsApiKey}|{Metadata}|{WorkingDirectory}|{Parameter}|{VersionMajor}.{VersionMinor}.{VersionPatch}.{VersionRevision}|{VersionRelease}|{DQ}"]);

        this.messages.Should().Equal(@"Package|18.0.4-u20261214-102030-dev|18.0.4-u20261214-102030-dev+abc|development|dev|promoted|https://push|KEY|https://feed|https://symbols|SYMBOLS-KEY|abc|C:\repo\Source\Package|param|18.0.4.0|u20261214-102030-dev|""");
    }

    [Test]
    public void Log_Then_PropertiesShouldBeAvailableAfterTheStandardNames()
    {
        this.Log(["{Configuration}{DevFeedSource}"], new Dictionary<string, string> { { "Configuration", "Debug" }, { "DevFeedSource", " -s https://dev" } });

        this.messages.Should().Equal("Debug -s https://dev");
    }

    [Test]
    public void Log_When_FormatHasAnUnknownName_Then_UnknownNameShouldBeReported()
    {
        this.Log(["{DevFeedSource}", "{Stage}"]);

        this.messages.Should().Equal("The following name(s) where not found: DevFeedSource", "development");
    }

    [Test]
    public void Log_When_VersionIsNull_Then_NullIndicesShouldBeReported()
    {
        this.Log(["{VersionMajor}"], hasVersion: false);

        this.messages.Should().Equal("The following indices contained null values: VersionMajor(14)");
    }

    [Test]
    public void Log_When_FormatIsRedirectedToAFile_Then_TheFileShouldBeAppended()
    {
        this.Log([@">C:\out.txt|version={Version}{NL}", ">|stage={Stage}{NL}"], outputFilePath: @"C:\github_output.txt", fileEncoding: "unicode");

        this.messages.Should().BeEmpty();
        this.appendedFiles.Should().HaveCount(2);
        this.appendedFiles[0].Path.Should().Be(@"C:\out.txt");
        this.appendedFiles[0].Contents.Should().Be($"version=18.0.4-u20261214-102030-dev{Environment.NewLine}");
        this.appendedFiles[1].Path.Should().Be(@"C:\github_output.txt");
        this.appendedFiles[1].Contents.Should().Be($"stage=development{Environment.NewLine}");
        this.appendedFiles[1].Encoding.Should().Be(Encoding.Unicode);
    }

    [Test]
    public void Log_When_RedirectedFormatIsInvalid_Then_ItShouldBeReportedInsteadOfWritten()
    {
        this.Log([">|{DevFeedSource}"], outputFilePath: @"C:\github_output.txt");

        this.appendedFiles.Should().BeEmpty();
        this.messages.Should().Equal("The following name(s) where not found: DevFeedSource");
    }

    [Test]
    public void Log_When_RedirectionHasNoFilePathAndNoOutputFile_Then_RemainingFormatsShouldNotBeLogged()
    {
        this.Log([">|{Stage}", "{Version}"]);

        this.appendedFiles.Should().BeEmpty();
        this.messages.Should().Equal("The log format >|{Stage} did not specify a file path and no fallback path was specified.");
    }

    [Test]
    public void Log_When_LogFormatsIsNull_Then_NothingShouldBeLogged()
    {
        this.Log(null);

        this.messages.Should().BeEmpty();
        this.appendedFiles.Should().BeEmpty();
    }

    private void Log(
        List<string>? logFormats,
        IReadOnlyDictionary<string, string>? properties = null,
        string? outputFilePath = null,
        string? fileEncoding = null,
        bool hasVersion = true)
    {
        var version = NuGetVersion.Parse(FullVersion);
        var publishInfo = new PublishInfo("development", "dev", BuildPromotion.Promoted, "https://feed", "https://push", "KEY", "https://symbols", "SYMBOLS-KEY", true, version.ToNormalizedString(), version.ToFullString(), version.Metadata);
        this.testee.Log(logFormats, PackageId, publishInfo, WorkingDirectory, "param", hasVersion ? version : null, properties, outputFilePath, fileEncoding);
    }
}
