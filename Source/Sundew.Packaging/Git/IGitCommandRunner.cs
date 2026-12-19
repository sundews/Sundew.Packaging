// --------------------------------------------------------------------------------------------------------------------
// <copyright file="IGitCommandRunner.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Git;

using System.Collections.Generic;
using Sundew.Base;

/// <summary>
/// Runs git.
/// </summary>
public interface IGitCommandRunner
{
    /// <summary>
    /// Runs git with the specified arguments.
    /// </summary>
    /// <param name="workingDirectory">The working directory.</param>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The standard output, or an error message when git could not be started, timed out or exited with a non-zero exit code.</returns>
    R<string, string> Run(string workingDirectory, IReadOnlyList<string> arguments);
}
