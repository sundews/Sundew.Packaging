// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseHistoryCache.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using global::NuGet.Versioning;

/// <summary>
/// Reads and writes a release history with its cache key to a small text file.
/// </summary>
public static class GitReleaseHistoryCache
{
    private const string Header = "spp-release-history 3";
    private const string KeyPrefix = "key=";
    private const string BasePrefix = "base=";
    private const string UnmergedPrefix = "unmerged";
    private const string TakenPrefix = "taken";
    private const string ReservedPrefix = "reserved";
    private const string PendingPrefix = "pending";
    private const string LinePrefix = "line=";
    private const char Separator = '\u001f';
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    /// <summary>
    /// Tries to read the release history for the key.
    /// </summary>
    /// <param name="filePath">The file path.</param>
    /// <param name="key">The cache key.</param>
    /// <param name="gitReleaseHistory">The release history.</param>
    /// <returns><c>true</c>, if the file exists, can be read and has the key, otherwise <c>false</c>.</returns>
    public static bool TryRead(string filePath, string key, [NotNullWhen(true)] out GitReleaseHistory? gitReleaseHistory)
    {
        gitReleaseHistory = null;
        try
        {
            if (!File.Exists(filePath))
            {
                return false;
            }

            var lines = File.ReadAllLines(filePath, Utf8);
            if (lines.Length < 7
                || lines[0] != Header
                || lines[1] != KeyPrefix + key
                || !lines[2].StartsWith(BasePrefix, StringComparison.Ordinal)
                || !lines[3].StartsWith(UnmergedPrefix, StringComparison.Ordinal)
                || !lines[4].StartsWith(TakenPrefix, StringComparison.Ordinal)
                || !lines[5].StartsWith(ReservedPrefix, StringComparison.Ordinal)
                || !lines[6].StartsWith(PendingPrefix, StringComparison.Ordinal))
            {
                return false;
            }

            NuGetVersion? baseVersion = null;
            var baseText = lines[2].Substring(BasePrefix.Length);
            if (baseText.Length > 0 && !NuGetVersion.TryParse(baseText, out baseVersion))
            {
                return false;
            }

            var unmergedReleases = new List<UnmergedRelease>();
            foreach (var unmergedReleaseText in GetNotes(lines[3], UnmergedPrefix.Length))
            {
                var parts = unmergedReleaseText.Split(' ');
                if (parts.Length != 3 || !NuGetVersion.TryParse(parts[0], out var unmergedVersion) || (parts[2] != "0" && parts[2] != "1"))
                {
                    return false;
                }

                unmergedReleases.Add(new UnmergedRelease(unmergedVersion, parts[1], parts[2] == "1"));
            }

            if (!TryGetVersions(lines[4], TakenPrefix.Length, out var takenVersions) || !TryGetVersions(lines[5], ReservedPrefix.Length, out var reservedVersions))
            {
                return false;
            }

            var pendingNotes = GetNotes(lines[6], PendingPrefix.Length);
            var releasedLines = new List<ReleaseNotesLine>();
            for (var index = 7; index < lines.Length; index++)
            {
                var line = lines[index];
                if (line.Length == 0)
                {
                    continue;
                }

                if (!line.StartsWith(LinePrefix, StringComparison.Ordinal))
                {
                    return false;
                }

                var separatorIndex = line.IndexOf(Separator);
                var versionText = separatorIndex < 0 ? line.Substring(LinePrefix.Length) : line.Substring(LinePrefix.Length, separatorIndex - LinePrefix.Length);
                var parts = versionText.Split('.');
                if (parts.Length != 2
                    || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major)
                    || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor))
                {
                    return false;
                }

                releasedLines.Add(new ReleaseNotesLine(major, minor, separatorIndex < 0 ? Array.Empty<string>() : GetNotes(line, separatorIndex)));
            }

            gitReleaseHistory = new GitReleaseHistory(baseVersion, pendingNotes, releasedLines, unmergedReleases, takenVersions, reservedVersions);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Writes the release history with the key. Failures are ignored, since the cache is only an optimization (e.g. two inner builds writing at the same time).
    /// </summary>
    /// <param name="filePath">The file path.</param>
    /// <param name="key">The cache key.</param>
    /// <param name="gitReleaseHistory">The release history.</param>
    /// <returns><c>true</c>, if the file was written, otherwise <c>false</c>.</returns>
    public static bool TryWrite(string filePath, string key, GitReleaseHistory gitReleaseHistory)
    {
        var stringBuilder = new StringBuilder();
        stringBuilder.Append(Header).Append('\n');
        stringBuilder.Append(KeyPrefix).Append(key).Append('\n');
        stringBuilder.Append(BasePrefix).Append(gitReleaseHistory.BaseVersion?.ToNormalizedString() ?? string.Empty).Append('\n');
        stringBuilder.Append(UnmergedPrefix);
        AppendNotes(stringBuilder, gitReleaseHistory.UnmergedReleases.Select(x => $"{x.Version.ToFullString()} {x.Commit} {(x.ContainsHead ? "1" : "0")}"));
        stringBuilder.Append('\n');
        stringBuilder.Append(TakenPrefix);
        AppendNotes(stringBuilder, gitReleaseHistory.TakenVersions.Select(x => x.ToFullString()));
        stringBuilder.Append('\n');
        stringBuilder.Append(ReservedPrefix);
        AppendNotes(stringBuilder, gitReleaseHistory.ReservedVersions.Select(x => x.ToFullString()));
        stringBuilder.Append('\n');
        stringBuilder.Append(PendingPrefix);
        AppendNotes(stringBuilder, gitReleaseHistory.PendingNotes);
        stringBuilder.Append('\n');
        foreach (var releasedLine in gitReleaseHistory.ReleasedLines)
        {
            stringBuilder.Append(LinePrefix).Append(releasedLine.Major.ToString(CultureInfo.InvariantCulture)).Append('.').Append(releasedLine.Minor.ToString(CultureInfo.InvariantCulture));
            AppendNotes(stringBuilder, releasedLine.Notes);
            stringBuilder.Append('\n');
        }

        var temporaryFilePath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (directory != null)
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(temporaryFilePath, stringBuilder.ToString(), Utf8);
            if (File.Exists(filePath))
            {
                File.Replace(temporaryFilePath, filePath, null);
            }
            else
            {
                File.Move(temporaryFilePath, filePath);
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            TryDelete(temporaryFilePath);
            return false;
        }
    }

    private static void AppendNotes(StringBuilder stringBuilder, IEnumerable<string> notes)
    {
        foreach (var note in notes)
        {
            stringBuilder.Append(Separator).Append(note.Replace('\r', ' ').Replace('\n', ' ').Replace(Separator, ' '));
        }
    }

    private static IReadOnlyList<string> GetNotes(string line, int startIndex)
    {
        return line.Length <= startIndex ? Array.Empty<string>() : line.Substring(startIndex + 1).Split(Separator).ToList();
    }

    private static bool TryGetVersions(string line, int startIndex, out IReadOnlyList<NuGetVersion> versions)
    {
        var parsedVersions = new List<NuGetVersion>();
        versions = parsedVersions;
        foreach (var versionText in GetNotes(line, startIndex))
        {
            if (!NuGetVersion.TryParse(versionText, out var version))
            {
                return false;
            }

            parsedVersions.Add(version);
        }

        return true;
    }

    private static void TryDelete(string filePath)
    {
        try
        {
            File.Delete(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
