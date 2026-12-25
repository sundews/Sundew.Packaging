// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersionVerb.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using System.Collections.Generic;
using Sundew.CommandLine;
using Sundew.Packaging.Git;
using Sundew.Packaging.Versioning;

/// <summary>
/// Verb for computing the version of a build from a stage file written by the stage verb.
/// </summary>
/// <seealso cref="Sundew.CommandLine.IVerb" />
public class VersionVerb : IVerb
{
    private readonly OutputOptions output;

    /// <summary>
    /// Initializes a new instance of the <see cref="VersionVerb"/> class.
    /// </summary>
    public VersionVerb()
        : this(string.Empty, string.Empty)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="VersionVerb"/> class.
    /// </summary>
    /// <param name="projectFile">The project file.</param>
    /// <param name="stageFilePath">The stage file path.</param>
    /// <param name="bump">The bump.</param>
    /// <param name="baseVersion">The base version.</param>
    /// <param name="prereleaseFormat">The prerelease format.</param>
    /// <param name="prereleasePrefix">The prerelease prefix.</param>
    /// <param name="prereleasePostfix">The prerelease postfix.</param>
    /// <param name="metadata">The metadata.</param>
    /// <param name="versioningMode">The versioning mode.</param>
    /// <param name="versionFormat">The version format.</param>
    /// <param name="forceVersion">The force version.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="workingDirectory">The working directory.</param>
    /// <param name="outputFormats">The output formats.</param>
    /// <param name="outputFilePath">The output file path.</param>
    /// <param name="fileEncoding">The file encoding.</param>
    /// <param name="tagFormat">The release tag format.</param>
    /// <param name="patchStep">The patch step.</param>
    /// <param name="hotfix">The hotfix setting.</param>
    /// <param name="markerPrefix">The prefix of the pending markers.</param>
    public VersionVerb(
        string projectFile,
        string stageFilePath,
        string? bump = null,
        string? baseVersion = null,
        string? prereleaseFormat = null,
        string? prereleasePrefix = null,
        string? prereleasePostfix = null,
        string? metadata = null,
        VersioningMode versioningMode = VersioningMode.AutomaticLatestPatch,
        string? versionFormat = null,
        string? forceVersion = null,
        string? configuration = null,
        string? workingDirectory = null,
        List<string>? outputFormats = null,
        string? outputFilePath = null,
        string? fileEncoding = null,
        string? tagFormat = null,
        string? patchStep = null,
        string? hotfix = null,
        string? markerPrefix = null)
    {
        this.ProjectFile = projectFile;
        this.StageFilePath = stageFilePath;
        this.Bump = bump;
        this.Base = baseVersion;
        this.PrereleaseFormat = prereleaseFormat;
        this.PrereleasePrefix = prereleasePrefix;
        this.PrereleasePostfix = prereleasePostfix;
        this.Metadata = metadata;
        this.VersioningMode = versioningMode;
        this.VersionFormat = versionFormat;
        this.ForceVersion = forceVersion;
        this.Configuration = configuration;
        this.WorkingDirectory = workingDirectory;
        this.TagFormat = tagFormat;
        this.PatchStep = patchStep;
        this.Hotfix = hotfix;
        this.MarkerPrefix = markerPrefix;
        this.output = new OutputOptions(outputFormats, outputFilePath, fileEncoding);
    }

    /// <summary>
    /// Gets the next verb.
    /// </summary>
    public IVerb? NextVerb => null;

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; } = "version";

    /// <summary>
    /// Gets the short name.
    /// </summary>
    public string? ShortName => "v";

    /// <summary>
    /// Gets the help text.
    /// </summary>
    public string HelpText => "Computes the version of a build from the stage file written by the stage verb";

    /// <summary>
    /// Gets the project file.
    /// </summary>
    public string ProjectFile { get; private set; }

    /// <summary>
    /// Gets the stage file path.
    /// </summary>
    public string StageFilePath { get; private set; }

    /// <summary>
    /// Gets the bump (none, patch, minor or major).
    /// </summary>
    public string? Bump { get; private set; }

    /// <summary>
    /// Gets the base version (the last release).
    /// </summary>
    public string? Base { get; private set; }

    /// <summary>
    /// Gets the release tag format (e.g. v.{Version}), used to find the base when <see cref="Base"/> is empty.
    /// </summary>
    public string? TagFormat { get; private set; }

    /// <summary>
    /// Gets the prefix of the pending markers (e.g. refs/versioneer/pending/), used with the release tag format instead of the SppReleaseMarkerPrefix property of the project when not empty.
    /// </summary>
    public string? MarkerPrefix { get; private set; }

    /// <summary>
    /// Gets the patch step of AutomaticLatestPatch (1, 10 or 100), used instead of the SppPatchStep property of the project when not empty.
    /// </summary>
    public string? PatchStep { get; private set; }

    /// <summary>
    /// Gets the hotfix setting (auto, true or false), used instead of the SppHotfix property of the project when not empty; empty is as the stage says:
    /// a hotfix is detected from the release tags when the stage file says the build is on a hotfix branch (hotfixBranch), otherwise the build is not a hotfix.
    /// </summary>
    public string? Hotfix { get; private set; }

    /// <summary>
    /// Gets the prerelease format.
    /// </summary>
    public string? PrereleaseFormat { get; private set; }

    /// <summary>
    /// Gets the prerelease prefix.
    /// </summary>
    public string? PrereleasePrefix { get; private set; }

    /// <summary>
    /// Gets the prerelease postfix.
    /// </summary>
    public string? PrereleasePostfix { get; private set; }

    /// <summary>
    /// Gets the metadata.
    /// </summary>
    public string? Metadata { get; private set; }

    /// <summary>
    /// Gets the versioning mode.
    /// </summary>
    public VersioningMode VersioningMode { get; private set; }

    /// <summary>
    /// Gets the version format.
    /// </summary>
    public string? VersionFormat { get; private set; }

    /// <summary>
    /// Gets the force version.
    /// </summary>
    public string? ForceVersion { get; private set; }

    /// <summary>
    /// Gets the configuration used to evaluate the project file.
    /// </summary>
    public string? Configuration { get; private set; }

    /// <summary>
    /// Gets the working directory.
    /// </summary>
    public string? WorkingDirectory { get; private set; }

    /// <summary>
    /// Gets the file encoding.
    /// </summary>
    public string? FileEncoding => this.output.FileEncoding;

    /// <summary>
    /// Gets the output formats.
    /// </summary>
    public IReadOnlyList<string> OutputFormats => this.output.OutputFormats;

    /// <summary>
    /// Gets the output file.
    /// </summary>
    public string? OutputFilePath => this.output.OutputFilePath;

    /// <summary>
    /// Configures the specified arguments builder.
    /// </summary>
    /// <param name="argumentsBuilder">The arguments builder.</param>
    public void Configure(IArgumentsBuilder argumentsBuilder)
    {
        argumentsBuilder.AddRequired("pf", "project-file", () => this.ProjectFile, s => this.ProjectFile = s, "The project file");
        argumentsBuilder.AddRequired("sf", "stage-file", () => this.StageFilePath, s => this.StageFilePath = s, "The stage file written by the stage verb", true);
        argumentsBuilder.AddOptional("b", "bump", () => this.Bump, s => this.Bump = s, "The bump: none, patch, minor or major (e.g. from sva --projects); empty is none", defaultValueText: "none");
        argumentsBuilder.AddOptional(null, "base", () => this.Base, s => this.Base = s, "The last release the bump applies to (e.g. 18.0.3); empty: the highest tag or marker, else none");
        argumentsBuilder.AddOptional(null, "tag-format", () => this.TagFormat, s => this.TagFormat = s, "The release tag format (e.g. v.{Version}), which gives the base when --base is empty", defaultValueText: "The SppReleaseTagFormat property of the project");
        argumentsBuilder.AddOptional(null, "marker-prefix", () => this.MarkerPrefix, s => this.MarkerPrefix = s, "The prefix of Versioneer's pending markers, whose versions count as taken like those of the tags", defaultValueText: "The SppReleaseMarkerPrefix property of the project, else " + ReleaseTagFormat.DefaultMarkerPrefix);
        argumentsBuilder.AddOptional(null, "patch-step", () => this.PatchStep, s => this.PatchStep = s, "The patch step of automatic-latest-patch: 1, 10 or 100 (10 gives 1.3.0, 1.3.10, 1.3.20)", defaultValueText: "The SppPatchStep property of the project, else 1");
        argumentsBuilder.AddOptional(null, "hotfix", () => this.Hotfix, s => this.Hotfix = s, "true: a hotfix of the base, false: an ordinary version, auto: detect; empty: detect on a hotfix branch", defaultValueText: "The SppHotfix property of the project, else empty");
        argumentsBuilder.AddOptional(null, "prerelease-format", () => this.PrereleaseFormat, s => this.PrereleaseFormat = s, "The prerelease format.", defaultValueText: "[Prefix-]u{DateTime}-{Stage}[-Postfix]");
        argumentsBuilder.AddOptional("pp", "prerelease-prefix", () => this.PrereleasePrefix, s => this.PrereleasePrefix = s, "The prerelease prefix, overriding the prefix of the stage file when not empty.");
        argumentsBuilder.AddOptional("ps", "prerelease-postfix", () => this.PrereleasePostfix, s => this.PrereleasePostfix = s, "The prerelease postfix, overriding the postfix of the stage file when not empty.");
        argumentsBuilder.AddOptional("m", "metadata", () => this.Metadata, s => this.Metadata = s, "The version metadata.");
        argumentsBuilder.AddOptionalEnum("vm", "versioning-mode", () => this.VersioningMode, s => this.VersioningMode = s, @"The versioning mode: {1}, {2},
{3}, {4}, {5}");
        argumentsBuilder.AddOptional("vf", "version-format", () => this.VersionFormat, s => this.VersionFormat = s, "The version format");
        argumentsBuilder.AddOptional("fv", "force-version", () => this.ForceVersion, s => this.ForceVersion = s, "Forces the version to the specified value");
        argumentsBuilder.AddOptional("c", "configuration", () => this.Configuration, s => this.Configuration = s, "The configuration used to evaluate the project file.", true, defaultValueText: "The Configuration property of the stage file, else Debug");
        argumentsBuilder.AddOptional("wd", "directory", () => this.WorkingDirectory, s => this.WorkingDirectory = s, "The working directory, used to load the NuGet settings and as {WorkingDirectory}", true, defaultValueText: "The directory of the project file");
        this.output.Configure(argumentsBuilder);
    }
}
