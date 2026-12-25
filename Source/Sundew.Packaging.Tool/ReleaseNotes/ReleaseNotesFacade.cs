// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseNotesFacade.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.ReleaseNotes;

using System;
using System.IO;
using System.Text;
using global::NuGet.Versioning;
using Sundew.Base.Text;
using Sundew.Packaging.Git;
using Sundew.Packaging.Tool.Versioning;
using Sundew.Packaging.Tool.Versioning.MsBuild;
using Sundew.Packaging.Versioning.IO;

/// <summary>
/// Writes the release notes from the release tags and the release note trailers of the commits.
/// </summary>
public class ReleaseNotesFacade
{
    /// <summary>
    /// The exit code when no release notes could be written.
    /// </summary>
    public const int ErrorExitCode = -1;

    private const string UnreleasedLabel = "Unreleased";
    private readonly Func<IProjectPackageInfoProvider> projectPackageInfoProviderFactory;
    private readonly IGitReleaseHistoryProvider gitReleaseHistoryProvider;
    private readonly IFileSystem fileSystem;
    private readonly TextWriter standardOutput;
    private readonly IStageBuildLogger logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReleaseNotesFacade"/> class.
    /// </summary>
    /// <param name="projectPackageInfoProviderFactory">Creates the project package info provider, only when a project file is given.</param>
    /// <param name="gitReleaseHistoryProvider">The git release history provider.</param>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="standardOutput">The writer for the release notes when no output file is given.</param>
    /// <param name="logger">The logger for messages.</param>
    public ReleaseNotesFacade(
        Func<IProjectPackageInfoProvider> projectPackageInfoProviderFactory,
        IGitReleaseHistoryProvider gitReleaseHistoryProvider,
        IFileSystem fileSystem,
        TextWriter standardOutput,
        IStageBuildLogger logger)
    {
        this.projectPackageInfoProviderFactory = projectPackageInfoProviderFactory;
        this.gitReleaseHistoryProvider = gitReleaseHistoryProvider;
        this.fileSystem = fileSystem;
        this.standardOutput = standardOutput;
        this.logger = logger;
    }

    /// <summary>
    /// Writes the release notes.
    /// </summary>
    /// <param name="releaseNotesVerb">The release notes verb.</param>
    /// <returns>The exit code: 0, also when there are no notes (the output is then empty).</returns>
    public int WriteReleaseNotes(ReleaseNotesVerb releaseNotesVerb)
    {
        try
        {
            NuGetVersion? version = null;
            if (!releaseNotesVerb.Version.IsNullOrEmpty() && !NuGetVersion.TryParse(releaseNotesVerb.Version!.Trim(), out version))
            {
                return this.Fail($"Could not parse the version: {releaseNotesVerb.Version}");
            }

            ProjectPackageInfo? projectPackageInfo = null;
            var hasProjectFile = !releaseNotesVerb.ProjectFile.IsNullOrEmpty();
            if (hasProjectFile && (releaseNotesVerb.TagFormat.IsNullOrEmpty() || version == null || releaseNotesVerb.Trailer.IsNullOrEmpty()))
            {
                projectPackageInfo = this.projectPackageInfoProviderFactory().GetPackageInfo(releaseNotesVerb.ProjectFile!, null);
            }

            var trailer = releaseNotesVerb.Trailer.IsNullOrEmpty() ? projectPackageInfo?.ReleaseNoteTrailer ?? GitReleaseHistoryReader.DefaultTrailer : releaseNotesVerb.Trailer!.Trim();
            if (!GitReleaseHistoryReader.IsValidTrailer(trailer))
            {
                return this.Fail($"The trailer name must consist of letters, digits and dashes: {trailer}");
            }

            var tagFormatText = releaseNotesVerb.TagFormat.IsNullOrEmpty() ? projectPackageInfo?.ReleaseTagFormat ?? ReleaseTagFormat.Default : releaseNotesVerb.TagFormat!;

            // A pending marker is no release, so the markers only decide the label of the pending notes, and only when no version is given.
            var markerPrefix = version != null ? null : releaseNotesVerb.MarkerPrefix.IsNullOrEmpty() ? projectPackageInfo?.ReleaseMarkerPrefix : releaseNotesVerb.MarkerPrefix;
            if (!ReleaseTagFormat.Create(tagFormatText, markerPrefix).TryGet(out var releaseTagFormat, out var formatError))
            {
                return this.Fail(formatError);
            }

            var directory = Path.GetFullPath(!releaseNotesVerb.Directory.IsNullOrEmpty()
                ? releaseNotesVerb.Directory!
                : hasProjectFile ? Path.GetDirectoryName(Path.GetFullPath(releaseNotesVerb.ProjectFile!))! : this.fileSystem.GetCurrentDirectory());
            var result = this.gitReleaseHistoryProvider.Get(directory, releaseTagFormat, trailer, null);
            if (!result.TryGet(out var gitReleaseHistory, out var error))
            {
                return this.Fail(error);
            }

            var fallbackLabel = projectPackageInfo != null && NuGetVersion.TryParse(projectPackageInfo.PackageVersion, out var projectVersion)
                ? $"{projectVersion.Major}.{projectVersion.Minor}"
                : UnreleasedLabel;
            var releaseNotes = gitReleaseHistory.FormatReleaseNotes(version, fallbackLabel);
            if (releaseNotesVerb.OutputFilePath.IsNullOrEmpty())
            {
                if (releaseNotes.Length > 0)
                {
                    this.standardOutput.WriteLine(releaseNotes);
                }
            }
            else
            {
                var outputFilePath = Path.GetFullPath(releaseNotesVerb.OutputFilePath!);
                var outputDirectory = Path.GetDirectoryName(outputFilePath);
                if (outputDirectory != null && !this.fileSystem.DirectoryExists(outputDirectory))
                {
                    this.fileSystem.CreateDirectory(outputDirectory);
                }

                this.fileSystem.WriteAllText(outputFilePath, releaseNotes.Length > 0 ? releaseNotes + "\n" : string.Empty, new UTF8Encoding(false));
                this.logger.ReportMessage($"Wrote the release notes ({(gitReleaseHistory.HasNotes ? "from the " + trailer + " trailers" : "none")}) to: {outputFilePath}");
            }

            return 0;
        }
        catch (Exception e)
        {
            this.logger.Exception(e);
            return ErrorExitCode;
        }
    }

    private int Fail(string message)
    {
        this.logger.ReportMessage(message);
        return ErrorExitCode;
    }
}
