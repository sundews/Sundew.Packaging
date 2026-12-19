// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageVerb.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using System.Collections.Generic;
using Sundew.CommandLine;

/// <summary>
/// Verb for selecting the stage of a build without computing a version.
/// </summary>
/// <seealso cref="Sundew.CommandLine.IVerb" />
public class StageVerb : IVerb
{
    private readonly StageSelectionOptions stageSelection;
    private readonly OutputOptions output;

    /// <summary>
    /// Initializes a new instance of the <see cref="StageVerb"/> class.
    /// </summary>
    public StageVerb()
        : this(new StageSelectionOptions())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="StageVerb"/> class.
    /// </summary>
    /// <param name="stageSelection">The stage selection options.</param>
    /// <param name="workingDirectory">The working directory.</param>
    /// <param name="stageFilePath">The stage file path.</param>
    /// <param name="outputFormats">The output formats.</param>
    /// <param name="outputFilePath">The output file path.</param>
    /// <param name="fileEncoding">The file encoding.</param>
    public StageVerb(
        StageSelectionOptions stageSelection,
        string? workingDirectory = null,
        string? stageFilePath = null,
        List<string>? outputFormats = null,
        string? outputFilePath = null,
        string? fileEncoding = null)
    {
        this.stageSelection = stageSelection;
        this.WorkingDirectory = workingDirectory;
        this.StageFilePath = stageFilePath;
        this.output = new OutputOptions(outputFormats, outputFilePath, fileEncoding);
    }

    /// <summary>
    /// Gets the next verb.
    /// </summary>
    public IVerb? NextVerb => null;

    /// <summary>
    /// Gets the name.
    /// </summary>
    public string Name { get; } = "stage";

    /// <summary>
    /// Gets the short name.
    /// </summary>
    public string? ShortName => "s";

    /// <summary>
    /// Gets the help text.
    /// </summary>
    public string HelpText => "Selects the stage of a build without computing a version";

    /// <summary>
    /// Gets the stage selection options.
    /// </summary>
    public StageSelectionOptions StageSelection => this.stageSelection;

    /// <summary>
    /// Gets the working directory.
    /// </summary>
    public string? WorkingDirectory { get; private set; }

    /// <summary>
    /// Gets the stage file path.
    /// </summary>
    public string? StageFilePath { get; private set; }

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
        this.stageSelection.Configure(argumentsBuilder);
        argumentsBuilder.AddOptional("wd", "directory", () => this.WorkingDirectory, s => this.WorkingDirectory = s, "The working directory, used to load the NuGet settings and as {WorkingDirectory}", true, defaultValueText: "Current directory");
        argumentsBuilder.AddOptional("sf", "stage-file", () => this.StageFilePath, s => this.StageFilePath = s, "The path of the stage file to write for the version step (no file is written without it)", true);
        this.output.Configure(argumentsBuilder);
    }
}
