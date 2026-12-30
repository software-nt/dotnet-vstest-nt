// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Microsoft.VisualStudio.TestPlatform.CommunicationUtilities;

internal static class SocketAccept
{
    internal static Task<TcpClient> AcceptTcpClientAsync(TcpListener listener)
    {
        if (Environment.OSVersion.Platform == PlatformID.Win32Windows)
        {
            return AcceptWithoutCompletionPortsAsync(listener);
        }

        return listener.AcceptTcpClientAsync();
    }

    internal static Task<TcpClient> AcceptWithoutCompletionPortsAsync(TcpListener listener)
    {
        // Windows 95/98 have no I/O completion ports. A blocking accept also cannot
        // rely on cross-thread close to interrupt it on older Windows. Keep the
        // listener nonblocking so Stop always lets this worker leave its loop.
        return Task.Factory.StartNew(() =>
        {
            listener.Server.Blocking = false;
            while (true)
            {
                TcpClient client;
                try
                {
                    client = listener.AcceptTcpClient();
                }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.WouldBlock)
                {
                    Thread.Sleep(50);
                    continue;
                }

                try
                {
                    // The accepted socket inherits the listener's mode. VSTest's
                    // existing synchronous NetworkStream channel requires blocking I/O.
                    client.Client.Blocking = true;
                    return client;
                }
                catch
                {
                    client.Dispose();
                    throw;
                }
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning | TaskCreationOptions.DenyChildAttach,
            TaskScheduler.Default);
    }
}
