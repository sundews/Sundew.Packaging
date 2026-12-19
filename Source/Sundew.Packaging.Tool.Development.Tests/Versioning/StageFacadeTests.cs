// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageFacadeTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using AwesomeAssertions;
using global::NuGet.Configuration;
using Moq;
using NUnit.Framework;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Versioning.Commands;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

[TestFixture]
public class StageFacadeTests
{
    internal const string Production = @"refs/(heads/release/.+|tags/release) => https://api.nuget.org/v3/index.json|https://api.nuget.org/v3/index.json||Configuration=Release";
    internal const string Integration = @"refs/heads/(?:master|main).* => &u{DateTime}-{Stage} https://api.nuget.org/v3/index.json|https://api.nuget.org/v3/index.json||Configuration=Debug|DevFeedSource= -s https://dev.example/v3/index.json";
    internal const string Development = @"refs/heads/(?:develop.*|feature/(?<Postfix>.+)|bugfix/(?<Postfix>.+)) => DEV-KEY@https://dev.example/api/v2/package {https://dev.example/v3/index.json}|DEV-KEY@https://dev.example/symbols||Configuration=Debug|DevFeedSource= -s https://dev.example/v3/index.json";
    internal const string NoStage = "Configuration=Release";
    private const string ProductionWithHotfix = @"refs/(heads/release/.+|tags/release|heads/(?<Hotfix>hotfix/.+)) => https://api.nuget.org/v3/index.json|https://api.nuget.org/v3/index.json||Configuration=Release";
    private const string PromotionRegex = @"=>\s*release";
    private const string LocalSource = @"C:\local-feed";
    private const string WorkingDirectory = @"C:\repo";
    private const string StageFilePath = @"C:\repo\artifacts\stage.json";
    private const string OutputFilePath = @"C:\repo\output.txt";
    private readonly List<string> messages = new();
    private readonly Dictionary<string, string> writtenFiles = new();
    private readonly StringBuilder appendedText = new();
    private IFileSystem fileSystem = null!;
    private IStageBuildLogger stageBuildLogger = null!;
    private INuGetSettingsLoadCommand nuGetSettingsLoadCommand = null!;
    private StageFacade testee = null!;

    [SetUp]
    public void Setup()
    {
        this.messages.Clear();
        this.writtenFiles.Clear();
        this.appendedText.Clear();
        this.fileSystem = New.Mock<IFileSystem>();
        this.stageBuildLogger = New.Mock<IStageBuildLogger>();
        this.nuGetSettingsLoadCommand = New.Mock<INuGetSettingsLoadCommand>();
        this.nuGetSettingsLoadCommand.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new NuGetSettings(new PackageSource(LocalSource), New.Mock<ISettings>(), Array.Empty<PackageSource>()));
        this.stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(this.messages.Add);
        this.fileSystem.Setup(x => x.GetCurrentDirectory()).Returns(WorkingDirectory);
        this.fileSystem.Setup(x => x.WriteAllText(It.IsAny<string>(), It.IsAny<string>())).Callback<string, string>((path, contents) => this.writtenFiles[path] = contents);
        this.fileSystem.Setup(x => x.AppendAllText(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Encoding>())).Callback<string, string, Encoding>((path, contents, encoding) => this.appendedText.Append(contents));
        this.testee = new StageFacade(this.nuGetSettingsLoadCommand, this.fileSystem, new PackageVersionLogger(this.stageBuildLogger, this.fileSystem), this.stageBuildLogger);
    }

    [TestCase("refs/heads/main", "integration|ci|none|false||Debug|https://api.nuget.org/v3/index.json")]
    [TestCase("refs/heads/feature/login/form", "development|dev|none|false|login/form|Debug|https://dev.example/api/v2/package")]
    [TestCase("refs/heads/release/18.1", "production|prod|none|true||Release|https://api.nuget.org/v3/index.json")]
    [TestCase("refs/tags/release", "production|prod|none|true||Release|https://api.nuget.org/v3/index.json")]
    [TestCase("refs/pull/12/merge", @"none|none|none|false||Release|C:\local-feed")]
    public async Task SelectStageAsync_Then_OutputShouldDescribeTheSelectedStage(string stage, string expectedOutput)
    {
        var result = await this.testee.SelectStageAsync(CreateVerb(stage, outputFormats: ["{Stage}|{VersionStage}|{BuildPromotion}|{IsStable}|{Postfix}|{Configuration}|{PushSource}"]));

        result.Should().Be(0);
        this.messages.Should().Contain(expectedOutput);
    }

    [Test]
    public async Task SelectStageAsync_When_CommitMessageMatchesThePromotionRegex_Then_ProductionShouldBeSelectedAsPromotedAndStable()
    {
        var result = await this.testee.SelectStageAsync(CreateVerb("refs/heads/main", "Fixed something => release", PromotionRegex, outputFormats: ["{Stage}|{VersionStage}|{BuildPromotion}|{IsStable}|{Configuration}"]));

        result.Should().Be(0);
        this.messages.Should().Contain("production|prod|promoted|true|Release");
        this.messages.Should().Contain(x => x.Contains("build promoted"));
    }

    [Test]
    public async Task SelectStageAsync_Then_SelectedStageLineShouldBeReported()
    {
        await this.testee.SelectStageAsync(CreateVerb("refs/heads/feature/login/form"));

        this.messages.Should().Contain("Selected stage: development (dev), Debug");
    }

    [Test]
    public async Task SelectStageAsync_Then_NuGetSettingsShouldOnlyBeLoaded()
    {
        await this.testee.SelectStageAsync(CreateVerb("refs/heads/main"));

        this.nuGetSettingsLoadCommand.Verify(x => x.Load(WorkingDirectory, "Local-SPP", It.IsAny<string>()), Times.Once);
        this.fileSystem.Verify(x => x.CreateDirectory(It.IsAny<string>()), Times.Never);
        this.fileSystem.Verify(x => x.WriteAllText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Test]
    public async Task SelectStageAsync_When_StageFileIsSpecified_Then_StageFileShouldContainTheStageWithoutApiKeys()
    {
        var result = await this.testee.SelectStageAsync(CreateVerb("refs/heads/feature/login/form", stageFilePath: StageFilePath, outputFormats: ["{StageFile}"]));

        result.Should().Be(0);
        this.fileSystem.Verify(x => x.CreateDirectory(@"C:\repo\artifacts"), Times.Once);
        this.messages.Should().Contain(StageFilePath);
        var json = this.writtenFiles[StageFilePath];
        json.Should().NotContain("DEV-KEY");
        json.Should().NotContain("apiKey", "the stage file has no api keys");
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        root.GetProperty("schema").GetInt32().Should().Be(1);
        root.GetProperty("stage").GetString().Should().Be("development");
        root.GetProperty("versionStage").GetString().Should().Be("dev");
        root.GetProperty("buildPromotion").GetString().Should().Be("none");
        root.GetProperty("isStable").GetBoolean().Should().BeFalse();
        root.GetProperty("hotfixBranch").GetBoolean().Should().BeFalse();
        root.GetProperty("prefix").GetString().Should().Be(string.Empty);
        root.GetProperty("postfix").GetString().Should().Be("login/form");
        root.GetProperty("feedSource").GetString().Should().Be("https://dev.example/v3/index.json");
        root.GetProperty("additionalFeedSources")[0].GetString().Should().Be("https://api.nuget.org/v3/index.json");
        root.GetProperty("pushSource").GetString().Should().Be("https://dev.example/api/v2/package");
        root.GetProperty("symbolsPushSource").GetString().Should().Be("https://dev.example/symbols");
        root.GetProperty("properties").GetProperty("Configuration").GetString().Should().Be("Debug");
        root.GetProperty("properties").GetProperty("DevFeedSource").GetString().Should().Be(" -s https://dev.example/v3/index.json");
    }

    [TestCase("refs/heads/hotfix/1.3", true, "Selected stage: production (prod), Release, on hotfix branch (stage production matched Hotfix)")]
    [TestCase("refs/tags/release", false, "Selected stage: production (prod), Release")]
    [TestCase("refs/heads/release/1.3", false, "Selected stage: production (prod), Release")]
    public async Task SelectStageAsync_When_TheStageHasAHotfixGroup_Then_TheStageFileShouldSayWhetherItMatched(string stage, bool expectedHotfixBranch, string expectedMessage)
    {
        var verb = new StageVerb(
            new StageSelectionOptions(stage, ProductionWithHotfix, Integration, Development, NoStage),
            WorkingDirectory,
            StageFilePath);

        var result = await this.testee.SelectStageAsync(verb);

        result.Should().Be(0);
        this.messages.Should().Contain(expectedMessage);
        using var document = JsonDocument.Parse(this.writtenFiles[StageFilePath]);
        document.RootElement.GetProperty("hotfixBranch").GetBoolean().Should().Be(expectedHotfixBranch);
    }

    [TestCase("refs/heads/hotfix/1.3", true, "Selected stage: production (prod), Release, on hotfix branch (stage production matched Hotfix)")]
    [TestCase("refs/heads/main", false, "Selected stage: production (prod), Release")]
    public async Task SelectStageAsync_When_ABuildIsPromoted_Then_TheStageFileShouldSayWhetherTheProductionStageMatchedHotfixOnTheRef(string stage, bool expectedHotfixBranch, string expectedMessage)
    {
        var verb = new StageVerb(
            new StageSelectionOptions(stage, ProductionWithHotfix, Integration, Development, NoStage, "Fix crash => release", PromotionRegex),
            WorkingDirectory,
            StageFilePath);

        var result = await this.testee.SelectStageAsync(verb);

        result.Should().Be(0);
        this.messages.Should().Contain(expectedMessage);
        using var document = JsonDocument.Parse(this.writtenFiles[StageFilePath]);
        document.RootElement.GetProperty("buildPromotion").GetString().Should().Be("promoted");
        document.RootElement.GetProperty("hotfixBranch").GetBoolean().Should().Be(expectedHotfixBranch);
    }

    [Test]
    public async Task SelectStageAsync_When_NoStageFileIsSpecified_Then_StageFileOutputShouldBeEmpty()
    {
        await this.testee.SelectStageAsync(CreateVerb("refs/heads/main", outputFormats: ["[{StageFile}]"]));

        this.messages.Should().Contain("[]");
    }

    [TestCase("{Version}", "Version")]
    [TestCase("{FullVersion}", "FullVersion")]
    [TestCase(">|version={VersionMajor}.{VersionMinor}{NL}", "VersionMajor, VersionMinor")]
    [TestCase("{PackageId}", "PackageId")]
    [TestCase("{Metadata}", "Metadata")]
    public async Task SelectStageAsync_When_AFormatUsesAVersionName_Then_ResultShouldBeAnErrorAndNothingShouldBeWritten(string outputFormat, string expectedNames)
    {
        var result = await this.testee.SelectStageAsync(CreateVerb("refs/heads/main", stageFilePath: StageFilePath, outputFormats: ["{Stage}", outputFormat], outputFilePath: OutputFilePath));

        result.Should().Be(StageFacade.VersionNameUsedExitCode);
        this.messages.Should().Contain(x => x.Contains($"use {expectedNames},") && x.Contains("version step"));
        this.messages.Should().NotContain("integration");
        this.fileSystem.Verify(x => x.WriteAllText(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        this.appendedText.ToString().Should().BeEmpty();
    }

    [Test]
    public async Task SelectStageAsync_When_AFormatUsesAnUnknownName_Then_TheLineShouldBeDroppedAndResultShouldBeSuccess()
    {
        var result = await this.testee.SelectStageAsync(CreateVerb("refs/heads/release/1", outputFormats: [">|dev-package-source-if-set={DevFeedSource}{NL}", ">|stage={Stage}{NL}"], outputFilePath: OutputFilePath));

        result.Should().Be(0);
        this.messages.Should().Contain(x => x.Contains("DevFeedSource"));
        this.appendedText.ToString().Should().Be($"stage=production{Environment.NewLine}");
    }

    [Test]
    public async Task SelectStageAsync_When_TheStageHasAPrereleaseFormat_Then_AMessageShouldSayItBelongsToTheVersionStep()
    {
        var result = await this.testee.SelectStageAsync(CreateVerb("refs/heads/main"));

        result.Should().Be(0);
        this.messages.Should().Contain(x => x.Contains("u{DateTime}-{Stage}") && x.Contains("version step"));
    }

    [Test]
    public async Task SelectStageAsync_When_OutputIsRedirected_Then_ApiKeysAndSourcesShouldBeWrittenToTheOutputFile()
    {
        var result = await this.testee.SelectStageAsync(CreateVerb("refs/heads/feature/x", outputFormats: [">|apiKey={ApiKey}{NL}", ">|symbolsApiKey={SymbolsApiKey}{NL}", ">|feedSource={FeedSource}{NL}", ">|wd={WorkingDirectory}"], outputFilePath: OutputFilePath));

        result.Should().Be(0);
        this.appendedText.ToString().Should().Be(
            $"apiKey=DEV-KEY{Environment.NewLine}symbolsApiKey=DEV-KEY{Environment.NewLine}feedSource=https://dev.example/v3/index.json{Environment.NewLine}wd={WorkingDirectory}");
    }

    internal static StageVerb CreateVerb(
        string stage,
        string? buildPromotionInput = null,
        string? buildPromotionRegex = null,
        string? stageFilePath = null,
        List<string>? outputFormats = null,
        string? outputFilePath = null)
    {
        return new StageVerb(
            new StageSelectionOptions(stage, Production, Integration, Development, NoStage, buildPromotionInput, buildPromotionRegex),
            WorkingDirectory,
            stageFilePath,
            outputFormats,
            outputFilePath);
    }
}
