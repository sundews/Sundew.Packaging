// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageSelectionOptions.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using Sundew.CommandLine;

/// <summary>
/// The options that select a stage, shared by the stage-build and stage verbs.
/// </summary>
public sealed class StageSelectionOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="StageSelectionOptions"/> class.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="production">The production.</param>
    /// <param name="integration">The integration.</param>
    /// <param name="development">The development.</param>
    /// <param name="noStageProperties">The fallback stage and properties.</param>
    /// <param name="buildPromotionInput">The build promotion input.</param>
    /// <param name="buildPromotionRegex">The build promotion regex.</param>
    public StageSelectionOptions(
        string stage = "",
        string? production = null,
        string? integration = null,
        string? development = null,
        string? noStageProperties = null,
        string? buildPromotionInput = null,
        string? buildPromotionRegex = null)
    {
        this.Stage = stage;
        this.Production = production;
        this.Integration = integration;
        this.Development = development;
        this.NoStageProperties = noStageProperties;
        this.BuildPromotionInput = buildPromotionInput;
        this.BuildPromotionRegex = buildPromotionRegex;
    }

    /// <summary>
    /// Gets the stage.
    /// </summary>
    public string Stage { get; private set; }

    /// <summary>
    /// Gets the production.
    /// </summary>
    public string? Production { get; private set; }

    /// <summary>
    /// Gets the integration.
    /// </summary>
    public string? Integration { get; private set; }

    /// <summary>
    /// Gets the development.
    /// </summary>
    public string? Development { get; private set; }

    /// <summary>
    /// Gets the fallback stage and properties.
    /// </summary>
    public string? NoStageProperties { get; private set; }

    /// <summary>
    /// Gets the build promotion input.
    /// </summary>
    public string? BuildPromotionInput { get; private set; }

    /// <summary>
    /// Gets the build promotion regex.
    /// </summary>
    public string? BuildPromotionRegex { get; private set; }

    /// <summary>
    /// Configures the stage selection options.
    /// </summary>
    /// <param name="argumentsBuilder">The arguments builder.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("StyleCop.CSharp.ReadabilityRules", "SA1118:Parameter should not span multiple lines", Justification = "It's a multiline string.")]
    public void Configure(IArgumentsBuilder argumentsBuilder)
    {
        argumentsBuilder.AddRequired("s", "stage", () => this.Stage, e => this.Stage = e, "The stage used to match against the production, integration and development sources");
        argumentsBuilder.RequireAnyOf(
            "Stage selection",
            builder => builder
                .Add(
                    "p",
                    "production",
                    () => this.Production,
                    s => this.Production = s,
                    @"The production stage used to determine the stable version.
Format: Stage Regex =>[ #StagingName][ &PrereleaseVersionFormat] [ApiKey@]SourceUri[ {LatestVersionUri} ]
[ | [SymbolApiKey@]SymbolSourceUri][|[|PropertyName=PropertyValue]*]",
                    true)
                .Add("i", "integration", () => this.Integration, s => this.Integration = s, @"The integration stage used to determine the prerelease version.", true)
                .Add("d", "development", () => this.Development, s => this.Development = s, @"The development stage  used to determine the prerelease version.", true)
                .Add(
                    "n",
                    "no-stage",
                    () => this.NoStageProperties,
                    s => this.NoStageProperties = s,
                    @"The fallback stage and properties if no stage is matched.
[#StagingName|][PropertyName=PropertyValue]*",
                    true));
        argumentsBuilder.AddOptional(
            "bpi",
            "build-promotion-input",
            () => this.BuildPromotionInput,
            e => this.BuildPromotionInput = e,
            @"The input used to determine if build should be promoted to production stage.
Use <filename to match against the content of a file.");
        argumentsBuilder.AddOptional("bpr", "build-promotion-regex", () => this.BuildPromotionRegex, s => this.BuildPromotionRegex = s, "The regex to match against the build-promotion-input.", true);
    }
}
