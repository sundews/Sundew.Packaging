// --------------------------------------------------------------------------------------------------------------------
// <copyright file="NuGetRetryInitializer.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Development.Tests;

using System;
using System.Runtime.CompilerServices;

/// <summary>
/// Lets NuGet try again at once instead of after a second, because the tests with failing feeds would otherwise only wait.
/// </summary>
internal static class NuGetRetryInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable("NUGET_ENHANCED_NETWORK_RETRY_DELAY_MILLISECONDS", "0");
    }
}