// --------------------------------------------------------------------------------------------------------------------
// <copyright file="OutputOptions.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using System.Collections.Generic;
using Sundew.CommandLine;

/// <summary>
/// The output options shared by the stage-build, stage and version verbs.
/// </summary>
public sealed class OutputOptions
{
    private readonly List<string> outputFormats;

    /// <summary>
    /// Initializes a new instance of the <see cref="OutputOptions"/> class.
    /// </summary>
    /// <param name="outputFormats">The output formats.</param>
    /// <param name="outputFilePath">The output file path.</param>
    /// <param name="fileEncoding">The file encoding.</param>
    public OutputOptions(List<string>? outputFormats = null, string? outputFilePath = null, string? fileEncoding = null)
    {
        this.outputFormats = outputFormats ?? new List<string>();
        this.OutputFilePath = outputFilePath;
        this.FileEncoding = fileEncoding;
    }

    /// <summary>
    /// Gets the file encoding.
    /// </summary>
    public string? FileEncoding { get; private set; }

    /// <summary>
    /// Gets the output formats.
    /// </summary>
    public IReadOnlyList<string> OutputFormats => this.outputFormats;

    /// <summary>
    /// Gets the output file.
    /// </summary>
    public string? OutputFilePath { get; private set; }

    /// <summary>
    /// Configures the output options.
    /// </summary>
    /// <param name="argumentsBuilder">The arguments builder.</param>
    public void Configure(IArgumentsBuilder argumentsBuilder)
    {
        argumentsBuilder.AddOptional("fe", "file-encoding", () => this.FileEncoding, s => this.FileEncoding = s, @$"The name of the encoding e.g. utf-8, utf-16/unicode.");
        argumentsBuilder.AddOptionalList("o", "output-formats", this.outputFormats, @"A list of formats that will be logged to stdout.
Use redirection format (>[filename]|output-format) to output to a file.");
        argumentsBuilder.AddOptional("of", "output-file", () => this.OutputFilePath, s => this.OutputFilePath = s, "The file path to be used for output formats that specifies empty redirection >|");
    }
}
