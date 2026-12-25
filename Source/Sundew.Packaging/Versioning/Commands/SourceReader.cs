// --------------------------------------------------------------------------------------------------------------------
// <copyright file="SourceReader.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Versioning.Commands;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using global::NuGet.Configuration;
using Sundew.Base.Collections;

/// <summary>
/// Reads package sources and decides what a source that cannot be read means: a <see cref="VersioningException"/> or a warning.
/// </summary>
internal sealed class SourceReader
{
    /// <summary>
    /// The answers of a source that is reachable, but set up with an address that is not a feed or without the login it needs. Trying again does not change them.
    /// </summary>
    private static readonly Regex SetupErrorRegex = new(@": (?:400|401|404|405)\b");
    private readonly Logging.ILogger? logger;
    private readonly bool failOnUnreachableSource;

    /// <summary>
    /// Initializes a new instance of the <see cref="SourceReader"/> class.
    /// </summary>
    /// <param name="logger">The logger.</param>
    /// <param name="failOnUnreachableSource">if set to <c>true</c> a source that cannot be reached throws a <see cref="VersioningException"/>, otherwise it is a warning.</param>
    public SourceReader(Logging.ILogger? logger, bool failOnUnreachableSource)
    {
        this.logger = logger;
        this.failOnUnreachableSource = failOnUnreachableSource;
    }

    /// <summary>
    /// Reads the sources in parallel.
    /// </summary>
    /// <typeparam name="TResult">The type of what is read.</typeparam>
    /// <param name="packageId">The package identifier, for the messages.</param>
    /// <param name="sources">The sources.</param>
    /// <param name="readFunc">Reads one source.</param>
    /// <returns>What was read from the sources that could be read.</returns>
    /// <exception cref="VersioningException">A source could not be reached and must be.</exception>
    public async Task<IReadOnlyList<TResult>> ReadAsync<TResult>(string packageId, IReadOnlyList<PackageSource> sources, Func<PackageSource, Task<TResult>> readFunc)
    {
        var results = await sources.SelectAsync(
            Parallelism.Default,
            async packageSource =>
            {
                try
                {
                    return (Source: packageSource, Result: await readFunc(packageSource).ConfigureAwait(false), Exception: default(Exception));
                }
                catch (Exception e)
                {
                    // Nothing cancels the request, so an OperationCanceledException is a timeout: the source did not answer either.
                    return (Source: packageSource, Result: default(TResult)!, Exception: e);
                }
            }).ConfigureAwait(false);

        var readResults = new List<TResult>();
        var unreadSources = new List<string>();
        var reportedSources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (source, result, exception) in results)
        {
            if (exception == null)
            {
                readResults.Add(result);
                continue;
            }

            this.logger?.LogMessage($"SPP: Failed to retrieve version from source: {source}, with exception: {exception}");
            if (reportedSources.Contains(source.Source))
            {
                // The feed of the stage may also be a source of the NuGet.config, under another name.
                continue;
            }

            var unreadSource = $"{source.Source} ({GetReason(exception)})";
            if (this.failOnUnreachableSource && !IsSetupError(exception))
            {
                reportedSources.Add(source.Source);
                unreadSources.Add(unreadSource);
            }
            else if (source.IsEnabled)
            {
                reportedSources.Add(source.Source);
                this.logger?.LogWarning($"SPP: The versions of {packageId} could not be read from {unreadSource}. The version is determined without that source and may be too low.");
            }
        }

        if (unreadSources.Count > 0)
        {
            throw new VersioningException(
                $"The versions of {packageId} could not be read from {string.Join(", ", unreadSources)}. Without them the version could be too low, so none is determined. Try again when the source answers, or force the version.");
        }

        return readResults;
    }

    private static bool IsSetupError(Exception exception)
    {
        return GetExceptions(exception).Any(x => x is HttpRequestException && SetupErrorRegex.IsMatch(x.Message));
    }

    private static string GetReason(Exception exception)
    {
        return GetExceptions(exception)
            .Select(x => x.Message.Trim())
            .Aggregate(string.Empty, (reason, message) => reason.Contains(message) ? reason : $"{reason} {message}".Trim());
    }

    private static IEnumerable<Exception> GetExceptions(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            yield return current;
        }
    }
}