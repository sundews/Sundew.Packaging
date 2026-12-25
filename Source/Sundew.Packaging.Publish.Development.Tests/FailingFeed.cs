// --------------------------------------------------------------------------------------------------------------------
// <copyright file="FailingFeed.cs" company="Sundews">
// Copyright (c) Sundews. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>
// --------------------------------------------------------------------------------------------------------------------

namespace Sundew.Packaging.Publish.Development.Tests;

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using global::NuGet.Configuration;

/// <summary>
/// A feed on this machine that answers every request with the same status.
/// </summary>
internal sealed class FailingFeed : IDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);

    public FailingFeed(string status)
    {
        this.listener.Start();
        this.Source = new PackageSource($"http://127.0.0.1:{((IPEndPoint)this.listener.LocalEndpoint).Port}/v3/index.json");
        _ = this.AnswerAsync(status);
    }

    public PackageSource Source { get; }

    public void Dispose()
    {
        this.listener.Stop();
    }

    private async Task AnswerAsync(string status)
    {
        while (true)
        {
            try
            {
                using var client = await this.listener.AcceptTcpClientAsync();
                var stream = client.GetStream();
                using var reader = new StreamReader(stream);
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync()))
                {
                    // Skips the request line and the headers.
                }

                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"));
            }
            catch (IOException)
            {
                // The client went away.
            }
            catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }
        }
    }
}