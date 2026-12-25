// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitTestRepository.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Git;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sundew.Packaging.Git;

/// <summary>
/// A git repository in a temporary folder for tests.
/// </summary>
public sealed class GitTestRepository : IDisposable
{
    private static readonly string[] Configuration =
    {
        "-c", "user.name=Test", "-c", "user.email=test@example.com", "-c", "commit.gpgsign=false", "-c", "tag.gpgsign=false", "-c", "init.defaultBranch=main", "-c", "core.autocrlf=false",
    };

    private readonly GitCommandRunner gitCommandRunner = new();
    private int fileCounter;

    private GitTestRepository(string rootDirectory, string directory)
    {
        this.RootDirectory = rootDirectory;
        this.Directory = directory;
    }

    public string RootDirectory { get; }

    public string Directory { get; }

    public string GitDirectory => Path.Combine(this.Directory, ".git");

    public static GitTestRepository Create(params string[] initArguments)
    {
        var rootDirectory = Path.Combine(Path.GetTempPath(), "spp-git-tests", Guid.NewGuid().ToString("N"));
        var directory = Path.Combine(rootDirectory, "repo");
        System.IO.Directory.CreateDirectory(directory);
        var repository = new GitTestRepository(rootDirectory, directory);
        repository.Git(new[] { "init", "-q" }.Concat(initArguments).ToArray());
        return repository;
    }

    public string Git(params string[] arguments)
    {
        return this.GitIn(this.Directory, arguments);
    }

    public string GitIn(string directory, params string[] arguments)
    {
        var result = this.gitCommandRunner.Run(directory, Configuration.Concat(arguments).ToList());
        if (!result.TryGet(out var output, out var error))
        {
            throw new InvalidOperationException(error);
        }

        return output.Trim();
    }

    public string Commit(string message, params string[] releaseNotes)
    {
        return this.CommitIn(this.Directory, message, releaseNotes);
    }

    public string CommitIn(string directory, string message, params string[] releaseNotes)
    {
        File.WriteAllText(Path.Combine(directory, $"file{this.fileCounter++}.txt"), message);
        this.GitIn(directory, "add", "-A");
        var fullMessage = releaseNotes.Length == 0 ? message : message + "\n\n" + string.Join("\n", releaseNotes.Select(x => "Release-Note: " + x));
        this.GitIn(directory, "commit", "-q", "-m", fullMessage);
        return this.GitIn(directory, "rev-parse", "HEAD");
    }

    public void Tag(string name, string? target = null)
    {
        var arguments = new List<string> { "tag", "-a", name, "-m", name };
        if (target != null)
        {
            arguments.Add(target);
        }

        this.Git(arguments.ToArray());
    }

    public void Mark(string tagName, string? target = null, bool isAnnotated = true, string prefix = ReleaseTagFormat.DefaultMarkerPrefix)
    {
        target ??= "HEAD";
        if (!isAnnotated)
        {
            this.Git("update-ref", prefix + tagName, target);
            return;
        }

        // vnr points a marker at a tag object. git only makes one together with a tag, so the tag is removed again.
        const string temporaryTagName = "temporary-marker";
        this.Tag(temporaryTagName, target);
        this.Git("update-ref", prefix + tagName, "refs/tags/" + temporaryTagName);
        this.Git("tag", "-d", temporaryTagName);
    }

    public void Dispose()
    {
        try
        {
            if (System.IO.Directory.Exists(this.RootDirectory))
            {
                foreach (var file in System.IO.Directory.EnumerateFiles(this.RootDirectory, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }

                System.IO.Directory.Delete(this.RootDirectory, true);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
