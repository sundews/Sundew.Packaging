// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionFacadeBumpVectorTests.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AwesomeAssertions;
using global::NuGet.Configuration;
using global::NuGet.Versioning;
using Moq;
using NUnit.Framework;
using Sundew.Base;
using Sundew.Base.Time;
using Sundew.Packaging.Git;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.Logging;
using IFileSystem = Sundew.Packaging.Versioning.IO.IFileSystem;

/// <summary>
/// Runs the hand-written cases of Versioneer's release numbering through <c>spt version</c>, which numbers from the same release tags and pending markers.
/// The cases where SPP is meant to differ are in <see cref="Differences"/> with what SPP does instead, so that a new difference is found.
/// </summary>
[TestFixture]
public class VersionFacadeBumpVectorTests
{
    private const string PackageId = "Package";
    private const string ProjectFile = @"C:\repo\Package\Package.csproj";
    private const string StageFilePath = @"C:\repo\artifacts\stage.json";

    /// <summary>
    /// What SPP does instead, for each request that does not match (case#request).
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> Differences = new Dictionary<string, string>
    {
        // SPP has no out-of-order rule: only vnr stops a release from a commit that is behind another release. SPP counts above every taken version of the line, so it never takes a version twice.
        ["release-base/line-continued-by-another-history-is-out-of-order#1"] = "1.3.2",
        ["release-base/older-commit-after-a-newer-release-is-out-of-order#1"] = "1.2.2",
        ["patch-step/stale-run-is-still-out-of-order#1"] = "1.3.30",

        // Without a release in the history SPP starts at the project version, whose line has no taken version here.
        ["release-base/none-with-releases-is-out-of-order#1"] = "0.0.0",

        // SPP's bump decides the Major.Minor line, so a patch bump is the same as none, also with AutomaticLatestRevision.
        ["release-base/patch-in-four-part-moves-the-patch-line#1"] = "1.2.3.5",
    };

    private static IEnumerable<string> Ids => SharedVectors.GetIds(SharedVectors.BumpVectors).Where(x => !IsCalendar(x));

    [TestCaseSource(nameof(Ids))]
    public async Task GetVersionAsync_Then_ResultShouldMatchTheVector(string id)
    {
        var (vector, buildDateTime) = SharedVectors.Get(SharedVectors.BumpVectors, id);
        var state = vector.GetProperty("state");
        var takenVersions = SharedVectors.GetVersions(state, "known").ToList();
        var patchStep = state.TryGetProperty("patchStep", out var patchStepElement) ? patchStepElement.GetInt32() : PatchStep.Default;
        var number = 0;
        foreach (var request in vector.GetProperty("requests").EnumerateArray())
        {
            var key = $"{id}#{++number}";
            var expected = request.GetProperty("expected");
            var expectedResult = SharedVectors.GetText(expected, "version") ?? SharedVectors.GetText(expected, "error")!;

            var result = await GetResultAsync(state, request, takenVersions, patchStep, buildDateTime);

            result.Should().Be(Differences.GetValueOrDefault(key, expectedResult), key);
            if (request.GetProperty("isStable").GetBoolean() && NuGetVersion.TryParse(expectedResult, out var version))
            {
                takenVersions.Add(version);
            }
        }
    }

    [Test]
    public void TheVectors_Then_TheDifferencesShouldBelongToThem()
    {
        SharedVectors.GetFormatVersion(SharedVectors.BumpVectors).Should().Be(3);
        Ids.Should().OnlyHaveUniqueItems();
        var requests = Ids.SelectMany(id => SharedVectors.Get(SharedVectors.BumpVectors, id).Case.GetProperty("requests").EnumerateArray()
            .Select((x, index) => (Key: $"{id}#{index + 1}", Expected: x.GetProperty("expected"))))
            .ToDictionary(x => x.Key, x => SharedVectors.GetText(x.Expected, "version") ?? SharedVectors.GetText(x.Expected, "error"));
        foreach (var difference in Differences)
        {
            requests.Should().ContainKey(difference.Key).WhoseValue.Should().NotBe(difference.Value, difference.Key);
        }
    }

    private static bool IsCalendar(string id)
    {
        // SPP has no calendar schemes.
        return GetScheme(SharedVectors.Get(SharedVectors.BumpVectors, id).Case.GetProperty("state")).StartsWith("calendar:", StringComparison.Ordinal);
    }

    private static string GetScheme(JsonElement state)
    {
        return SharedVectors.GetText(state, "scheme")!;
    }

    private static async Task<string> GetResultAsync(JsonElement state, JsonElement request, IReadOnlyList<NuGetVersion> takenVersions, int patchStep, DateTime buildDateTime)
    {
        var isStable = request.GetProperty("isStable").GetBoolean();
        var bump = SharedVectors.GetText(request, "bump")!;
        var isHotfix = request.TryGetProperty("hotfix", out var hotfix) && hotfix.GetBoolean();
        var baseText = SharedVectors.GetText(request, "releaseBase");
        var baseVersion = baseText == null ? null : NuGetVersion.Parse(baseText);

        // Without a configured base, the project version must not decide anything.
        var projectVersion = SharedVectors.GetText(request, "base") ?? "0.0.0";

        // spt refuses a minor or major bump when --hotfix true asks for a hotfix. Where the vector has a preview of the new line, the hotfix is detected on a hotfix branch.
        var isDetected = isHotfix && !isStable && bump is "minor" or "major";
        var messages = new List<string>();
        var stageBuildLogger = New.Mock<IStageBuildLogger>();
        stageBuildLogger.Setup(x => x.ReportMessage(It.IsAny<string>())).Callback<string>(messages.Add);
        var fileSystem = New.Mock<IFileSystem>();
        fileSystem.Setup(x => x.FileExists(StageFilePath)).Returns(true);
        fileSystem.Setup(x => x.ReadAllText(StageFilePath)).Returns(JsonSerializer.Serialize(new
        {
            schema = 1,
            stage = isStable ? "production" : "dev",
            versionStage = isStable ? "production" : "dev",
            buildPromotion = "none",
            isStable,
            hotfixBranch = isDetected,
            feedSource = "https://feed/index.json",
            pushSource = "https://feed/index.json",
            properties = new Dictionary<string, string>(),
        }));
        var nuGetSettingsLoadCommand = New.Mock<INuGetSettingsLoadCommand>();
        nuGetSettingsLoadCommand.Setup(x => x.Load(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
            .Returns(new NuGetSettings(new PackageSource(@"C:\local-feed"), New.Mock<ISettings>(), Array.Empty<PackageSource>()));
        var projectPackageInfoProvider = New.Mock<IProjectPackageInfoProvider>();
        projectPackageInfoProvider.Setup(x => x.GetPackageInfo(ProjectFile, It.IsAny<string?>())).Returns(new ProjectPackageInfo(PackageId, projectVersion, "v.{Version}"));
        var dateTime = New.Mock<IDateTime>();
        dateTime.SetupGet(x => x.UtcNow).Returns(buildDateTime);

        // The history as the provider reads it: the taken versions above the base in its line are releases of other branches, which HEAD has diverged from.
        var unmergedReleases = takenVersions
            .Where(x => baseVersion != null && x.Major == baseVersion.Major && x.Minor == baseVersion.Minor && x > baseVersion)
            .Select(x => new UnmergedRelease(x, "commit", false))
            .ToList();
        var gitReleaseHistoryProvider = New.Mock<IGitReleaseHistoryProvider>();
        gitReleaseHistoryProvider.Setup(x => x.Get(It.IsAny<string>(), It.IsAny<ReleaseTagFormat>(), It.IsAny<string>(), It.IsAny<string?>()))
            .Returns(R.Success(new GitReleaseHistory(baseVersion, [], [], unmergedReleases, takenVersions)));

        var feed = new FeedVersionCommands([]);
        var testee = new VersionFacade(
            projectPackageInfoProvider,
            new PackageVersioner(feed, feed, New.Mock<ILogger>()),
            nuGetSettingsLoadCommand,
            dateTime,
            fileSystem,
            new PackageVersionLogger(stageBuildLogger, fileSystem),
            stageBuildLogger,
            gitReleaseHistoryProvider);
        var versionVerb = new VersionVerb(
            ProjectFile,
            StageFilePath,
            bump,
            versioningMode: GetScheme(state) == "four-part" ? VersioningMode.AutomaticLatestRevision : VersioningMode.AutomaticLatestPatch,
            outputFormats: ["{Version}"],
            patchStep: patchStep.ToString(),
            hotfix: isHotfix && !isDetected ? "true" : null);

        var exitCode = await testee.GetVersionAsync(versionVerb);

        var message = messages.Last();
        return exitCode == 0 ? message : GetError(message);
    }

    private static string GetError(string message)
    {
        return message switch
        {
            _ when message.Contains("already has a hotfix") => "HotfixRoomTaken",
            _ when message.Contains("its room is full") => "HotfixRoomFull",
            _ when message.Contains("needs a --patch-step of 10 or 100") || message.Contains("A hotfix can only be a patch") => "HotfixNotAllowed",
            _ => message,
        };
    }
}
