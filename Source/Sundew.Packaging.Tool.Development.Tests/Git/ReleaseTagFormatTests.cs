// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseTagFormatTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Git;

using AwesomeAssertions;
using global::NuGet.Versioning;
using NUnit.Framework;
using Sundew.Packaging.Git;

[TestFixture]
public class ReleaseTagFormatTests
{
    [TestCase("v.{Version}", "v.", "", "v.*")]
    [TestCase("{Version}", "", "", "*")]
    [TestCase("release/{Version}-final", "release/", "-final", "release/*-final")]
    [TestCase(" v{Version} ", "v", "", "v*")]
    public void Create_When_FormatIsValid_Then_PrefixSuffixAndGlobShouldBeExpected(string format, string expectedPrefix, string expectedSuffix, string expectedGlob)
    {
        var result = ReleaseTagFormat.Create(format);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Prefix.Should().Be(expectedPrefix);
        result.Value.Suffix.Should().Be(expectedSuffix);
        result.Value.Glob.Should().Be(expectedGlob);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    [TestCase("v.1.0")]
    [TestCase("{Version}-{Version}")]
    [TestCase("v*{Version}")]
    [TestCase("v {Version}")]
    [TestCase("v?{Version}")]
    [TestCase("v[{Version}")]
    public void Create_When_FormatIsInvalid_Then_ResultShouldBeAnError(string? format)
    {
        var result = ReleaseTagFormat.Create(format);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().NotBeNullOrEmpty();
    }

    [TestCase("v.{Version}", "v.18.0.5", "18.0.5")]
    [TestCase("v.{Version}", "v.18.0.5.2", "18.0.5.2")]
    [TestCase("v.{Version}", "v.19.0.0-beta1", "19.0.0-beta1")]
    [TestCase("release/{Version}-final", "release/1.2.3-final", "1.2.3")]
    [TestCase("{Version}", "1.0", "1.0.0")]
    public void TryParseVersion_When_TagMatches_Then_VersionShouldBeParsed(string format, string tagName, string expectedVersion)
    {
        var testee = ReleaseTagFormat.Create(format).Value!;

        var result = testee.TryParseVersion(tagName, out var version);

        result.Should().BeTrue();
        version.Should().Be(NuGetVersion.Parse(expectedVersion));
    }

    [TestCase("v.{Version}", "v18.0.5")]
    [TestCase("v.{Version}", "v.")]
    [TestCase("v.{Version}", "v.next")]
    [TestCase("v.{Version}", "x.v.1.0.0")]
    [TestCase("release/{Version}-final", "release/1.2.3")]
    public void TryParseVersion_When_TagDoesNotMatch_Then_ResultShouldBeFalse(string format, string tagName)
    {
        var testee = ReleaseTagFormat.Create(format).Value!;

        var result = testee.TryParseVersion(tagName, out var version);

        result.Should().BeFalse();
        version.Should().BeNull();
    }

    [Test]
    public void GetTagName_Then_ResultShouldBeFormattedWithTheNormalizedVersion()
    {
        var testee = ReleaseTagFormat.Create("v.{Version}").Value!;

        var result = testee.GetTagName(NuGetVersion.Parse("18.1"));

        result.Should().Be("v.18.1.0");
    }
}
