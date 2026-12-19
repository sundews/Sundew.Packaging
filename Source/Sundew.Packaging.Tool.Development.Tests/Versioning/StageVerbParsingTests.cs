// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageVerbParsingTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using AwesomeAssertions;
using NUnit.Framework;
using Sundew.Base;
using Sundew.CommandLine;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Versioning;

[TestFixture]
public class StageVerbParsingTests
{
    [Test]
    public void Parse_When_StageVerbIsUsed_Then_StageOptionsShouldBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var stageVerb = commandLineParser.AddVerb(new StageVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"stage -s refs/heads/main -i ""refs/heads/main => https://ci"" -n ""Configuration=Release"" -bpi ""< msg.txt"" -bpr ""=>\s*release"" -wd C:\repo --stage-file artifacts/stage.json -o ""{Stage}"" "">|stage={Stage}"" -of out.txt -fe utf8");

        result.IsSuccess.Should().BeTrue();
        stageVerb.StageSelection.Stage.Should().Be("refs/heads/main");
        stageVerb.StageSelection.Integration.Should().Be("refs/heads/main => https://ci");
        stageVerb.StageSelection.NoStageProperties.Should().Be("Configuration=Release");
        stageVerb.StageSelection.BuildPromotionInput.Should().Be("< msg.txt");
        stageVerb.StageSelection.BuildPromotionRegex.Should().Be(@"=>\s*release");
        stageVerb.WorkingDirectory.Should().Be(@"C:\repo");
        stageVerb.StageFilePath.Should().Be("artifacts/stage.json");
        stageVerb.OutputFormats.Should().Equal("{Stage}", ">|stage={Stage}");
        stageVerb.OutputFilePath.Should().Be("out.txt");
        stageVerb.FileEncoding.Should().Be("utf8");
    }

    [TestCase(@"stage -s refs/heads/main")]
    [TestCase(@"stage -s refs/heads/main -i ""x => https://ci"" --project-file a.csproj")]
    [TestCase(@"stage -s refs/heads/main -i ""x => https://ci"" --prerelease-format u{DateTime}")]
    [TestCase(@"stage -s refs/heads/main -i ""x => https://ci"" --metadata abc")]
    public void Parse_When_StageVerbHasNoStageSelectionOrAVersionOption_Then_ResultShouldBeAnError(string commandLine)
    {
        var commandLineParser = new CommandLineParser<int, int>();
        commandLineParser.AddVerb(new StageVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(commandLine);

        result.IsSuccess.Should().BeFalse();
    }

    [Test]
    public void Parse_When_VersionVerbIsUsed_Then_VersionOptionsShouldBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var versionVerb = commandLineParser.AddVerb(new VersionVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"version -pf a.csproj -sf stage.json -b Minor --base 18.0.3 --prerelease-format ""u{DateTime}-{Stage}"" -pp pre -ps post -m abc -vm AutomaticLatestRevision -vf ""{Major}.{Minor}"" -fv 1.2.3 -c Release -wd C:\repo -o ""{Version}"" -of out.txt");

        result.IsSuccess.Should().BeTrue();
        versionVerb.ProjectFile.Should().Be("a.csproj");
        versionVerb.StageFilePath.Should().Be("stage.json");
        versionVerb.Bump.Should().Be("Minor");
        versionVerb.Base.Should().Be("18.0.3");
        versionVerb.PrereleaseFormat.Should().Be("u{DateTime}-{Stage}");
        versionVerb.PrereleasePrefix.Should().Be("pre");
        versionVerb.PrereleasePostfix.Should().Be("post");
        versionVerb.Metadata.Should().Be("abc");
        versionVerb.VersioningMode.Should().Be(VersioningMode.AutomaticLatestRevision);
        versionVerb.VersionFormat.Should().Be("{Major}.{Minor}");
        versionVerb.ForceVersion.Should().Be("1.2.3");
        versionVerb.Configuration.Should().Be("Release");
        versionVerb.WorkingDirectory.Should().Be(@"C:\repo");
        versionVerb.OutputFormats.Should().Equal("{Version}");
        versionVerb.OutputFilePath.Should().Be("out.txt");
    }

    [Test]
    public void Parse_When_VersionVerbHasNoStageFile_Then_ResultShouldBeAnError()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        commandLineParser.AddVerb(new VersionVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"version -pf a.csproj");

        result.IsSuccess.Should().BeFalse();
    }

    [Test]
    public void Parse_When_StageBuildVerbIsUsed_Then_SharedOptionsShouldStillBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var stageBuildVerb = commandLineParser.AddVerb(new StageBuildVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"stage-build -pf Source\a.csproj -s refs/heads/main -p ""release => https://prod"" -i ""main => https://ci"" -d ""feature => https://dev"" -n ""Configuration=Release"" -bpi msg -bpr ""=>\s*release"" --prerelease-format ""u{DateTime}"" -o ""{Version}"" -of out.txt -fe utf8");

        result.IsSuccess.Should().BeTrue();
        stageBuildVerb.ProjectFile.Should().Be(@"Source\a.csproj");
        stageBuildVerb.WorkingDirectory.Should().Be("Source");
        stageBuildVerb.Stage.Should().Be("refs/heads/main");
        stageBuildVerb.Production.Should().Be("release => https://prod");
        stageBuildVerb.Integration.Should().Be("main => https://ci");
        stageBuildVerb.Development.Should().Be("feature => https://dev");
        stageBuildVerb.NoStageProperties.Should().Be("Configuration=Release");
        stageBuildVerb.BuildPromotionInput.Should().Be("msg");
        stageBuildVerb.BuildPromotionRegex.Should().Be(@"=>\s*release");
        stageBuildVerb.PrereleaseFormat.Should().Be("u{DateTime}");
        stageBuildVerb.OutputFormats.Should().Equal("{Version}");
        stageBuildVerb.OutputFilePath.Should().Be("out.txt");
        stageBuildVerb.FileEncoding.Should().Be("utf8");
    }

    [TestCase(@"version -pf a.csproj -sf stage.json --patch-step 10 --hotfix true", "10", "true")]
    [TestCase(@"version -pf a.csproj -sf stage.json --patch-step 100 --hotfix false", "100", "false")]
    [TestCase(@"version -pf a.csproj -sf stage.json --patch-step """" --hotfix """"", "", "")]
    [TestCase(@"version -pf a.csproj -sf stage.json", null, null)]
    public void Parse_When_VersionVerbHasPatchStepAndHotfix_Then_TheyShouldBeSetAsGiven(string commandLine, string? expectedPatchStep, string? expectedHotfix)
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var versionVerb = commandLineParser.AddVerb(new VersionVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(commandLine);

        result.IsSuccess.Should().BeTrue();
        versionVerb.PatchStep.Should().Be(expectedPatchStep);
        versionVerb.Hotfix.Should().Be(expectedHotfix);
    }

    [Test]
    public void Parse_When_StageBuildVerbHasPatchStep_Then_ItShouldBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var stageBuildVerb = commandLineParser.AddVerb(new StageBuildVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"stage-build -pf a.csproj -s refs/heads/main -p ""main => https://prod"" --patch-step 10");

        result.IsSuccess.Should().BeTrue();
        stageBuildVerb.PatchStep.Should().Be("10");
    }
}
