// --------------------------------------------------------------------------------------------------------------------
// <copyright file="VersioningException.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning;

using System;

/// <summary>
/// Thrown when no version can be computed for a reason the user has to resolve, e.g. a hotfix whose room is already taken.
/// The message says what to do and is reported without a stack trace.
/// </summary>
public sealed class VersioningException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="VersioningException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    public VersioningException(string message)
        : base(message)
    {
    }
}
