// --------------------------------------------------------------------------------------------------------------------
// <copyright file="StandardErrorLogger.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Versioning.Logging;

using System;
using Sundew.Packaging.Versioning.Logging;

/// <summary>
/// Logs to the standard error, for verbs that write their result to the standard output.
/// </summary>
internal class StandardErrorLogger : ILogger, IStageBuildLogger
{
    public void LogError(string message)
    {
        Console.Error.WriteLine(message);
    }

    public void LogImportant(string message)
    {
        Console.Error.WriteLine(message);
    }

    public void LogInfo(string message)
    {
        Console.Error.WriteLine(message);
    }

    public void LogMessage(string message)
    {
        Console.Error.WriteLine(message);
    }

    public void LogWarning(string message)
    {
        Console.Error.WriteLine(message);
    }

    public void ReportMessage(string message)
    {
        Console.Error.WriteLine(message);
    }

    public void Exception(Exception exception)
    {
        Console.Error.WriteLine(exception.ToString());
    }
}
