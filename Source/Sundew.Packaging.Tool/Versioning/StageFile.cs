// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StageFile.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Sundew.Base.Text;
using Sundew.Packaging.Staging;
using Sundew.Packaging.Versioning.IO;

/// <summary>
/// Reads and writes the stage file, which carries the result of stage matching from the stage step to the version step.
/// The file contains no API keys.
/// </summary>
public static class StageFile
{
    /// <summary>
    /// The schema version written and accepted.
    /// </summary>
    public const int SchemaVersion = 1;

    private static readonly Regex PrereleaseIdentifierReplacement = new(@"[^0-9A-Za-z-\.]");
    private static readonly StageFileJsonContext JsonContext = new(new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });

    /// <summary>
    /// Creates the stage file content for the specified selected stage.
    /// </summary>
    /// <param name="selectedStage">The selected stage.</param>
    /// <returns>The stage file content.</returns>
    public static StageFileContent Create(SelectedStage selectedStage)
    {
        return new StageFileContent
        {
            Schema = SchemaVersion,
            Stage = selectedStage.StageName,
            VersionStage = selectedStage.VersionStageName,
            BuildPromotion = selectedStage.BuildPromotion.ToString().Uncapitalize(),
            IsStable = selectedStage.IsStableRelease,
            HotfixBranch = selectedStage.IsHotfixBranch,
            Prefix = selectedStage.PackagePrefix,
            Postfix = selectedStage.PackagePostfix,
            FeedSource = selectedStage.FeedSource,
            AdditionalFeedSources = selectedStage.AdditionalFeedSources ?? Array.Empty<string>(),
            PushSource = selectedStage.PushSource,
            SymbolsPushSource = selectedStage.SymbolsPushSource,
            Properties = selectedStage.Properties ?? new Dictionary<string, string>(),
        };
    }

    /// <summary>
    /// Writes the stage file, creating its directory if needed.
    /// </summary>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="filePath">The full file path.</param>
    /// <param name="content">The content.</param>
    public static void Write(IFileSystem fileSystem, string filePath, StageFileContent content)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !fileSystem.DirectoryExists(directory))
        {
            fileSystem.CreateDirectory(directory);
        }

        fileSystem.WriteAllText(filePath, JsonSerializer.Serialize(content, JsonContext.StageFileContent));
    }

    /// <summary>
    /// Reads the stage file.
    /// </summary>
    /// <param name="fileSystem">The file system.</param>
    /// <param name="filePath">The file path.</param>
    /// <param name="content">The content, if the file could be read.</param>
    /// <param name="error">The error, if the file could not be read.</param>
    /// <returns><c>true</c>, if the file was read, otherwise <c>false</c>.</returns>
    public static bool TryRead(IFileSystem fileSystem, string filePath, out StageFileContent content, out string error)
    {
        content = new StageFileContent();
        if (!fileSystem.FileExists(filePath))
        {
            error = $"The stage file {filePath} does not exist. It is written by: spt stage --stage-file <path>.";
            return false;
        }

        StageFileContent? readContent;
        try
        {
            readContent = JsonSerializer.Deserialize(fileSystem.ReadAllText(filePath), JsonContext.StageFileContent);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = $"The stage file {filePath} could not be read: {exception.Message}";
            return false;
        }

        if (readContent == null)
        {
            error = $"The stage file {filePath} is empty.";
            return false;
        }

        if (readContent.Schema != SchemaVersion)
        {
            error = $"The stage file {filePath} has schema {readContent.Schema}, but schema {SchemaVersion} is required.";
            return false;
        }

        if (readContent.Stage.IsNullOrEmpty())
        {
            error = $"The stage file {filePath} does not contain a stage.";
            return false;
        }

        if (!Enum.TryParse<BuildPromotion>(readContent.BuildPromotion, true, out _))
        {
            error = $"The stage file {filePath} contains an unknown build promotion: {readContent.BuildPromotion}.";
            return false;
        }

        content = readContent;
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Creates the selected stage described by the stage file content. No stage is matched again: whether the build is on a hotfix branch also comes from the file.
    /// The prefix and postfix are made valid in a prerelease label (see <see cref="SanitizePrereleaseIdentifier"/>), so a custom prerelease format gives a valid version too.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="prereleaseFormat">The prerelease format.</param>
    /// <param name="prereleasePrefix">The prerelease prefix, overriding the prefix of the file when not null or empty.</param>
    /// <param name="prereleasePostfix">The prerelease postfix, overriding the postfix of the file when not null or empty.</param>
    /// <returns>The selected stage.</returns>
    public static SelectedStage ToSelectedStage(StageFileContent content, string? prereleaseFormat, string? prereleasePrefix, string? prereleasePostfix)
    {
        var stageName = content.Stage;
        var versionStageName = content.VersionStage.IsNullOrEmpty() ? stageName : content.VersionStage;
        var buildPromotion = Enum.TryParse<BuildPromotion>(content.BuildPromotion, true, out var parsedBuildPromotion) ? parsedBuildPromotion : BuildPromotion.None;
        var stage = new Stage(
            null,
            content.PushSource ?? string.Empty,
            null,
            content.SymbolsPushSource,
            null,
            stageName,
            versionStageName,
            content.IsStable,
            content.FeedSource ?? string.Empty,
            prereleaseFormat.IsNullOrEmpty() ? null : prereleaseFormat,
            content.AdditionalFeedSources ?? Array.Empty<string>(),
            content.Properties ?? new Dictionary<string, string>(),
            true,
            buildPromotion);
        return new SelectedStage(
            stage,
            SanitizePrereleaseIdentifier(prereleasePrefix.IsNullOrEmpty() ? content.Prefix : prereleasePrefix),
            SanitizePrereleaseIdentifier(prereleasePostfix.IsNullOrEmpty() ? content.Postfix : prereleasePostfix))
        {
            IsHotfixBranch = content.HotfixBranch,
        };
    }

    /// <summary>
    /// Replaces the characters that are not valid in a prerelease label (other than letters, digits, - and .) with -,
    /// as the default prerelease format of stage-build does, so feature/(?&lt;Postfix&gt;.+) on feature/login/form gives login-form.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The sanitized value.</returns>
    public static string SanitizePrereleaseIdentifier(string? value)
    {
        return value.IsNullOrEmpty() ? string.Empty : PrereleaseIdentifierReplacement.Replace(value, "-");
    }
}

/// <summary>
/// The content of a stage file.
/// </summary>
public sealed class StageFileContent
{
    /// <summary>
    /// Gets the schema version.
    /// </summary>
    public int Schema { get; init; }

    /// <summary>
    /// Gets the stage name.
    /// </summary>
    public string Stage { get; init; } = string.Empty;

    /// <summary>
    /// Gets the version stage name.
    /// </summary>
    public string VersionStage { get; init; } = string.Empty;

    /// <summary>
    /// Gets the build promotion (none or promoted).
    /// </summary>
    public string BuildPromotion { get; init; } = "none";

    /// <summary>
    /// Gets a value indicating whether the stage builds a stable version.
    /// </summary>
    public bool IsStable { get; init; }

    /// <summary>
    /// Gets a value indicating whether the build is on a hotfix branch: the <c>Hotfix</c> group of the selected stage's pattern took part in the match.
    /// Optional (<c>false</c> when absent), so the schema stays 1 and older readers ignore it.
    /// </summary>
    public bool HotfixBranch { get; init; }

    /// <summary>
    /// Gets the prerelease prefix.
    /// </summary>
    public string Prefix { get; init; } = string.Empty;

    /// <summary>
    /// Gets the prerelease postfix.
    /// </summary>
    public string Postfix { get; init; } = string.Empty;

    /// <summary>
    /// Gets the feed source.
    /// </summary>
    public string? FeedSource { get; init; }

    /// <summary>
    /// Gets the additional feed sources.
    /// </summary>
    public IReadOnlyList<string>? AdditionalFeedSources { get; init; }

    /// <summary>
    /// Gets the push source.
    /// </summary>
    public string? PushSource { get; init; }

    /// <summary>
    /// Gets the symbols push source.
    /// </summary>
    public string? SymbolsPushSource { get; init; }

    /// <summary>
    /// Gets the stage properties.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Properties { get; init; }
}

/// <summary>
/// The JSON serializer context for the stage file.
/// </summary>
[JsonSerializable(typeof(StageFileContent))]
internal sealed partial class StageFileJsonContext : JsonSerializerContext
{
}
