// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageSelector.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Staging;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using global::NuGet.Configuration;
using Sundew.Base.Text;

/// <summary>
/// Selects a source based on the given source name.
/// </summary>
public static class StageSelector
{
    internal const string DefaultPushSourceText = "defaultPushSource";
    internal const string DefaultLocalStageName = "local";
    internal const string DefaultDevelopmentPackageStage = "dev";
    internal const string DefaultIntegrationPackageStage = "ci";
    internal const string DefaultProductionPackageStage = "prod";
    internal const string DefaultDevelopmentStage = "development";
    internal const string DefaultIntegrationStage = "integration";
    internal const string DefaultProductionStage = "production";
    private const string DefaultStageNameText = "default";
    private const string DefaultStableSourceNameText = "default-stable";
    private const string LocalStableSourceNameText = "local-stable";
    private const string NoDefaultPushSourceHasBeenConfiguredText = "No default push source has been configured.";
    private const string PrefixGroupName = "Prefix";
    private const string PostfixGroupName = "Postfix";
    private const string HotfixGroupName = "Hotfix";
    private const string Stage = "Stage";
    private static readonly Regex PropertiesRegex = new($@"(?:\#(?<Stage>[^\|\=]+)\s*\|\s*)?(?<PropertyName>[^\|\=]+)\=(?<PropertyValue>[^\|\=]+)(?:\|(?<PropertyName>[^\|\=]+)\=(?<PropertyValue>[^\|\=]+))*");

    /// <summary>
    /// Selects the source.
    /// </summary>
    /// <param name="stage">Name of the source.</param>
    /// <param name="production">The production source.</param>
    /// <param name="integration">The integration source.</param>
    /// <param name="development">The development source.</param>
    /// <param name="localSource">The local source.</param>
    /// <param name="fallbackPrereleaseFormat">The fallback prerelease format.</param>
    /// <param name="fallbackApiKey">The fallback API key.</param>
    /// <param name="fallbackSymbolsApiKey">The fallback symbols API key.</param>
    /// <param name="localPackageStage">The local package stage.</param>
    /// <param name="prereleasePrefix">The prerelease prefix.</param>
    /// <param name="prereleasePostfix">The prerelease postfix.</param>
    /// <param name="defaultSettings">The default settings.</param>
    /// <param name="allowLocalSource">if set to <c>true</c> [allow local source].</param>
    /// <param name="isSourcePublishEnabled">if set to <c>true</c> [is source publish enabled].</param>
    /// <param name="fallbackStageAndProperties">The fallback stage and properties.</param>
    /// <param name="buildPromotionInput">The build promotion input.</param>
    /// <param name="buildPromotionRegex">The build promotion regex.</param>
    /// <returns>
    /// The selected source.
    /// </returns>
    /// <exception cref="InvalidOperationException">Thrown if not default push source has been configured.</exception>
    public static SelectedStage Select(
        string? stage,
        string? production,
        string? integration,
        string? development,
        string localSource,
        string? fallbackPrereleaseFormat,
        string? fallbackApiKey,
        string? fallbackSymbolsApiKey,
        string? localPackageStage,
        string? prereleasePrefix,
        string? prereleasePostfix,
        ISettings defaultSettings,
        bool allowLocalSource,
        bool isSourcePublishEnabled,
        string? fallbackStageAndProperties,
        string? buildPromotionInput,
        string? buildPromotionRegex)
    {
        var packageSourceProvider = new PackageSourceProvider(defaultSettings);
        var packageSources = packageSourceProvider.LoadPackageSources().ToArray();
        if (stage != null && !string.IsNullOrEmpty(stage))
        {
            if (stage.StartsWith(DefaultStageNameText, StringComparison.InvariantCultureIgnoreCase))
            {
                var defaultSource = packageSourceProvider.DefaultPushSource;
                if (defaultSource == null)
                {
                    throw new InvalidOperationException(NoDefaultPushSourceHasBeenConfiguredText);
                }

                if (stage.Equals(DefaultStableSourceNameText, StringComparison.InvariantCultureIgnoreCase))
                {
                    return new SelectedStage(new Stage(default, defaultSource, default, default, default, DefaultProductionStage, DefaultProductionPackageStage, true, defaultSource, fallbackPrereleaseFormat, Array.Empty<string>(), null, isSourcePublishEnabled, BuildPromotion.None), prereleasePrefix, prereleasePostfix);
                }

                return new SelectedStage(new Stage(default, defaultSource, default, default, default, DefaultLocalStageName, string.IsNullOrEmpty(localPackageStage) ? DefaultLocalStageName : localPackageStage!, false, defaultSource, fallbackPrereleaseFormat, Array.Empty<string>(), null, isSourcePublishEnabled, BuildPromotion.None), prereleasePrefix, prereleasePostfix);
            }

            if (stage.Equals(LocalStableSourceNameText, StringComparison.InvariantCultureIgnoreCase))
            {
                return new SelectedStage(new Stage(default, localSource, default, default, default, DefaultProductionStage, DefaultProductionPackageStage, true, localSource, fallbackPrereleaseFormat, Array.Empty<string>(), null, isSourcePublishEnabled, BuildPromotion.None), prereleasePrefix, prereleasePostfix);
            }

            var stages = new List<(Stage? Stage, string StageInput)>();
            var productionStage = Staging.Stage.Parse(production, DefaultProductionStage, DefaultProductionPackageStage, true, null, fallbackApiKey, fallbackSymbolsApiKey, null, isSourcePublishEnabled, BuildPromotion.None);
            var integrationFeedSources = new List<string>();
            TryAddFeedSource(integrationFeedSources, productionStage);

            if (!buildPromotionInput.IsNullOrEmpty() && !buildPromotionRegex.IsNullOrEmpty() && productionStage != null)
            {
                var promotedStage = productionStage with { StageRegex = new Regex(buildPromotionRegex), BuildPromotion = BuildPromotion.Promoted };
                stages.Add((promotedStage, buildPromotionInput));
            }

            var integrationStage = Staging.Stage.Parse(integration, DefaultIntegrationStage, DefaultIntegrationPackageStage, false, fallbackPrereleaseFormat, fallbackApiKey, fallbackSymbolsApiKey, integrationFeedSources, isSourcePublishEnabled, BuildPromotion.None);
            var developmentFeedSources = integrationFeedSources.ToList();
            TryAddFeedSource(developmentFeedSources, integrationStage);

            var developmentStage = Staging.Stage.Parse(development, DefaultDevelopmentStage, DefaultDevelopmentPackageStage, false, fallbackPrereleaseFormat, fallbackApiKey, fallbackSymbolsApiKey, developmentFeedSources, isSourcePublishEnabled, BuildPromotion.None);
            stages.Add((productionStage, stage));
            stages.Add((integrationStage, stage));
            stages.Add((developmentStage, stage));

            var (matchingStage, match) = stages.Select(x => (Source: x.Stage, Match: x.Stage?.StageRegex?.Match(x.StageInput))).FirstOrDefault(x => x.Match?.Success ?? false);
            if (matchingStage != null)
            {
                var prefixGroup = match?.Groups[PrefixGroupName];
                var postfixGroup = match?.Groups[PostfixGroupName];
                return new SelectedStage(
                    matchingStage,
                    prefixGroup?.Success ?? false ? prefixGroup.Value : prereleasePrefix ?? string.Empty,
                    postfixGroup?.Success ?? false ? postfixGroup.Value : prereleasePostfix ?? string.Empty)
                {
                    IsHotfixBranch = (match?.Groups[HotfixGroupName].Success ?? false) || IsPromotedOnHotfixBranch(matchingStage, productionStage, stage),
                };
            }
        }

        var stageName = string.IsNullOrEmpty(localPackageStage) ? DefaultLocalStageName : localPackageStage!;
        var properties = new Dictionary<string, string>();
        if (fallbackStageAndProperties != null)
        {
            var propertiesMatch = PropertiesRegex.Match(fallbackStageAndProperties);
            if (propertiesMatch.Success)
            {
                Staging.Stage.FillPropertiesFromMatch(properties, propertiesMatch);
            }

            var stageGroup = propertiesMatch.Groups[Stage];
            if (stageGroup.Success && !string.IsNullOrEmpty(stageGroup.Value))
            {
                stageName = stageGroup.Value;
            }
        }

        return new SelectedStage(
            new Stage(
                null,
                localSource,
                default,
                default,
                default,
                stageName,
                stageName,
                false,
                localSource,
                fallbackPrereleaseFormat,
                Array.Empty<string>(),
                properties,
                allowLocalSource && isSourcePublishEnabled,
                BuildPromotion.None,
                allowLocalSource && isSourcePublishEnabled),
            prereleasePrefix,
            prereleasePostfix);
    }

    /// <summary>
    /// A promoted build is matched against the build promotion input (e.g. the commit message), not the ref,
    /// so the ref's match of the production stage decides whether it is on a hotfix branch of that stage.
    /// </summary>
    private static bool IsPromotedOnHotfixBranch(Stage matchingStage, Stage? productionStage, string stageInput)
    {
        if (matchingStage.BuildPromotion != BuildPromotion.Promoted || productionStage?.StageRegex == null)
        {
            return false;
        }

        var productionMatch = productionStage.StageRegex.Match(stageInput);
        return productionMatch.Success && productionMatch.Groups[HotfixGroupName].Success;
    }

    private static void TryAddFeedSource(List<string> feedSources, Stage? stage)
    {
        if (stage != null && !string.IsNullOrEmpty(stage.FeedSource))
        {
            feedSources.Add(stage.FeedSource);
        }
    }
}