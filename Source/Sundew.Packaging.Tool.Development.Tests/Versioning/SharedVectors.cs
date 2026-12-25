// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SharedVectors.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Tool.Development.Tests.Versioning;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using global::NuGet.Versioning;

/// <summary>
/// Reads the test cases that SPP shares with Versioneer (see Spec/README.md), which has its own copy of the versioning logic.
/// </summary>
internal static class SharedVectors
{
    public const string TestVectors = "test-vectors.json";
    public const string BumpVectors = "bump-vectors.json";

    public static IReadOnlyList<string> GetIds(string fileName)
    {
        using var document = Load(fileName);
        return document.RootElement.GetProperty("cases").EnumerateArray().Select(x => x.GetProperty("id").GetString()!).ToList();
    }

    public static (JsonElement Case, DateTime BuildDateTime) Get(string fileName, string id)
    {
        using var document = Load(fileName);
        var vector = document.RootElement.GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("id").GetString() == id).Clone();
        return (vector, document.RootElement.GetProperty("buildDateTime").GetDateTime().ToUniversalTime());
    }

    public static string? GetText(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) ? value.GetString() : null;
    }

    public static IReadOnlyList<NuGetVersion> GetVersions(JsonElement element, string name)
    {
        return element.GetProperty(name).EnumerateArray().Select(x => NuGetVersion.Parse(x.GetString()!)).ToList();
    }

    public static int GetFormatVersion(string fileName)
    {
        using var document = Load(fileName);
        return document.RootElement.GetProperty("formatVersion").GetInt32();
    }

    private static JsonDocument Load(string fileName)
    {
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Spec", fileName)));
    }
}
