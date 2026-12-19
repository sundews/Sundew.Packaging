// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PatchStepTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using AwesomeAssertions;
using global::NuGet.Versioning;
using NUnit.Framework;
using Sundew.Packaging.Versioning;

[TestFixture]
public class PatchStepTests
{
    [TestCase(null, 1)]
    [TestCase("", 1)]
    [TestCase(" ", 1)]
    [TestCase("1", 1)]
    [TestCase("10", 10)]
    [TestCase(" 100 ", 100)]
    public void TryParse_When_StepIsValid_Then_ResultShouldBeTheStep(string? patchStepText, int expectedPatchStep)
    {
        var result = PatchStep.TryParse(patchStepText, out var patchStep);

        result.Should().BeTrue();
        patchStep.Should().Be(expectedPatchStep);
    }

    [TestCase("0")]
    [TestCase("2")]
    [TestCase("5")]
    [TestCase("1000")]
    [TestCase("-10")]
    [TestCase("ten")]
    [TestCase("1.0")]
    public void TryParse_When_StepIsInvalid_Then_ResultShouldBeFalse(string patchStepText)
    {
        var result = PatchStep.TryParse(patchStepText, out _);

        result.Should().BeFalse();
    }

    [TestCase(0, 1, 1)]
    [TestCase(10, 1, 11)]
    [TestCase(0, 10, 10)]
    [TestCase(10, 10, 20)]
    [TestCase(11, 10, 20)]
    [TestCase(19, 10, 20)]
    [TestCase(0, 100, 100)]
    [TestCase(150, 100, 200)]
    public void GetBoundary_Then_ResultShouldBeTheNextMultipleOfTheStep(int patch, int patchStep, int expectedBoundary)
    {
        PatchStep.GetBoundary(patch, patchStep).Should().Be(expectedBoundary);
    }

    [TestCase("1.3.11", "1.3.10", 10, true)]
    [TestCase("1.3.19", "1.3.10", 10, true)]
    [TestCase("1.3.20", "1.3.10", 10, false)]
    [TestCase("1.3.10", "1.3.10", 10, false)]
    [TestCase("1.4.11", "1.3.10", 10, false)]
    [TestCase("1.3.12", "1.3.11", 10, true)]
    [TestCase("1.3.11", "1.3.10", 1, false)]
    public void IsInRoom_Then_ResultShouldBeExpected(string version, string baseVersion, int patchStep, bool expectedResult)
    {
        PatchStep.IsInRoom(NuGetVersion.Parse(version), NuGetVersion.Parse(baseVersion), patchStep).Should().Be(expectedResult);
    }
}
