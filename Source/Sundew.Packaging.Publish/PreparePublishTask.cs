// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PreparePublishTask.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish;

using System;
using System.IO;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NuGet.Versioning;
using Sundew.Base;
using Sundew.Base.Time;
using Sundew.Packaging.Git;
using Sundew.Packaging.Publish.Internal;
using Sundew.Packaging.Publish.Internal.Logging;
using Sundew.Packaging.Source;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning;
using Sundew.Packaging.Versioning.Commands;
using Sundew.Packaging.Versioning.IO;
using Sundew.Packaging.Versioning.Logging;
using Sundew.Packaging.Versioning.NuGet.Configuration;
using ILogger = Sundew.Packaging.Versioning.Logging.ILogger;

/// <summary>MSBuild task that prepare for publishing the created NuGet package.</summary>
/// <seealso cref="Microsoft.Build.Utilities.Task" />
public class PreparePublishTask : Task
{
    private readonly IFileSystem fileSystem;

    private readonly INuGetSettingsInitializationCommand nuGetSettingsInitializationCommand;

    private readonly IPackageVersioner packageVersioner;
    private readonly INuGetVersionProvider nuGetVersionProvider;
    private readonly ILatestVersionSourcesCommand latestVersionSourcesCommand;

    private readonly ILogger logger;
    private readonly NuGetToLoggerAdapter nuGetLogger;
    private readonly IPublishInfoProvider publishInfoProvider;
    private readonly PrereleaseDateTimeProvider prereleaseDateTimeProvider;
    private readonly IGitReleaseHistoryProvider gitReleaseHistoryProvider;

    /// <summary>Initializes a new instance of the <see cref="PreparePublishTask"/> class.</summary>
    public PreparePublishTask()
        : this(
            new SettingsFactory(),
            new FileSystem(),
            null,
            null,
            null,
            null)
    {
    }

    internal PreparePublishTask(
        ISettingsFactory settingsFactory,
        IFileSystem fileSystem,
        IPackageVersioner? packageVersioner,
        IDateTime? dateTime,
        INuGetVersionProvider? nuGetVersionProvider,
        ILogger? logger,
        IGitReleaseHistoryProvider? gitReleaseHistoryProvider = null)
    {
        this.fileSystem = fileSystem;
        this.logger = logger ?? new MsBuildLogger(this.Log);
        this.nuGetLogger = new NuGetToLoggerAdapter(this.logger);
        this.nuGetSettingsInitializationCommand = new NuGetSettingsInitializationCommand(settingsFactory, this.fileSystem);
        this.publishInfoProvider = new PublishInfoProvider(this.fileSystem, this.logger);
        this.packageVersioner = packageVersioner ?? new PackageVersioner(new PackageExistsCommand(this.nuGetLogger, this.logger), new LatestPackageVersionCommand(this.logger, this.nuGetLogger), this.logger);
        this.nuGetVersionProvider = nuGetVersionProvider ?? new NuGetVersionProvider(this.fileSystem, this.logger);
        this.prereleaseDateTimeProvider = new PrereleaseDateTimeProvider(this.fileSystem, dateTime ?? new DateTimeProvider(), this.logger);
        this.latestVersionSourcesCommand = new LatestVersionSourcesCommand(this.fileSystem);
        this.gitReleaseHistoryProvider = gitReleaseHistoryProvider ?? new GitReleaseHistoryProvider(new GitCommandRunner());
    }

    /// <summary>Gets or sets the solution dir.</summary>
    /// <value>The solution dir.</value>
    [Required]
    public string? SolutionDir { get; set; }

    /// <summary>
    /// Gets or sets the build info file path.
    /// </summary>
    /// <value>
    /// The build info file path.
    /// </value>
    [Required]
    public string? BuildInfoFilePath { get; set; }

    /// <summary>
    /// Gets or sets the publish information file path.
    /// </summary>
    /// <value>
    /// The publish information file path.
    /// </value>
    [Required]
    public string? PublishInfoFilePath { get; set; }

    /// <summary>
    /// Gets or sets the version file path.
    /// </summary>
    /// <value>
    /// The version file path.
    /// </value>
    [Required]
    public string? VersionFilePath { get; set; }

    /// <summary>
    /// Gets or sets the referenced package version file path.
    /// </summary>
    /// <value>
    /// The version referenced package file path.
    /// </value>
    [Required]
    public string? ReferencedPackageVersionFilePath { get; set; }

    /// <summary>Gets or sets the package identifier.</summary>
    /// <value>The package identifier.</value>
    [Required]
    public string? PackageId { get; set; }

    /// <summary>Gets or sets the version.</summary>
    /// <value>The version.</value>
    [Required]
    public string? Version { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this instance is source publish enabled.
    /// </summary>
    /// <value>
    ///   <c>true</c> if this instance is source publish enabled; otherwise, <c>false</c>.
    /// </value>
    [Required]
    public bool IsSourcePublishEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether all should be added to latest version sources.
    /// </summary>
    /// <value>
    ///   <c>true</c> if all sources should be added to latest version sources; otherwise, <c>false</c>.
    /// </value>
    public bool AddAllSourcesToLatestVersionSources { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether NuGetOrg should be added to latest version sources.
    /// </summary>
    /// <value>
    ///   <c>true</c> if NuGetOrg should be added to latest version sources; otherwise, <c>false</c>.
    /// </value>
    public bool AddNuGetOrgSourceToLatestVersionSources { get; set; } = true;

    /// <summary>Gets or sets the versioning mode.</summary>
    /// <value>The versioning mode.</value>
    public string? VersioningMode { get; set; }

    /// <summary>Gets or sets the name of the local source.</summary>
    /// <value>The name of the local source.</value>
    public string? LocalSourceName { get; set; }

    /// <summary>Gets or sets the name of the source.
    /// This property is using to select between the various source.
    /// There are two supported hardcoded values:
    /// default: creates a prerelease and pushes it to the default push source.
    /// default-stable: creates a stable version and pushes it the default push source.</summary>
    /// <value>The name of the source.</value>
    public string? Stage { get; set; }

    /// <summary>Gets or sets the production source.
    /// The production source is a string in the following format:
    /// StageRegex[>StageName]|SourceUri[|SymbolsSourceUri]
    /// The StageRegex is a regex that will be matched against the SourceName property and if a match occurs this source will be used to push the package.
    /// The Source Uri is an uri of a NuGet server or local folder.
    /// </summary>
    /// <value>The production source.</value>
    public string? Production { get; set; }

    /// <summary>Gets or sets the integration source.
    /// The integration source is a string in the following format:
    /// StageRegex[>StageName]|SourceUri[|SymbolsSourceUri]
    /// The StageRegex is a regex that will be matched against the SourceName property and if a match occurs this source will be used to push the package.
    /// The Source Uri is an uri of a NuGet server or local folder.
    /// </summary>
    /// <value>The integration source.</value>
    public string? Integration { get; set; }

    /// <summary>Gets or sets the development source.
    /// The development source is a string in the following format:
    /// StageRegex[>StageName]|SourceUri[|SymbolsSourceUri]
    /// The StageRegex is a regex that will be matched against the SourceName property and if a match occurs this source will be used to push the package.
    /// The Source Uri is an uri of a NuGet server or local folder.
    /// </summary>
    /// <value>The development source.</value>
    public string? Development { get; set; }

    /// <summary>
    /// Gets or sets the fallback properties.
    /// </summary>
    /// <value>
    /// The fallback properties.
    /// </value>
    public string? FallbackStageAndProperties { get; set; }

    /// <summary>
    /// Gets or sets the API key.
    /// </summary>
    /// <value>
    /// The API key.
    /// </value>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Gets or sets the symbols API key.
    /// </summary>
    /// <value>
    /// The API key.
    /// </value>
    public string? SymbolsApiKey { get; set; }

    /// <summary>Gets or sets the local source.</summary>
    /// <value>The local source.</value>
    public string? LocalSource { get; set; }

    /// <summary>
    /// Gets or sets the local package stage.
    /// </summary>
    /// <value>
    /// The local package stage.
    /// </value>
    public string? LocalPackageStage { get; set; }

    /// <summary>
    /// Gets or sets the prerelease prefix.
    /// </summary>
    /// <value>
    /// The prerelease prefix.
    /// </value>
    public string? PrereleasePrefix { get; set; }

    /// <summary>
    /// Gets or sets the prerelease postfix.
    /// </summary>
    /// <value>
    /// The prerelease postfix.
    /// </value>
    public string? PrereleasePostfix { get; set; }

    /// <summary>Gets or sets a value indicating whether [allow local source].</summary>
    /// <value>
    ///   <c>true</c> if [allow local source]; otherwise, <c>false</c>.</value>
    public bool AllowLocalSource { get; set; }

    /// <summary>
    /// Gets or sets the latest version sources.
    /// Multiple sources must be specified with the pipe (|) character.
    /// </summary>
    /// <value>
    /// The get latest version sources.
    /// </value>
    public string? LatestVersionSources { get; set; }

    /// <summary>
    /// Gets or sets the prerelease format.
    /// </summary>
    /// <value>
    /// The prerelease format.
    /// </value>
    public string? PrereleaseFormat { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether [include symbols].
    /// </summary>
    /// <value>
    ///   <c>true</c> if [include symbols]; otherwise, <c>false</c>.
    /// </value>
    public bool IncludeSymbols { get; set; }

    /// <summary>Gets or sets the metadata.</summary>
    /// <value>The metadata.</value>
    public string? Metadata { get; set; }

    /// <summary>Gets or sets the metadata format.</summary>
    /// <value>The metadata format.</value>
    public string? MetadataFormat { get; set; }

    /// <summary>Gets or sets the parameter.</summary>
    /// <value>The parameter.</value>
    public string? Parameter { get; set; }

    /// <summary>
    /// Gets or sets the version format.
    /// </summary>
    /// <value>
    /// The version format.
    /// </value>
    public string? VersionFormat { get; set; }

    /// <summary>
    /// Gets or sets the forced version.
    /// </summary>
    /// <value>
    /// The forced version.
    /// </value>
    public string? ForceVersion { get; set; }

    /// <summary>
    /// Gets or sets the patch step of the versioning mode AutomaticLatestPatch: 1 (the default), 10 or 100. With 10, ordinary patches are 1.3.0, 1.3.10, 1.3.20,
    /// leaving 1.3.11 to 1.3.19 for hotfixes of 1.3.10. Any other value is an error.
    /// </summary>
    /// <value>
    /// The patch step.
    /// </value>
    public string? PatchStep { get; set; }

    /// <summary>
    /// Gets or sets whether the version is a hotfix of the release tag base: empty (the default) is as the stage says, a hotfix is detected from the release tags on a hotfix branch
    /// (the <c>Hotfix</c> group of the selected stage's pattern matched) and no other build is a hotfix; <c>auto</c> detects it also off a hotfix branch; <c>true</c> or <c>false</c> decide it.
    /// A hotfix is the base with the next patch, refused when its room already has a stable version (on the feeds, tagged or reserved by a pending marker).
    /// </summary>
    /// <value>
    /// The hotfix.
    /// </value>
    public string? Hotfix { get; set; }

    /// <summary>
    /// Gets or sets the release tag format (e.g. v.{Version}). When set, the highest stable release tag or pending marker merged into HEAD is the base of the version,
    /// the versions of all release tags and pending markers are taken, and the release notes can be generated from the release note trailers of the commits.
    /// </summary>
    /// <value>
    /// The release tag format.
    /// </value>
    public string? ReleaseTagFormat { get; set; }

    /// <summary>
    /// Gets or sets the prefix of the pending markers, the git references with which Versioneer reserves a stable version until its release is tagged: empty is refs/versioneer/pending/.
    /// It is used with <see cref="ReleaseTagFormat"/>. An invalid prefix is an error.
    /// </summary>
    /// <value>
    /// The release marker prefix.
    /// </value>
    public string? ReleaseMarkerPrefix { get; set; }

    /// <summary>
    /// Gets or sets the name of the trailer that holds a release note in a commit message.
    /// </summary>
    /// <value>
    /// The release note trailer.
    /// </value>
    public string? ReleaseNoteTrailer { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether release notes should be generated from the release note trailers, when <see cref="ReleaseTagFormat"/> is set.
    /// </summary>
    /// <value>
    ///   <c>true</c> if release notes should be generated; otherwise, <c>false</c>.
    /// </value>
    public bool GenerateReleaseNotes { get; set; }

    /// <summary>
    /// Gets or sets the release notes file. When the file exists, its text is the release notes.
    /// </summary>
    /// <value>
    /// The release notes file.
    /// </value>
    public string? ReleaseNotesFile { get; set; }

    /// <summary>
    /// Gets or sets the path of the file that caches the release history of the project.
    /// </summary>
    /// <value>
    /// The release history cache file path.
    /// </value>
    public string? ReleaseHistoryCacheFilePath { get; set; }

    /// <summary>
    /// Gets or sets the project directory, where the search for the git repository starts.
    /// </summary>
    /// <value>
    /// The project directory.
    /// </value>
    public string? ProjectDirectory { get; set; }

    /// <summary>
    /// Gets the release notes from <see cref="ReleaseNotesFile"/> or from the release note trailers, or <c>null</c>.
    /// </summary>
    /// <value>
    /// The release notes.
    /// </value>
    [Output]
    public string? ReleaseNotes { get; private set; }

    /// <summary>
    /// Gets the package version.
    /// </summary>
    /// <value>
    /// The package version.
    /// </value>
    [Output]
    public string? PackageVersion { get; private set; }

    internal PublishInfo? PublishInfo { get; private set; }

    /// <summary>Must be implemented by derived class.</summary>
    /// <returns>true, if successful.</returns>
    public override bool Execute()
    {
        try
        {
            var workingDirectory = WorkingDirectorySelector.GetWorkingDirectory(this.SolutionDir, this.fileSystem);
            var publishInfoFilePath = this.PublishInfoFilePath ?? throw new ArgumentNullException(nameof(this.PublishInfoFilePath), $"{nameof(this.PublishInfoFilePath)} was not initialized.");
            var versionFilePath = Path.Combine(workingDirectory, this.VersionFilePath ?? throw new ArgumentNullException(nameof(this.VersionFilePath), $"{nameof(this.VersionFilePath)} was not initialized."));
            var referencedPackageVersionFilePath = this.ReferencedPackageVersionFilePath ?? throw new ArgumentNullException(nameof(this.ReferencedPackageVersionFilePath), $"{nameof(this.ReferencedPackageVersionFilePath)} was not initialized.");
            var buildDateTimeFilePath = Path.Combine(workingDirectory, this.BuildInfoFilePath ?? throw new ArgumentNullException(nameof(this.BuildInfoFilePath), $"{nameof(this.BuildInfoFilePath)} was not initialized."));

            if (!Versioning.PatchStep.TryParse(this.PatchStep, out var patchStep))
            {
                this.logger.LogError($"SPP: SppPatchStep must be {Versioning.PatchStep.ValidStepsText}: {this.PatchStep}");
                return false;
            }

            if (!Versioning.Hotfix.TryParse(this.Hotfix, out var hotfixMode))
            {
                this.logger.LogError($"SPP: SppHotfix must be empty (as the stage says: detect it on a hotfix branch), auto (detect it), true or false: {this.Hotfix}");
                return false;
            }

            var hotfixSettingsError = Versioning.Hotfix.GetSettingsError(hotfixMode, patchStep, "SppHotfix", "SppPatchStep");
            if (hotfixSettingsError != null)
            {
                this.logger.LogError($"SPP: {hotfixSettingsError}");
                return false;
            }

            if (!Git.ReleaseTagFormat.TryParseMarkerPrefix(this.ReleaseMarkerPrefix, out _))
            {
                this.logger.LogError($"SPP: SppReleaseMarkerPrefix must be {Git.ReleaseTagFormat.ValidMarkerPrefixText}: {this.ReleaseMarkerPrefix}");
                return false;
            }

            var releaseHistory = new ReleaseHistory(this);
            if (this.fileSystem.FileExists(publishInfoFilePath) && this.nuGetVersionProvider.Read(versionFilePath, out var version))
            {
                this.PackageVersion = version;
                this.ReleaseNotes = this.GetReleaseNotes(NuGetVersion.TryParse(version, out var cachedVersion) ? cachedVersion : null, releaseHistory);
                return true;
            }

            var localSourceName = this.LocalSourceName ?? PackageSources.DefaultLocalSourceName;
            var nuGetSettings = this.nuGetSettingsInitializationCommand.Initialize(workingDirectory, localSourceName, this.LocalSource ?? PackageSources.DefaultLocalSource);

            var selectedSource = StageSelector.Select(
                this.Stage,
                this.Production,
                this.Integration,
                this.Development,
                nuGetSettings.LocalPackageSource.Source,
                this.PrereleaseFormat,
                this.ApiKey,
                this.SymbolsApiKey,
                this.LocalPackageStage,
                this.PrereleasePrefix,
                this.PrereleasePostfix,
                nuGetSettings.DefaultSettings,
                this.AllowLocalSource,
                this.IsSourcePublishEnabled,
                this.FallbackStageAndProperties,
                null,
                null);

            var latestVersionSources =
                this.latestVersionSourcesCommand.GetLatestVersionSources(
                    this.LatestVersionSources,
                    selectedSource,
                    nuGetSettings,
                    this.AddNuGetOrgSourceToLatestVersionSources,
                    this.AddAllSourcesToLatestVersionSources);

            if (NuGetVersion.TryParse(this.Version, out var nuGetVersion))
            {
                var versioningMode = Versioning.VersioningMode.AutomaticLatestPatch;
                this.VersioningMode?.TryParseEnum(out versioningMode, true);
                var gitReleaseHistory = string.IsNullOrEmpty(this.ForceVersion) ? releaseHistory.Get() : null;
                var releaseTagBaseVersion = gitReleaseHistory?.BaseVersion;
                var isHotfix = false;
                if (string.IsNullOrEmpty(this.ForceVersion))
                {
                    var hotfixModeDescription = Versioning.Hotfix.GetModeDescription(hotfixMode, selectedSource.IsHotfixBranch, selectedSource.StageName, patchStep, "SppHotfix");
                    if (hotfixModeDescription != null)
                    {
                        this.logger.LogInfo($"SPP: {hotfixModeDescription}");
                    }

                    var hotfixResult = Versioning.Hotfix.Decide(hotfixMode, selectedSource.IsHotfixBranch, patchStep, versioningMode, this.VersionFormat, nuGetVersion, releaseTagBaseVersion, VersionBump.None, selectedSource.IsStableRelease, gitReleaseHistory, "SppHotfix", "SppPatchStep");
                    if (!hotfixResult.TryGet(out isHotfix, out var hotfixError))
                    {
                        this.logger.LogError($"SPP: {hotfixError}");
                        return false;
                    }
                }

                if (releaseTagBaseVersion != null)
                {
                    var lineVersion = VersionLine.GetVersion(nuGetVersion, releaseTagBaseVersion, VersionBump.None, versioningMode, patchStep, isHotfix);
                    var baseSource = gitReleaseHistory!.IsReserved(releaseTagBaseVersion) ? " (pending marker)" : string.Empty;
                    this.logger.LogInfo($"SPP: Release tag base{baseSource}: {releaseTagBaseVersion}, version for the versioning mode: {lineVersion}");
                    nuGetVersion = lineVersion;
                }

                if (isHotfix && releaseTagBaseVersion != null)
                {
                    this.logger.LogImportant($"SPP: {Versioning.Hotfix.GetDescription(releaseTagBaseVersion, patchStep, gitReleaseHistory)}");
                }

                var buildDateTime = this.prereleaseDateTimeProvider.GetBuildDateTime(buildDateTimeFilePath);
                var packageVersion = this.packageVersioner.GetVersion(
                    this.PackageId!,
                    nuGetVersion,
                    this.VersionFormat,
                    this.ForceVersion,
                    versioningMode,
                    selectedSource,
                    latestVersionSources,
                    buildDateTime,
                    this.Metadata,
                    this.MetadataFormat,
                    this.Parameter ?? string.Empty,
                    releaseTagBaseVersion,
                    patchStep,
                    isHotfix,
                    gitReleaseHistory?.TakenVersions,
                    gitReleaseHistory?.ReservedVersions);
                var fullPackageVersion = packageVersion.ToFullString();
                this.PublishInfo = this.publishInfoProvider.Save(publishInfoFilePath, selectedSource, packageVersion.ToNormalizedString(), packageVersion.ToFullString(), packageVersion.Metadata, this.IncludeSymbols);
                this.nuGetVersionProvider.Save(versionFilePath, referencedPackageVersionFilePath, fullPackageVersion);
                this.PackageVersion = fullPackageVersion;
                this.ReleaseNotes = this.GetReleaseNotes(packageVersion, releaseHistory);
                return true;
            }

            this.logger.LogError($"Could not parse package version: {this.Version}");
            return false;
        }
        catch (VersioningException e)
        {
            this.logger.LogError($"SPP: {e.Message}");
            return false;
        }
        catch (Exception e)
        {
            this.logger.LogError(e.ToString());
            return false;
        }
    }

    private string? GetReleaseNotes(NuGetVersion? packageVersion, ReleaseHistory releaseHistory)
    {
        if (!string.IsNullOrWhiteSpace(this.ReleaseNotesFile))
        {
            if (this.fileSystem.FileExists(this.ReleaseNotesFile!))
            {
                this.logger.LogInfo($"SPP: Using the release notes from: {this.ReleaseNotesFile}");
                var releaseNotes = this.fileSystem.ReadAllText(this.ReleaseNotesFile!).Trim();
                return releaseNotes.Length > 0 ? releaseNotes : null;
            }

            this.logger.LogMessage($"SPP: The release notes file does not exist: {this.ReleaseNotesFile}");
        }

        if (!this.GenerateReleaseNotes)
        {
            return null;
        }

        var gitReleaseHistory = releaseHistory.Get();
        if (gitReleaseHistory == null || !gitReleaseHistory.HasNotes || !releaseHistory.HasValidTrailer)
        {
            return null;
        }

        return gitReleaseHistory.FormatReleaseNotes(packageVersion, packageVersion?.ToNormalizedString() ?? string.Empty);
    }

    private GitReleaseHistory? ReadReleaseHistory(out bool hasValidTrailer)
    {
        hasValidTrailer = true;
        if (string.IsNullOrWhiteSpace(this.ReleaseTagFormat))
        {
            return null;
        }

        if (!Git.ReleaseTagFormat.Create(this.ReleaseTagFormat, this.ReleaseMarkerPrefix).TryGet(out var releaseTagFormat, out var formatError))
        {
            this.logger.LogWarning($"SPP: {formatError}");
            return null;
        }

        var directory = string.IsNullOrWhiteSpace(this.ProjectDirectory) ? this.fileSystem.GetCurrentDirectory() : this.ProjectDirectory!;
        var trailer = string.IsNullOrWhiteSpace(this.ReleaseNoteTrailer) ? GitReleaseHistoryReader.DefaultTrailer : this.ReleaseNoteTrailer!.Trim();
        if (!GitReleaseHistoryReader.IsValidTrailer(trailer))
        {
            hasValidTrailer = false;
            var message = $"SPP: The release note trailer name must consist of letters, digits and dashes: {trailer}. The release tag base is still used, but no release notes are generated from the trailers.";
            if (this.GenerateReleaseNotes)
            {
                this.logger.LogWarning(message);
            }
            else
            {
                this.logger.LogMessage(message);
            }

            trailer = GitReleaseHistoryReader.DefaultTrailer;
        }

        var result = this.gitReleaseHistoryProvider.Get(directory, releaseTagFormat, trailer, string.IsNullOrWhiteSpace(this.ReleaseHistoryCacheFilePath) ? null : this.ReleaseHistoryCacheFilePath);
        if (!result.TryGet(out var gitReleaseHistory, out var error))
        {
            this.logger.LogMessage($"SPP: No release tag base or release notes from git, versioning as without {nameof(this.ReleaseTagFormat)}: {error}");
            return null;
        }

        if (gitReleaseHistory.BaseVersion == null)
        {
            var takenText = gitReleaseHistory.TakenVersions.Count > 0
                ? $"versioning without a base, above the taken versions of the line ({gitReleaseHistory.TakenVersions.Count} release tags and pending markers are not merged)"
                : $"versioning as without {nameof(this.ReleaseTagFormat)}";
            this.logger.LogMessage($"SPP: No stable release tag matching {releaseTagFormat.Glob} or pending marker matching {releaseTagFormat.MarkerGlob} is merged into HEAD, {takenText}.");
        }

        return gitReleaseHistory;
    }

    private sealed class ReleaseHistory
    {
        private readonly PreparePublishTask preparePublishTask;
        private bool isRead;
        private GitReleaseHistory? gitReleaseHistory;

        public ReleaseHistory(PreparePublishTask preparePublishTask)
        {
            this.preparePublishTask = preparePublishTask;
        }

        public bool HasValidTrailer { get; private set; } = true;

        public GitReleaseHistory? Get()
        {
            if (this.isRead)
            {
                return this.gitReleaseHistory;
            }

            this.isRead = true;
            this.gitReleaseHistory = this.preparePublishTask.ReadReleaseHistory(out var hasValidTrailer);
            this.HasValidTrailer = hasValidTrailer;
            return this.gitReleaseHistory;
        }
    }
}
