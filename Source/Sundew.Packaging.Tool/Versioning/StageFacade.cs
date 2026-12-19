// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageFacade.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sundew.Base.Text;
using Sundew.Packaging.Source;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.IO;

/// <summary>
/// Facade for selecting the stage of a build without computing a version.
/// </summary>
public class StageFacade
{
    /// <summary>
    /// The exit code when an output format uses a name that needs a version.
    /// </summary>
    public const int VersionNameUsedExitCode = -2;

    /// <summary>
    /// The exit code when the stage could not be selected.
    /// </summary>
    public const int ErrorExitCode = -1;

    internal const string LocalStageName = "none";
    private const string Configuration = "Configuration";
    private static readonly string[] VersionNames = ["PackageId", "Version", "FullVersion", "Metadata", "VersionMajor", "VersionMinor", "VersionPatch", "VersionRevision", "VersionRelease"];
    private static readonly string[] StageNames = ["Stage", "VersionStage", "BuildPromotion", "FeedSource", "PushSource", "ApiKey", "SymbolsPushSource", "SymbolsApiKey", "WorkingDirectory", "DQ", "NL", "IsStable", "Prefix", "Postfix", "StageFile"];
    private readonly INuGetSettingsLoadCommand nuGetSettingsLoadCommand;
    private readonly IFileSystem fileSystem;
    private readonly PackageVersionLogger packageVersionLogger;
    private readonly IStageBuildLogger stageBuildLogger;

    /// <summary>
    /// Initializes a new instance of the <see cref="StageFacade"/> class.
    /// </summary>
    /// <param name="nuGetSettingsLoadCommand">The command that loads the NuGet settings without writing anything.</param>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="packageVersionLogger">The package version logger.</param>
    /// <param name="stageBuildLogger">The stage build logger.</param>
    public StageFacade(
        INuGetSettingsLoadCommand nuGetSettingsLoadCommand,
        IFileSystem fileSystem,
        PackageVersionLogger packageVersionLogger,
        IStageBuildLogger stageBuildLogger)
    {
        this.nuGetSettingsLoadCommand = nuGetSettingsLoadCommand;
        this.fileSystem = fileSystem;
        this.packageVersionLogger = packageVersionLogger;
        this.stageBuildLogger = stageBuildLogger;
    }

    /// <summary>
    /// Selects the stage, writes the stage file if requested and logs the output formats.
    /// </summary>
    /// <param name="stageVerb">The stage verb.</param>
    /// <returns>The exit code.</returns>
    public Task<int> SelectStageAsync(StageVerb stageVerb)
    {
        try
        {
            var stageSelection = stageVerb.StageSelection;
            var workingDirectory = Path.GetFullPath(WorkingDirectorySelector.GetWorkingDirectory(stageVerb.WorkingDirectory ?? this.fileSystem.GetCurrentDirectory(), this.fileSystem));
            var nuGetSettings = this.nuGetSettingsLoadCommand.Load(workingDirectory, PackageSources.DefaultLocalSourceName, PackageSources.DefaultLocalSource);
            var buildPromotionInput = BuildPromotionInput.GetInput(stageSelection.BuildPromotionInput, this.fileSystem);

            var selectedStage = StageSelector.Select(
                stageSelection.Stage,
                stageSelection.Production,
                stageSelection.Integration,
                stageSelection.Development,
                nuGetSettings.LocalPackageSource.Source,
                null,
                null,
                null,
                LocalStageName,
                null,
                null,
                nuGetSettings.DefaultSettings,
                false,
                true,
                stageSelection.NoStageProperties,
                buildPromotionInput,
                stageSelection.BuildPromotionRegex);

            if (!stageSelection.BuildPromotionInput.IsNullOrEmpty() && !stageSelection.BuildPromotionRegex.IsNullOrEmpty())
            {
                this.stageBuildLogger.ReportMessage(@$"Matching ""{(buildPromotionInput.IsNullOrEmpty() ? "<none>" : buildPromotionInput)}"" to ""{stageSelection.BuildPromotionRegex}"" with result: {(selectedStage.BuildPromotion == BuildPromotion.Promoted ? "build promoted" : "no promotion")}");
            }

            if (!selectedStage.PrereleaseFormat.IsNullOrEmpty())
            {
                this.stageBuildLogger.ReportMessage($"The prerelease format {selectedStage.PrereleaseFormat} of the {selectedStage.StageName} stage is not used: prerelease formats belong to the version step (--prerelease-format of spt version or vnr next).");
            }

            var stageFilePath = stageVerb.StageFilePath.IsNullOrEmpty() ? string.Empty : Path.GetFullPath(stageVerb.StageFilePath);
            var properties = selectedStage.Properties ?? new Dictionary<string, string>();
            var (names, values) = GetNamesAndValues(selectedStage, workingDirectory, stageFilePath, properties);
            var usedVersionNames = PackageVersionLogger.GetUsedNames(stageVerb.OutputFormats, names, VersionNames.Where(x => !properties.ContainsKey(x)).ToArray());
            if (usedVersionNames.Count > 0)
            {
                this.stageBuildLogger.ReportMessage($"The output formats use {string.Join(", ", usedVersionNames)}, which spt stage does not provide because it computes no version. Use these names in the output formats of the version step (spt version or vnr next).");
                return Task.FromResult(VersionNameUsedExitCode);
            }

            if (!stageFilePath.IsNullOrEmpty())
            {
                StageFile.Write(this.fileSystem, stageFilePath, StageFile.Create(selectedStage));
            }

            var hotfixBranchText = selectedStage.IsHotfixBranch ? $", on hotfix branch (stage {selectedStage.StageName} matched Hotfix)" : string.Empty;
            this.stageBuildLogger.ReportMessage(properties.TryGetValue(Configuration, out var configuration)
                ? $"Selected stage: {selectedStage.StageName} ({selectedStage.VersionStageName}), {configuration}{hotfixBranchText}"
                : $"Selected stage: {selectedStage.StageName} ({selectedStage.VersionStageName}){hotfixBranchText}");
            this.packageVersionLogger.Log(stageVerb.OutputFormats, names, values, stageVerb.OutputFilePath, stageVerb.FileEncoding);
            return Task.FromResult(0);
        }
        catch (Exception e)
        {
            this.stageBuildLogger.Exception(e);
            return Task.FromResult(ErrorExitCode);
        }
    }

    private static (IReadOnlyList<string> Names, object?[] Values) GetNamesAndValues(SelectedStage selectedStage, string workingDirectory, string stageFilePath, IReadOnlyDictionary<string, string> properties)
    {
        var names = StageNames.ToList();
        var values = new List<object?>
        {
            selectedStage.StageName,
            selectedStage.VersionStageName,
            selectedStage.BuildPromotion.ToString().Uncapitalize(),
            selectedStage.FeedSource,
            selectedStage.PushSource,
            selectedStage.ApiKey,
            selectedStage.SymbolsPushSource,
            selectedStage.SymbolsApiKey,
            workingDirectory,
            "\"",
            Environment.NewLine,
            selectedStage.IsStableRelease ? "true" : "false",
            selectedStage.PackagePrefix,
            selectedStage.PackagePostfix,
            stageFilePath,
        };

        foreach (var property in properties)
        {
            names.Add(property.Key);
            values.Add(property.Value);
        }

        return (names, values.ToArray());
    }
}
