// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitReleaseFingerprint.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Computes the cache key of a release history from the files of the repository, without a git process.
/// </summary>
/// <remarks>
/// The key covers the content of HEAD, the branch it points to (its loose file or its packed-refs line), the length and last write time of packed-refs,
/// the names and last write times of the files under refs/tags and under the prefix of the pending markers, whether the repository is a shallow clone, the tag format, the marker prefix, the trailer and the version of this assembly.
/// A commit, a checkout, a fetched or deleted tag or marker, packing the references and turning a shallow clone into a full one all change it.
/// </remarks>
public static class GitReleaseFingerprint
{
    private const string Head = "HEAD";
    private const string RefPrefix = "ref:";
    private const string PackedRefs = "packed-refs";
    private const string RefsTags = "refs/tags";
    private static readonly string AssemblyIdentity = GetAssemblyIdentity();

    /// <summary>
    /// Computes the cache key.
    /// </summary>
    /// <param name="gitRepository">The git repository.</param>
    /// <param name="releaseTagFormat">The release tag format.</param>
    /// <param name="markerPrefix">The prefix of the pending markers.</param>
    /// <param name="trailer">The trailer name.</param>
    /// <returns>The key, or <c>null</c> when the references cannot be read from files (a reftable, an unreadable .git file or HEAD), so nothing may be cached.</returns>
    public static string? Compute(GitRepository gitRepository, string releaseTagFormat, string markerPrefix, string trailer)
    {
        if (!gitRepository.CanReadReferences)
        {
            return null;
        }

        var gitDirectory = gitRepository.GitDirectory!;
        var commonDirectory = gitRepository.CommonDirectory!;
        try
        {
            var stringBuilder = new StringBuilder();
            stringBuilder.Append("spp=").Append(AssemblyIdentity).Append('\n');
            stringBuilder.Append("format=").Append(releaseTagFormat).Append('\n');
            stringBuilder.Append("markerPrefix=").Append(markerPrefix).Append('\n');
            stringBuilder.Append("trailer=").Append(trailer).Append('\n');
            stringBuilder.Append("gitdir=").Append(gitDirectory).Append('\n');
            var headPath = Path.Combine(gitDirectory, Head);
            var head = File.ReadAllText(headPath).Trim();
            stringBuilder.Append("HEAD=").Append(head).Append('\n');
            var packedRefsPath = Path.Combine(commonDirectory, PackedRefs);
            var packedRefs = new FileInfo(packedRefsPath);
            if (head.StartsWith(RefPrefix, StringComparison.Ordinal))
            {
                var refName = head.Substring(RefPrefix.Length).Trim();
                if (refName.Length == 0 || refName.Contains(".."))
                {
                    return null;
                }

                var refPath = Path.Combine(refName.StartsWith("refs/heads/", StringComparison.Ordinal) ? commonDirectory : gitDirectory, refName);
                if (File.Exists(refPath))
                {
                    stringBuilder.Append("ref=").Append(File.ReadAllText(refPath).Trim()).Append('\n');
                }
                else
                {
                    var packedLine = packedRefs.Exists
                        ? File.ReadLines(packedRefsPath).FirstOrDefault(x => x.EndsWith(" " + refName, StringComparison.Ordinal))
                        : null;
                    stringBuilder.Append("packed-ref=").Append(packedLine ?? "unborn").Append('\n');
                }
            }
            else if (!IsSha(head))
            {
                return null;
            }

            stringBuilder.Append("packed-refs=");
            if (packedRefs.Exists)
            {
                stringBuilder.Append(packedRefs.Length.ToString(CultureInfo.InvariantCulture)).Append('/').Append(packedRefs.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
            }
            else
            {
                stringBuilder.Append("none");
            }

            stringBuilder.Append('\n');
            stringBuilder.Append("shallow=").Append(gitRepository.IsShallow ? "yes" : "no").Append('\n');
            AppendReferenceFiles(stringBuilder, "tag=", Path.Combine(commonDirectory, RefsTags));
            AppendReferenceFiles(stringBuilder, "marker=", Path.Combine(commonDirectory, markerPrefix.TrimEnd('/')));

            using var sha256 = SHA256.Create();
            var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(stringBuilder.ToString()));
            return string.Concat(hash.Select(x => x.ToString("x2", CultureInfo.InvariantCulture)));
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void AppendReferenceFiles(StringBuilder stringBuilder, string label, string directoryPath)
    {
        var directory = new DirectoryInfo(directoryPath);
        if (!directory.Exists)
        {
            return;
        }

        foreach (var file in directory.EnumerateFiles("*", SearchOption.AllDirectories)
                     .Select(x => (Name: x.FullName.Substring(directory.FullName.Length), Ticks: x.LastWriteTimeUtc.Ticks))
                     .OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            stringBuilder.Append(label).Append(file.Name).Append('/').Append(file.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
    }

    private static bool IsSha(string text)
    {
        return (text.Length == 40 || text.Length == 64) && text.All(x => (x >= '0' && x <= '9') || (x >= 'a' && x <= 'f'));
    }

    private static string GetAssemblyIdentity()
    {
        var assembly = typeof(GitReleaseFingerprint).Assembly;
        return $"{assembly.GetName().Version}/{assembly.ManifestModule.ModuleVersionId}";
    }
}
