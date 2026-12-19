// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitRepository.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.IO;
using System.Text.RegularExpressions;

/// <summary>
/// The folders of a git repository, found by reading files only (no git process).
/// </summary>
public sealed class GitRepository
{
    private const string DotGit = ".git";
    private const string GitDirPrefix = "gitdir:";
    private const string Head = "HEAD";
    private const string CommonDir = "commondir";
    private const string Reftable = "reftable";
    private const string Config = "config";
    private const string Shallow = "shallow";
    private static readonly Regex RefStorageReftable = new(@"^\s*refstorage\s*=\s*reftable\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);

    private GitRepository(string workTreeRoot, string? gitDirectory, string? commonDirectory, bool usesReftable)
    {
        this.WorkTreeRoot = workTreeRoot;
        this.GitDirectory = gitDirectory;
        this.CommonDirectory = commonDirectory;
        this.UsesReftable = usesReftable;
    }

    /// <summary>
    /// Gets the root of the work tree (the folder that contains .git).
    /// </summary>
    public string WorkTreeRoot { get; }

    /// <summary>
    /// Gets the git directory (the folder with HEAD), or <c>null</c> when the .git file could not be read.
    /// </summary>
    public string? GitDirectory { get; }

    /// <summary>
    /// Gets the common directory (the folder with the refs, packed-refs and config, which differs from <see cref="GitDirectory"/> in a linked work tree), or <c>null</c> when unknown.
    /// </summary>
    public string? CommonDirectory { get; }

    /// <summary>
    /// Gets a value indicating whether the repository stores its references in a reftable.
    /// </summary>
    public bool UsesReftable { get; }

    /// <summary>
    /// Gets a value indicating whether the references can be read from files, so a result based on them can be cached.
    /// </summary>
    public bool CanReadReferences => this.GitDirectory != null && this.CommonDirectory != null && !this.UsesReftable;

    /// <summary>
    /// Gets a value indicating whether the repository is a shallow clone.
    /// </summary>
    public bool IsShallow => this.CommonDirectory != null && File.Exists(Path.Combine(this.CommonDirectory, Shallow));

    /// <summary>
    /// Finds the repository that contains the specified directory: the nearest .git folder (with a HEAD file) or .git file (a linked work tree or a submodule) above it.
    /// A .git file is followed through its gitdir: line, and the common directory through the commondir file.
    /// </summary>
    /// <param name="directory">The directory to start from.</param>
    /// <returns>The repository, or <c>null</c> when the directory is not in a repository.</returns>
    public static GitRepository? Find(string directory)
    {
        var current = new DirectoryInfo(Path.GetFullPath(directory));
        while (current != null)
        {
            var dotGitPath = Path.Combine(current.FullName, DotGit);
            if (Directory.Exists(dotGitPath))
            {
                if (File.Exists(Path.Combine(dotGitPath, Head)))
                {
                    return Create(current.FullName, dotGitPath);
                }
            }
            else if (File.Exists(dotGitPath))
            {
                return Create(current.FullName, ReadGitDirFile(dotGitPath, current.FullName));
            }

            current = current.Parent;
        }

        return null;
    }

    private static GitRepository Create(string workTreeRoot, string? gitDirectory)
    {
        if (gitDirectory == null || !File.Exists(Path.Combine(gitDirectory, Head)))
        {
            return new GitRepository(workTreeRoot, null, null, false);
        }

        var commonDirectory = gitDirectory;
        var commonDirFilePath = Path.Combine(gitDirectory, CommonDir);
        if (File.Exists(commonDirFilePath))
        {
            var commonDirText = File.ReadAllText(commonDirFilePath).Trim();
            if (commonDirText.Length == 0)
            {
                return new GitRepository(workTreeRoot, gitDirectory, null, false);
            }

            commonDirectory = Path.GetFullPath(Path.Combine(gitDirectory, commonDirText));
        }

        return new GitRepository(workTreeRoot, gitDirectory, commonDirectory, UsesReftableStorage(gitDirectory, commonDirectory));
    }

    private static string? ReadGitDirFile(string dotGitFilePath, string workTreeRoot)
    {
        var text = File.ReadAllText(dotGitFilePath).Trim();
        if (!text.StartsWith(GitDirPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var gitDirText = text.Substring(GitDirPrefix.Length).Trim();
        return gitDirText.Length == 0 ? null : Path.GetFullPath(Path.Combine(workTreeRoot, gitDirText));
    }

    private static bool UsesReftableStorage(string gitDirectory, string commonDirectory)
    {
        if (Directory.Exists(Path.Combine(commonDirectory, Reftable)) || Directory.Exists(Path.Combine(gitDirectory, Reftable)))
        {
            return true;
        }

        var configPath = Path.Combine(commonDirectory, Config);
        return File.Exists(configPath) && RefStorageReftable.IsMatch(File.ReadAllText(configPath));
    }
}
