// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ReleaseTagFormat.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Diagnostics.CodeAnalysis;
using global::NuGet.Versioning;
using Sundew.Base;

/// <summary>
/// The format of the git tags that mark releases, e.g. <c>v.{Version}</c>.
/// </summary>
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

    private const string GlobCharacters = "*?[\\";

    private ReleaseTagFormat(string format, string prefix, string suffix)
    {
        this.Format = format;
        this.Prefix = prefix;
        this.Suffix = suffix;
        this.Glob = prefix + "*" + suffix;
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
    /// Creates a release tag format.
    /// The format must contain <c>{Version}</c> exactly once, and no glob characters (<c>*</c>, <c>?</c>, <c>[</c>, <c>\</c>) or white space.
    /// </summary>
    /// <param name="format">The format, e.g. <c>v.{Version}</c>.</param>
    /// <returns>The format or an error message.</returns>
    public static R<ReleaseTagFormat, string> Create(string? format)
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

        return R.Success(new ReleaseTagFormat(trimmedFormat, trimmedFormat.Substring(0, index), trimmedFormat.Substring(index + VersionPlaceholder.Length)));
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
    /// Gets the tag name of a version.
    /// </summary>
    /// <param name="version">The version.</param>
    /// <returns>The tag name.</returns>
    public string GetTagName(NuGetVersion version)
    {
        return this.Prefix + version.ToNormalizedString() + this.Suffix;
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
