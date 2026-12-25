// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseTagFormat.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using global::NuGet.Versioning;
using Sundew.Base;

/// <summary>
/// The format of the git tags that mark releases, e.g. <c>v.{Version}</c>, and the prefix of the pending markers that reserve a release before its tag exists.
/// </summary>
/// <remarks>
/// A pending marker is a git reference that Versioneer makes when it allocates a stable version, and removes when the release is tagged: the marker prefix followed by the name of the tag to come,
/// e.g. <c>refs/versioneer/pending/v.1.3.20</c>.
/// </remarks>
public sealed class ReleaseTagFormat
{
    /// <summary>
    /// The default format.
    /// </summary>
    public const string Default = "v.{Version}";

    /// <summary>
    /// The placeholder of the version in a format.
    /// </summary>
    public const string VersionPlaceholder = "{Version}";

    /// <summary>
    /// The default prefix of the pending markers.
    /// </summary>
    public const string DefaultMarkerPrefix = "refs/versioneer/pending/";

    /// <summary>
    /// The text that says what a valid marker prefix is.
    /// </summary>
    public const string ValidMarkerPrefixText = "a folder below refs/ that ends with /, e.g. " + DefaultMarkerPrefix + ", without white space, glob characters, .. or :, and not in refs/tags/, refs/heads/, refs/remotes/, refs/worktree/, refs/bisect/ or refs/rewritten/";

    private const string GlobCharacters = "*?[\\";
    private const string ForbiddenMarkerPrefixCharacters = GlobCharacters + "~^:";
    private const string RefsPrefix = "refs/";
    private static readonly string[] ForbiddenMarkerPrefixTexts = { "..", "//", "@{", "/." };

    // Tags, branches and remote branches are not markers. The last three belong to one work tree, so they are not in the common directory, where the cache key and the build inputs look for markers.
    private static readonly string[] ForbiddenMarkerNamespaces = { "refs/tags/", "refs/heads/", "refs/remotes/", "refs/worktree/", "refs/bisect/", "refs/rewritten/" };

    private ReleaseTagFormat(string format, string prefix, string suffix, string markerPrefix)
    {
        this.Format = format;
        this.Prefix = prefix;
        this.Suffix = suffix;
        this.Glob = prefix + "*" + suffix;
        this.MarkerPrefix = markerPrefix;
        this.MarkerGlob = markerPrefix + this.Glob;
    }

    /// <summary>
    /// Gets the format.
    /// </summary>
    public string Format { get; }

    /// <summary>
    /// Gets the text before the version.
    /// </summary>
    public string Prefix { get; }

    /// <summary>
    /// Gets the text after the version.
    /// </summary>
    public string Suffix { get; }

    /// <summary>
    /// Gets the glob that lists the tags of the format (the format with the version replaced by <c>*</c>).
    /// </summary>
    public string Glob { get; }

    /// <summary>
    /// Gets the prefix of the pending markers, e.g. <c>refs/versioneer/pending/</c>.
    /// </summary>
    public string MarkerPrefix { get; }

    /// <summary>
    /// Gets the glob that lists the pending markers of the format: the marker prefix followed by <see cref="Glob"/>.
    /// </summary>
    public string MarkerGlob { get; }

    /// <summary>
    /// Creates a release tag format.
    /// The format must contain <c>{Version}</c> exactly once, and no glob characters (<c>*</c>, <c>?</c>, <c>[</c>, <c>\</c>) or white space.
    /// </summary>
    /// <param name="format">The format, e.g. <c>v.{Version}</c>.</param>
    /// <param name="markerPrefix">The prefix of the pending markers (see <see cref="TryParseMarkerPrefix"/>), empty or missing for <see cref="DefaultMarkerPrefix"/>.</param>
    /// <returns>The format or an error message.</returns>
    public static R<ReleaseTagFormat, string> Create(string? format, string? markerPrefix = null)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return R.Error("The release tag format is empty.");
        }

        var trimmedFormat = format!.Trim();
        var index = trimmedFormat.IndexOf(VersionPlaceholder, StringComparison.Ordinal);
        if (index < 0 || trimmedFormat.IndexOf(VersionPlaceholder, index + VersionPlaceholder.Length, StringComparison.Ordinal) >= 0)
        {
            return R.Error($"The release tag format must contain {VersionPlaceholder} exactly once: {trimmedFormat}");
        }

        foreach (var character in trimmedFormat)
        {
            if (char.IsWhiteSpace(character) || GlobCharacters.IndexOf(character) >= 0)
            {
                return R.Error($"The release tag format must not contain white space or any of {GlobCharacters}: {trimmedFormat}");
            }
        }

        if (!TryParseMarkerPrefix(markerPrefix, out var parsedMarkerPrefix))
        {
            return R.Error($"The release marker prefix must be {ValidMarkerPrefixText}: {markerPrefix}");
        }

        return R.Success(new ReleaseTagFormat(trimmedFormat, trimmedFormat.Substring(0, index), trimmedFormat.Substring(index + VersionPlaceholder.Length), parsedMarkerPrefix));
    }

    /// <summary>
    /// Tries to parse the prefix of the pending markers (trimmed). An empty or missing text is <see cref="DefaultMarkerPrefix"/>.
    /// The rules are those of Versioneer (<c>markerPrefix</c> in <c>versioneer.yml</c>), and the namespaces that belong to one work tree are refused too.
    /// </summary>
    /// <param name="markerPrefixText">The marker prefix text.</param>
    /// <param name="markerPrefix">The marker prefix, <see cref="DefaultMarkerPrefix"/> when the text is not valid.</param>
    /// <returns><c>true</c>, if the text is empty or a valid prefix (see <see cref="ValidMarkerPrefixText"/>), otherwise <c>false</c>.</returns>
    public static bool TryParseMarkerPrefix(string? markerPrefixText, out string markerPrefix)
    {
        markerPrefix = DefaultMarkerPrefix;
        if (string.IsNullOrWhiteSpace(markerPrefixText))
        {
            return true;
        }

        var trimmedText = markerPrefixText!.Trim();
        if (trimmedText.Length <= RefsPrefix.Length
            || !trimmedText.StartsWith(RefsPrefix, StringComparison.Ordinal)
            || !trimmedText.EndsWith("/", StringComparison.Ordinal)
            || ForbiddenMarkerNamespaces.Any(x => trimmedText.StartsWith(x, StringComparison.Ordinal))
            || ForbiddenMarkerPrefixTexts.Any(x => trimmedText.IndexOf(x, StringComparison.Ordinal) >= 0)
            || trimmedText.Any(x => char.IsWhiteSpace(x) || char.IsControl(x) || ForbiddenMarkerPrefixCharacters.IndexOf(x) >= 0))
        {
            return false;
        }

        markerPrefix = trimmedText;
        return true;
    }

    /// <summary>
    /// Tries to get the version of a tag.
    /// </summary>
    /// <param name="tagName">The tag name (without refs/tags/).</param>
    /// <param name="version">The version.</param>
    /// <returns><c>true</c>, if the tag matches the format and its version part is a version, otherwise <c>false</c>.</returns>
    public bool TryParseVersion(string tagName, [NotNullWhen(true)] out NuGetVersion? version)
    {
        version = null;
        if (tagName.Length <= this.Prefix.Length + this.Suffix.Length
            || !tagName.StartsWith(this.Prefix, StringComparison.Ordinal)
            || !tagName.EndsWith(this.Suffix, StringComparison.Ordinal))
        {
            return false;
        }

        var versionText = tagName.Substring(this.Prefix.Length, tagName.Length - this.Prefix.Length - this.Suffix.Length);
        return NuGetVersion.TryParse(versionText, out version);
    }

    /// <summary>
    /// Tries to get the version of a pending marker.
    /// </summary>
    /// <param name="refName">The full reference name, e.g. <c>refs/versioneer/pending/v.1.3.20</c>.</param>
    /// <param name="version">The version.</param>
    /// <returns><c>true</c>, if the reference is a marker of the format and its version part is a version, otherwise <c>false</c>.</returns>
    public bool TryParseMarkerVersion(string refName, [NotNullWhen(true)] out NuGetVersion? version)
    {
        version = null;
        return refName.StartsWith(this.MarkerPrefix, StringComparison.Ordinal) && this.TryParseVersion(refName.Substring(this.MarkerPrefix.Length), out version);
    }

    /// <summary>
    /// Gets the tag name of a version.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns>The tag name.</returns>
    public string GetTagName(NuGetVersion version)
    {
        return this.Prefix + version.ToNormalizedString() + this.Suffix;
    }

    /// <summary>
    /// Gets the full reference name of the pending marker of a version.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns>The reference name.</returns>
    public string GetMarkerRef(NuGetVersion version)
    {
        return this.MarkerPrefix + this.GetTagName(version);
    }

    /// <summary>
    /// Returns the format.
    /// </summary>
    /// <returns>The format.</returns>
    public override string ToString()
    {
        return this.Format;
    }
}
