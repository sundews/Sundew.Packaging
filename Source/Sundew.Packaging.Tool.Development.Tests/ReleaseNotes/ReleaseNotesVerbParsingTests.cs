// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseNotesVerbParsingTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.ReleaseNotes;

using AwesomeAssertions;
using NUnit.Framework;
using Sundew.Base;
using Sundew.CommandLine;
using Sundew.Packaging.Tool.ReleaseNotes;
using Sundew.Packaging.Tool.Versioning;

[TestFixture]
public class ReleaseNotesVerbParsingTests
{
    [Test]
    public void Parse_When_AllOptionsAreUsed_Then_TheyShouldBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var releaseNotesVerb = commandLineParser.AddVerb(new ReleaseNotesVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"release-notes -pf Source\a.csproj -wd C:\repo --tag-format ""release/{Version}"" --version 18.1.0 --output release-notes.md --trailer Changelog --marker-prefix refs/pending/");

        result.IsSuccess.Should().BeTrue();
        releaseNotesVerb.ProjectFile.Should().Be(@"Source\a.csproj");
        releaseNotesVerb.Directory.Should().Be(@"C:\repo");
        releaseNotesVerb.TagFormat.Should().Be("release/{Version}");
        releaseNotesVerb.Version.Should().Be("18.1.0");
        releaseNotesVerb.OutputFilePath.Should().Be("release-notes.md");
        releaseNotesVerb.Trailer.Should().Be("Changelog");
        releaseNotesVerb.MarkerPrefix.Should().Be("refs/pending/");
    }

    [Test]
    public void Parse_When_OnlyTheDirectoryIsUsed_Then_DefaultsShouldBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var releaseNotesVerb = commandLineParser.AddVerb(new ReleaseNotesVerb(), verb => R.Success(0));

        // Sundew.CommandLine 10.0.19 does not recognize a verb without arguments, so one option is passed.
        var result = commandLineParser.Parse("rn -wd .");

        result.IsSuccess.Should().BeTrue();
        releaseNotesVerb.ProjectFile.Should().BeNull();
        releaseNotesVerb.Directory.Should().Be(".");
        releaseNotesVerb.TagFormat.Should().BeNull();
        releaseNotesVerb.Version.Should().BeNull();
        releaseNotesVerb.OutputFilePath.Should().BeNull();
        releaseNotesVerb.Trailer.Should().BeNull();
        releaseNotesVerb.MarkerPrefix.Should().BeNull();
    }

    [Test]
    public void Parse_When_VersionVerbHasATagFormatAndAMarkerPrefix_Then_TheyShouldBeSet()
    {
        var commandLineParser = new CommandLineParser<int, int>();
        var versionVerb = commandLineParser.AddVerb(new VersionVerb(), verb => R.Success(0));

        var result = commandLineParser.Parse(@"version -pf a.csproj -sf stage.json --tag-format ""v{Version}"" --marker-prefix refs/pending/");

        result.IsSuccess.Should().BeTrue();
        versionVerb.TagFormat.Should().Be("v{Version}");
        versionVerb.MarkerPrefix.Should().Be("refs/pending/");
        versionVerb.Base.Should().BeNull();
    }
}
