// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseNotesVerb.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.ReleaseNotes;

using Sundew.CommandLine;
using Sundew.Packaging.Git;

/// <summary>
/// Verb for writing the release notes of the release tags and the release note trailers of the commits.
/// </summary>
public class ReleaseNotesVerb : IVerb
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ReleaseNotesVerb"/> class.
    /// </summary>
    public ReleaseNotesVerb()
        : this(null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReleaseNotesVerb"/> class.
    /// </summary>
    /// <param name="projectFile">The project file.</param>
    /// <param name="directory">The directory.</param>
    /// <param name="tagFormat">The release tag format.</param>
    /// <param name="version">The version being built.</param>
    /// <param name="outputFilePath">The output file path.</param>
    /// <param name="trailer">The trailer name.</param>
    /// <param name="markerPrefix">The prefix of the pending markers.</param>
    public ReleaseNotesVerb(string? projectFile, string? directory = null, string? tagFormat = null, string? version = null, string? outputFilePath = null, string? trailer = null, string? markerPrefix = null)
    {
        this.ProjectFile = projectFile;
        this.Directory = directory;
        this.TagFormat = tagFormat;
        this.Version = version;
        this.OutputFilePath = outputFilePath;
        this.Trailer = trailer;
        this.MarkerPrefix = markerPrefix;
    }

    /// <summary>
    /// Gets the next verb.
    /// </summary>
    public IVerb? NextVerb => null;

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; } = "release-notes";

    /// <summary>
    /// Gets the short name.
    /// </summary>
    public string? ShortName => "rn";

    /// <summary>
    /// Gets the help text.
    /// </summary>
    public string HelpText => "Writes release notes from commit trailers, one line per Major.Minor of the release that shipped them";

    /// <summary>
    /// Gets the project file, whose SppReleaseTagFormat and SppReleaseNoteTrailer properties are the default tag format and trailer.
    /// </summary>
    public string? ProjectFile { get; private set; }

    /// <summary>
    /// Gets the directory in the git repository.
    /// </summary>
    public string? Directory { get; private set; }

    /// <summary>
    /// Gets the release tag format.
    /// </summary>
    public string? TagFormat { get; private set; }

    /// <summary>
    /// Gets the version being built, which labels the notes that no release contains yet.
    /// </summary>
    public string? Version { get; private set; }

    /// <summary>
    /// Gets the output file path.
    /// </summary>
    public string? OutputFilePath { get; private set; }

    /// <summary>
    /// Gets the trailer name, or <c>null</c> for the SppReleaseNoteTrailer property of the project, else <see cref="GitReleaseHistoryReader.DefaultTrailer"/>.
    /// </summary>
    public string? Trailer { get; private set; }

    /// <summary>
    /// Gets the prefix of the pending markers, or <c>null</c> for the SppReleaseMarkerPrefix property of the project, else <see cref="ReleaseTagFormat.DefaultMarkerPrefix"/>.
    /// The markers only affect the label of the notes that no release contains yet, and only without <see cref="Version"/>.
    /// </summary>
    public string? MarkerPrefix { get; private set; }

    /// <summary>
    /// Configures the specified arguments builder.
    /// </summary>
    /// <param name="argumentsBuilder">The arguments builder.</param>
    public void Configure(IArgumentsBuilder argumentsBuilder)
    {
        argumentsBuilder.AddOptional("pf", "project-file", () => this.ProjectFile, s => this.ProjectFile = s, "The project file, whose SppReleaseTagFormat and SppReleaseNoteTrailer properties are the defaults", true);
        argumentsBuilder.AddOptional("wd", "directory", () => this.Directory, s => this.Directory = s, "A directory in the git repository", true, defaultValueText: "The directory of the project file, else the current directory");
        argumentsBuilder.AddOptional(null, "tag-format", () => this.TagFormat, s => this.TagFormat = s, "The release tag format", defaultValueText: "The SppReleaseTagFormat property of the project, else " + ReleaseTagFormat.Default);
        argumentsBuilder.AddOptional(null, "version", () => this.Version, s => this.Version = s, "The version being built; its Major.Minor labels the notes that no release contains yet", defaultValueText: "The next patch after the highest release tag or pending marker");
        argumentsBuilder.AddOptional(null, "output", () => this.OutputFilePath, s => this.OutputFilePath = s, "The file to write the release notes to", true, defaultValueText: "stdout");
        argumentsBuilder.AddOptional(null, "trailer", () => this.Trailer, s => this.Trailer = s, "The name of the commit message trailer that holds a release note", defaultValueText: "The SppReleaseNoteTrailer property of the project, else " + GitReleaseHistoryReader.DefaultTrailer);
        argumentsBuilder.AddOptional(null, "marker-prefix", () => this.MarkerPrefix, s => this.MarkerPrefix = s, "The prefix of Versioneer's pending markers, which only affect the label without --version", defaultValueText: "The SppReleaseMarkerPrefix property of the project, else " + ReleaseTagFormat.DefaultMarkerPrefix);
    }
}
