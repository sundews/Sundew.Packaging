// --------------------------------------------------------------------------------------------------------------------
// <copyright file="PruneSimilarPackageVersionsCommand.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Internal.Commands;

using System;
using System.IO;
using global::NuGet.Versioning;
using Sundew.Packaging.Versioning.IO;
using Sundew.Packaging.Versioning.Logging;

internal class PruneSimilarPackageVersionsCommand
{
    private const string AllFiles = "*.*";
    private const string Nupkg = ".nupkg";
    private const string Snupkg = ".snupkg";
    private const string Symbols = ".symbols";
    private readonly IFileSystem fileSystem;
    private readonly ILogger logger;

    public PruneSimilarPackageVersionsCommand(IFileSystem fileSystem, ILogger logger)
    {
        this.fileSystem = fileSystem;
        this.logger = logger;
    }

    public void Prune(string packagePath, string packageId, string version)
    {
        var nuGetVersion = NuGetVersion.Parse(version);
        var packageIdPrefix = packageId + '.';
        foreach (var filePath in this.fileSystem.EnumerableFiles(Path.GetDirectoryName(packagePath), AllFiles, SearchOption.TopDirectoryOnly))
        {
            var extension = Path.GetExtension(filePath);
            var fileName = Path.GetFileNameWithoutExtension(filePath);
            if ((extension.Equals(Nupkg, StringComparison.OrdinalIgnoreCase) || extension.Equals(Snupkg, StringComparison.OrdinalIgnoreCase))
                && fileName.StartsWith(packageIdPrefix, StringComparison.OrdinalIgnoreCase)
                && IsSimilarVersion(fileName.Substring(packageIdPrefix.Length), nuGetVersion))
            {
                try
                {
                    this.fileSystem.DeleteFile(filePath);
                }
                catch (IOException e)
                {
                    this.logger.LogInfo($"Could not prune: {filePath} due to: {e}");
                }
            }
        }
    }

    /// <summary>
    /// A similar version has the same numbers (major, minor, patch and revision) but is not the same version.
    /// The version is parsed, so that 1.3.10 is not taken as similar to 1.3.1.
    /// </summary>
    private static bool IsSimilarVersion(string fileVersionText, NuGetVersion nuGetVersion)
    {
        if (fileVersionText.EndsWith(Symbols, StringComparison.OrdinalIgnoreCase))
        {
            fileVersionText = fileVersionText.Substring(0, fileVersionText.Length - Symbols.Length);
        }

        return NuGetVersion.TryParse(fileVersionText, out var fileVersion)
               && fileVersion.Version.Equals(nuGetVersion.Version)
               && !VersionComparer.Default.Equals(fileVersion, nuGetVersion);
    }
}