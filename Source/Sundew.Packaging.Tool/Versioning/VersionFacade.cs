// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionFacade.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using System;
using System.IO;
using System.Threading.Tasks;
using global::NuGet.Versioning;
using Sundew.Base.Text;
using Sundew.Base.Time;
using Sundew.Packaging.Git;
using Sundew.Packaging.Source;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.IO;

/// <summary>
/// Facade for computing the version of a build from a stage file.
/// </summary>
public class VersionFacade
{
    /// <summary>
    /// The exit code when no version could be computed.
    /// </summary>
    public const int ErrorExitCode = -1;

    private const string Configuration = "Configuration";
    private readonly IProjectPackageInfoProvider projectPackageInfoProvider;
    private readonly IPackageVersioner packageVersioner;
    private readonly INuGetSettingsLoadCommand nuGetSettingsLoadCommand;
    private readonly IDateTime dateTime;
    private readonly IFileSystem fileSystem;
    private readonly PackageVersionLogger packageVersionLogger;
    private readonly IStageBuildLogger stageBuildLogger;
    private readonly LatestVersionSourcesCommand latestVersionSourcesCommand;
    private readonly IGitReleaseHistoryProvider gitReleaseHistoryProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="VersionFacade"/> class.
    /// </summary>
    /// <param name="projectPackageInfoProvider">The project package information provider.</param>
    /// <param name="packageVersioner">The package versioner.</param>
    /// <param name="nuGetSettingsLoadCommand">The command that loads the NuGet settings without writing anything.</param>
    /// <param name="dateTime">The date time.</param>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="packageVersionLogger">The package version logger.</param>
    /// <param name="stageBuildLogger">The stage build logger.</param>
    /// <param name="gitReleaseHistoryProvider">The git release history provider, which finds the base and the taken versions in the release tags and the pending markers.</param>
    public VersionFacade(
        IProjectPackageInfoProvider projectPackageInfoProvider,
        IPackageVersioner packageVersioner,
        INuGetSettingsLoadCommand nuGetSettingsLoadCommand,
        IDateTime dateTime,
        IFileSystem fileSystem,
        PackageVersionLogger packageVersionLogger,
        IStageBuildLogger stageBuildLogger,
        IGitReleaseHistoryProvider? gitReleaseHistoryProvider = null)
    {
        this.projectPackageInfoProvider = projectPackageInfoProvider;
        this.packageVersioner = packageVersioner;
        this.nuGetSettingsLoadCommand = nuGetSettingsLoadCommand;
        this.dateTime = dateTime;
        this.fileSystem = fileSystem;
        this.packageVersionLogger = packageVersionLogger;
        this.stageBuildLogger = stageBuildLogger;
        this.latestVersionSourcesCommand = new LatestVersionSourcesCommand(this.fileSystem);
        this.gitReleaseHistoryProvider = gitReleaseHistoryProvider ?? new GitReleaseHistoryProvider(new GitCommandRunner());
    }

    /// <summary>
    /// Computes the version and logs the output formats.
    /// </summary>
    /// <param name="versionVerb">The version verb.</param>
    /// <returns>The exit code.</returns>
    public Task<int> GetVersionAsync(VersionVerb versionVerb)
    {
        try
        {
            var stageFilePath = Path.GetFullPath(versionVerb.StageFilePath);
            if (!StageFile.TryRead(this.fileSystem, stageFilePath, out var stageFileContent, out var error))
            {
                return this.Fail(error);
            }

            if (!VersionLine.TryParseBump(versionVerb.Bump, out var bump))
            {
                return this.Fail($"Unknown bump: {versionVerb.Bump}. Use none, patch, minor or major.");
            }

            NuGetVersion? baseVersion = null;
            if (!string.IsNullOrWhiteSpace(versionVerb.Base) && !NuGetVersion.TryParse(versionVerb.Base!.Trim(), out baseVersion))
            {
                return this.Fail($"Could not parse the base version: {versionVerb.Base}");
            }

            string? configuration = versionVerb.Configuration;
            if (configuration.IsNullOrEmpty() && stageFileContent.Properties != null && stageFileContent.Properties.TryGetValue(Configuration, out var stageConfiguration))
            {
                configuration = stageConfiguration;
            }

            var packageInfo = this.projectPackageInfoProvider.GetPackageInfo(versionVerb.ProjectFile, configuration.IsNullOrEmpty() ? null : configuration);
            if (!NuGetVersion.TryParse(packageInfo.PackageVersion, out var projectVersion))
            {
                return this.Fail($"Could not parse package version: {packageInfo.PackageVersion}");
            }

            var patchStepText = versionVerb.PatchStep.IsNullOrEmpty() ? packageInfo.PatchStep : versionVerb.PatchStep;
            if (!PatchStep.TryParse(patchStepText, out var patchStep))
            {
                return this.Fail($"The patch step must be {PatchStep.ValidStepsText}: {patchStepText}");
            }

            var hotfixText = versionVerb.Hotfix.IsNullOrEmpty() ? packageInfo.Hotfix : versionVerb.Hotfix;
            if (!Hotfix.TryParse(hotfixText, out var hotfixMode))
            {
                return this.Fail($"The hotfix must be empty (as the stage says: detected on a hotfix branch), auto (detected), true or false: {hotfixText}");
            }

            var hotfixSettingsError = Hotfix.GetSettingsError(hotfixMode, patchStep, "--hotfix", "--patch-step");
            if (hotfixSettingsError != null)
            {
                return this.Fail(hotfixSettingsError);
            }

            var markerPrefixText = versionVerb.MarkerPrefix.IsNullOrEmpty() ? packageInfo.ReleaseMarkerPrefix : versionVerb.MarkerPrefix;
            if (!ReleaseTagFormat.TryParseMarkerPrefix(markerPrefixText, out var markerPrefix))
            {
                return this.Fail($"The marker prefix must be {ReleaseTagFormat.ValidMarkerPrefixText}: {markerPrefixText}");
            }

            string? baseSource = null;
            GitReleaseHistory? releaseHistory = null;
            var tagFormatText = versionVerb.TagFormat.IsNullOrEmpty() ? packageInfo.ReleaseTagFormat : versionVerb.TagFormat;
            if (baseVersion == null && !tagFormatText.IsNullOrEmpty())
            {
                if (!ReleaseTagFormat.Create(tagFormatText, markerPrefix).TryGet(out var releaseTagFormat, out var formatError))
                {
                    return this.Fail(formatError);
                }

                var result = this.gitReleaseHistoryProvider.Get(Path.GetDirectoryName(Path.GetFullPath(versionVerb.ProjectFile))!, releaseTagFormat, GitReleaseHistoryReader.DefaultTrailer, null);
                if (!result.TryGet(out var gitReleaseHistory, out var gitError))
                {
                    this.stageBuildLogger.ReportMessage($"No base from the release tags ({releaseTagFormat.Glob}) and the pending markers ({releaseTagFormat.MarkerGlob}): {gitError}");
                }
                else
                {
                    // Without a base, the versions of the tags and markers on other histories are still taken.
                    releaseHistory = gitReleaseHistory;
                    baseVersion = gitReleaseHistory.BaseVersion;
                    if (baseVersion == null)
                    {
                        this.stageBuildLogger.ReportMessage($"No stable release tag matching {releaseTagFormat.Glob} or pending marker matching {releaseTagFormat.MarkerGlob} is merged into HEAD.");
                    }
                    else
                    {
                        baseSource = gitReleaseHistory.IsReserved(baseVersion) ? $"marker {releaseTagFormat.GetMarkerRef(baseVersion)}" : $"tag {releaseTagFormat.GetTagName(baseVersion)}";
                    }
                }
            }

            var selectedStage = StageFile.ToSelectedStage(stageFileContent, versionVerb.PrereleaseFormat, versionVerb.PrereleasePrefix, versionVerb.PrereleasePostfix);
            if (!selectedStage.IsGetVersionEnabled)
            {
                return this.Fail($"The {selectedStage.StageName} stage has a disabled feed or push source (-), so no version is computed for it.");
            }

            var isHotfix = false;
            if (versionVerb.ForceVersion.IsNullOrEmpty())
            {
                var hotfixModeDescription = Hotfix.GetModeDescription(hotfixMode, selectedStage.IsHotfixBranch, selectedStage.StageName, patchStep, "--hotfix");
                if (hotfixModeDescription != null)
                {
                    this.stageBuildLogger.ReportMessage(hotfixModeDescription);
                }

                var hotfixResult = Hotfix.Decide(hotfixMode, selectedStage.IsHotfixBranch, patchStep, versionVerb.VersioningMode, versionVerb.VersionFormat, projectVersion, baseVersion, bump, selectedStage.IsStableRelease, releaseHistory, "--hotfix", "--patch-step");
                if (!hotfixResult.TryGet(out isHotfix, out var hotfixError))
                {
                    return this.Fail(hotfixError);
                }
            }

            if (isHotfix && baseVersion != null)
            {
                this.stageBuildLogger.ReportMessage(Hotfix.GetDescription(baseVersion, patchStep, releaseHistory));
            }

            var workingDirectory = Path.GetFullPath(WorkingDirectorySelector.GetWorkingDirectory(versionVerb.WorkingDirectory ?? Path.GetDirectoryName(Path.GetFullPath(versionVerb.ProjectFile)), this.fileSystem));
            var nuGetSettings = this.nuGetSettingsLoadCommand.Load(workingDirectory, PackageSources.DefaultLocalSourceName, PackageSources.DefaultLocalSource);
            var lineVersion = VersionLine.GetVersion(projectVersion, baseVersion, bump, versionVerb.VersioningMode, patchStep, isHotfix);
            var latestVersionSources = this.latestVersionSourcesCommand.GetLatestVersionSources(null, selectedStage, nuGetSettings, false, false);
            var version = this.packageVersioner.GetVersion(
                packageInfo.PackageId,
                lineVersion,
                versionVerb.VersionFormat,
                versionVerb.ForceVersion,
                versionVerb.VersioningMode,
                selectedStage,
                latestVersionSources,
                this.dateTime.UtcNow,
                versionVerb.Metadata,
                null,
                string.Empty,
                baseVersion,
                patchStep,
                isHotfix,
                releaseHistory?.TakenVersions,
                releaseHistory?.ReservedVersions);

            var publishInfo = new PublishInfo(
                selectedStage.StageName,
                selectedStage.VersionStageName,
                selectedStage.BuildPromotion,
                selectedStage.FeedSource,
                selectedStage.PushSource,
                selectedStage.ApiKey,
                selectedStage.SymbolsPushSource,
                selectedStage.SymbolsApiKey,
                selectedStage.IsPublishEnabled,
                version.ToNormalizedString(),
                version.ToFullString(),
                version.Metadata ?? versionVerb.Metadata);

            var bumpText = bump.ToString().ToLowerInvariant();
            var baseText = baseVersion?.ToNormalizedString() ?? string.Empty;
            var hotfixOutput = isHotfix ? "true" : "false";
            this.stageBuildLogger.ReportMessage($"Version: {version.ToFullString()} ({selectedStage.StageName}, bump: {bumpText}, base: {(baseText.IsNullOrEmpty() ? "none" : baseText)}{(baseSource == null ? string.Empty : $" from {baseSource}")}{(isHotfix ? ", hotfix" : string.Empty)})");
            this.packageVersionLogger.Log(
                versionVerb.OutputFormats,
                packageInfo.PackageId,
                publishInfo,
                workingDirectory,
                string.Empty,
                version,
                [("Bump", bumpText), ("Base", baseText), ("Hotfix", hotfixOutput)],
                selectedStage.Properties,
                versionVerb.OutputFilePath,
                versionVerb.FileEncoding);
            return Task.FromResult(0);
        }
        catch (VersioningException e)
        {
            return this.Fail(e.Message);
        }
        catch (Exception e)
        {
            this.stageBuildLogger.Exception(e);
            return Task.FromResult(ErrorExitCode);
        }
    }

    private Task<int> Fail(string message)
    {
        this.stageBuildLogger.ReportMessage(message);
        return Task.FromResult(ErrorExitCode);
    }
}
