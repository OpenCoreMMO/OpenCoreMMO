using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using NeoServer.Networking.Packets.Connection;
using NeoServer.Server.Common.Contracts.Network;
using Serilog.Core;
using Xunit;

namespace NeoServer.Networking.Tests.Connections;

public class ConnectionReadTests
{
    private const int HeaderLength = 2;
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(5);

    // 1022 is the largest body the previous fixed-size read could take, so it guards the old boundary.
    [Theory]
    [InlineData(1022)]
    [InlineData(1023)]
    [InlineData(2048)]
    [InlineData(16392)]
    [Trait("Category", "EdgeCase")]
    public async Task Connection_delivers_the_whole_message_when_body_is_at_least_1022_bytes(int bodyLength)
    {
        // Arrange
        var frame = CreateFrame(HeaderLength + bodyLength);
        using var peer = await LoopbackPeer.StartAsync();

        // Act
        await peer.SendAsync(frame);
        var messages = await peer.ReceiveAsync(1);

        // Assert
        messages[0].Should().Equal(frame);
    }

    [Fact]
    [Trait("Category", "EdgeCase")]
    public async Task Connection_delivers_the_whole_message_when_size_is_one_below_the_limit()
    {
        // Arrange
        var largestAdmittedSize = (int)Connection.NETWORK_MESSAGE_MAXSIZE - 1;
        var frame = CreateFrame(largestAdmittedSize);
        using var peer = await LoopbackPeer.StartAsync();

        // Act
        await peer.SendAsync(frame);
        var messages = await peer.ReceiveAsync(1);

        // Assert
        messages[0].Should().Equal(frame);
    }

    [Fact]
    [Trait("Category", "HappyPath")]
    public async Task Connection_reads_the_next_message_when_the_previous_body_is_longer_than_1022_bytes()
    {
        // Arrange
        var longFrame = CreateFrame(HeaderLength + 3000);
        var shortFrame = CreateFrame(HeaderLength + 8);
        using var peer = await LoopbackPeer.StartAsync();

        // Act
        await peer.SendAsync(longFrame);
        await peer.SendAsync(shortFrame);
        var messages = await peer.ReceiveAsync(2);

        // Assert
        messages[1].Should().Equal(shortFrame);
    }

    [Fact]
    [Trait("Category", "ErrorCondition")]
    public async Task Connection_closes_without_processing_when_message_size_reaches_the_limit()
    {
        // Arrange
        var firstRejectedSize = (int)Connection.NETWORK_MESSAGE_MAXSIZE;
        var header = BitConverter.GetBytes((ushort)(firstRejectedSize - HeaderLength));
        using var peer = await LoopbackPeer.StartAsync();

        // Act
        await peer.SendAsync(header);
        var closed = await peer.WaitForCloseAsync();

        // Assert
        closed.Should().BeTrue("a message that does not fit the receive buffer must drop the connection");
        peer.ProcessedMessageCount.Should().Be(0);
    }

    /// <summary>
    ///     Builds a wire frame of <paramref name="frameSize" /> bytes: a little-endian length header
    ///     followed by a body filled with a repeating pattern, so truncation or shifting is detectable.
    /// </summary>
    private static byte[] CreateFrame(int frameSize)
    {
        var frame = new byte[frameSize];
        BitConverter.GetBytes((ushort)(frameSize - HeaderLength)).CopyTo(frame, 0);

        for (var i = HeaderLength; i < frameSize; i++)
        {
            frame[i] = (byte)(i % 251);
        }

        return frame;
    }

    /// <summary>
    ///     A server-side <see cref="Connection" /> wired to a real loopback client socket. Every message
    ///     the connection hands to the protocol is copied, because the receive buffer is reused.
    /// </summary>
    private sealed class LoopbackPeer(TcpListener listener, TcpClient client, Connection connection) : IDisposable
    {
        private readonly TaskCompletionSource<bool> _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly object _gate = new();
        private readonly SemaphoreSlim _messageArrived = new(0);
        private readonly List<byte[]> _messages = [];

        public int ProcessedMessageCount
        {
            get
            {
                lock (_gate)
                {
                    return _messages.Count;
                }
            }
        }

        public void Dispose()
        {
            connection.Dispose();
            client.Dispose();
            listener.Stop();
            _messageArrived.Dispose();
        }

        public static async Task<LoopbackPeer> StartAsync()
        {
            var tcpListener = new TcpListener(IPAddress.Loopback, 0);
            tcpListener.Start();

            var tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)tcpListener.LocalEndpoint).Port);

            var serverSocket = await tcpListener.AcceptSocketAsync();
            var peer = new LoopbackPeer(tcpListener, tcpClient, new Connection(serverSocket, Logger.None));
            peer.StartReading();

            return peer;
        }

        public async Task SendAsync(byte[] data)
        {
            await client.GetStream().WriteAsync(data);
        }

        public async Task<IReadOnlyList<byte[]>> ReceiveAsync(int count)
        {
            for (var received = 1; received <= count; received++)
            {
                var arrived = await _messageArrived.WaitAsync(WaitTimeout);
                arrived.Should().BeTrue("message {0} of {1} should reach the protocol", received, count);
            }

            lock (_gate)
            {
                return [.. _messages];
            }
        }

        public async Task<bool> WaitForCloseAsync()
        {
            var completed = await Task.WhenAny(_closed.Task, Task.Delay(WaitTimeout));
            return completed == _closed.Task;
        }

        private void StartReading()
        {
            connection.OnProcessEvent += CopyMessage;
            connection.OnCloseEvent += NotifyClosed;
            connection.BeginStreamRead();
        }

        private void CopyMessage(object sender, IConnectionEventArgs args)
        {
            var message = args.Connection.InMessage;
            var copy = message.Buffer.AsSpan(0, message.Length).ToArray();

            lock (_gate)
            {
                _messages.Add(copy);
            }

            _messageArrived.Release();
        }

        private void NotifyClosed(object sender, IConnectionEventArgs args)
        {
            _closed.TrySetResult(true);
        }
    }
}
