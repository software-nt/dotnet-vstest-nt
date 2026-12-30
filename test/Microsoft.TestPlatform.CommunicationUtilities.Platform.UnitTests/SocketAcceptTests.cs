// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.VisualStudio.TestPlatform.CommunicationUtilities;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Microsoft.TestPlatform.CommunicationUtilities.PlatformTests;

[TestClass]
public class SocketAcceptTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AcceptedClientSupportsSynchronousFrames(bool useLegacyWorker)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            Task<TcpClient> accepting = useLegacyWorker
                ? SocketAccept.AcceptWithoutCompletionPortsAsync(listener)
                : SocketAccept.AcceptTcpClientAsync(listener);
            using var client = new TcpClient();
            client.Connect((IPEndPoint)listener.LocalEndpoint);
            await AssertCompletes(accepting);
            using var accepted = await accepting;
            accepted.ReceiveTimeout = (int)TestTimeout.TotalMilliseconds;
            accepted.SendTimeout = (int)TestTimeout.TotalMilliseconds;
            client.ReceiveTimeout = (int)TestTimeout.TotalMilliseconds;
            client.SendTimeout = (int)TestTimeout.TotalMilliseconds;

            Assert.IsTrue(accepted.Client.Blocking);
            using var writer = new BinaryWriter(client.GetStream(), Encoding.UTF8, true);
            using var reader = new BinaryReader(accepted.GetStream(), Encoding.UTF8, true);
            writer.Write("accepted-client-\u03b2");
            writer.Flush();
            Assert.AreEqual("accepted-client-\u03b2", reader.ReadString());
        }
        finally
        {
            listener.Stop();
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StoppingListenerCompletesPendingLegacyAccept(bool waitForWorker)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            Task<TcpClient> accepting = SocketAccept.AcceptWithoutCompletionPortsAsync(listener);
            if (waitForWorker)
            {
                Assert.IsTrue(SpinWait.SpinUntil(() => !listener.Server.Blocking || accepting.IsCompleted, TestTimeout));
                Assert.IsFalse(accepting.IsCompleted);
            }

            listener.Stop();
            await AssertCompletes(accepting);
            Exception error = await Assert.ThrowsAsync<Exception>(() => accepting);
            Assert.IsTrue(error is SocketException or ObjectDisposedException or InvalidOperationException);
        }
        finally
        {
            listener.Stop();
        }
    }

    private static async Task AssertCompletes(Task operation)
    {
        Task completed = await Task.WhenAny(operation, Task.Delay(TestTimeout));
        Assert.AreSame(operation, completed, "The accept worker did not finish within the bounded wait.");
    }
}
