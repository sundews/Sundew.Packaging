// --------------------------------------------------------------------------------------------------------------------
// <copyright file="GitCommandRunner.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using Sundew.Base;

/// <summary>
/// Runs git as a process.
/// </summary>
public sealed class GitCommandRunner : IGitCommandRunner
{
    private const string Git = "git";
    private readonly TimeSpan timeout;

    /// <summary>
    /// Initializes a new instance of the <see cref="GitCommandRunner"/> class.
    /// </summary>
    /// <param name="timeout">The timeout, default one minute.</param>
    public GitCommandRunner(TimeSpan? timeout = null)
    {
        this.timeout = timeout ?? TimeSpan.FromMinutes(1);
    }

    /// <summary>
    /// Runs git with the specified arguments.
    /// </summary>
    /// <param name="workingDirectory">The working directory.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The standard output, or an error message when git could not be started, timed out or exited with a non-zero exit code.</returns>
    public R<string, string> Run(string workingDirectory, IReadOnlyList<string> arguments)
    {
        var commandLine = GetCommandLine(arguments);
        var startInfo = new ProcessStartInfo(Git, commandLine)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };

        startInfo.EnvironmentVariables["GIT_TERMINAL_PROMPT"] = "0";
        startInfo.EnvironmentVariables["GIT_OPTIONAL_LOCKS"] = "0";
        Process process;
        try
        {
            process = Process.Start(startInfo) ?? throw new InvalidOperationException("git did not start.");
        }
        catch (Exception exception)
        {
            return R.Error($"git could not be started: {exception.Message}");
        }

        using (process)
        {
            process.StandardInput.Close();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit((int)this.timeout.TotalMilliseconds))
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                }

                return R.Error($"git {commandLine} timed out after {this.timeout.TotalSeconds} s.");
            }

            Task.WaitAll(outputTask, errorTask);
            if (process.ExitCode != 0)
            {
                return R.Error($"git {commandLine} failed with exit code {process.ExitCode}: {errorTask.Result.Trim()}");
            }

            return R.Success(outputTask.Result);
        }
    }

    /// <summary>
    /// Gets the command line of the arguments, quoted as the Microsoft C runtime parses them.
    /// </summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The command line.</returns>
    internal static string GetCommandLine(IReadOnlyList<string> arguments)
    {
        var stringBuilder = new StringBuilder();
        foreach (var argument in arguments)
        {
            if (stringBuilder.Length > 0)
            {
                stringBuilder.Append(' ');
            }

            AppendArgument(stringBuilder, argument);
        }

        return stringBuilder.ToString();
    }

    private static void AppendArgument(StringBuilder stringBuilder, string argument)
    {
        if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0)
        {
            stringBuilder.Append(argument);
            return;
        }

        stringBuilder.Append('"');
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            if (character == '"')
            {
                stringBuilder.Append('\\', (backslashes * 2) + 1);
            }
            else
            {
                stringBuilder.Append('\\', backslashes);
            }

            backslashes = 0;
            stringBuilder.Append(character);
        }

        stringBuilder.Append('\\', backslashes * 2);
        stringBuilder.Append('"');
    }
}
