// --------------------------------------------------------------------------------------------------------------------
// <copyright file="INuGetSettingsLoadCommand.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning.Commands;

/// <summary>Interface for implementing a command that loads the NuGet settings without writing anything.</summary>
public interface INuGetSettingsLoadCommand
{
    /// <summary>Loads the NuGet settings for the specified directory without creating the local source or changing a NuGet.Config.</summary>
    /// <param name="workingDirectory">The working directory.</param>
    /// <param name="localSourceName">The local source name.</param>
    /// <param name="localSource">The local source used when no source with the local source name is configured.</param>
    /// <returns>The NuGet settings.</returns>
    NuGetSettings Load(string workingDirectory, string localSourceName, string localSource);
}
