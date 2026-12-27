// SPDX-License-Identifier: BSD-2-Clause

using RuneUO.Game;
using RuneUO.Network;
using RuneUO.Utility;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Xunit;

namespace RuneUO.UnitTests.Network
{
    public sealed class NetClientTests : IDisposable
    {
        private readonly TcpListener _server = new(IPAddress.Loopback, 0);
        private readonly NetClient _client = new();
        private readonly List<SocketError> _disconnections = [];

        public NetClientTests()
        {
            _server.Start();
            _client.Load(ClientVersion.CV_70180, 0);
            _client.Disconnected += (_, e) => _disconnections.Add(e);
        }

        public void Dispose()
        {
            _client.Disconnect();
            _server.Stop();
        }

        [Fact]
        public void ServerThatClosesIsReportedOnceAfterItsLastData()
        {
            using (TcpClient connection = Connect())
            {
                Assert.Equal(0, _client.CollectAvailableData().Count);
                Assert.True(_client.IsConnected);

                connection.GetStream().Write([1, 2, 3]);
            }

            Assert.True(SpinWait.SpinUntil(() => _client.CollectAvailableData().Count == 3, 5000));
            Assert.Empty(_disconnections);

            Assert.True(SpinWait.SpinUntil(() => { _client.CollectAvailableData(); return _disconnections.Count != 0; }, 5000));
            _client.CollectAvailableData();

            Assert.Equal([SocketError.ConnectionReset], _disconnections);
            Assert.False(_client.IsConnected);
        }

        [Fact]
        public void ServerThatDoesNotAnswerIsReported()
        {
            int port = Port;
            _server.Stop();
            _client.Connect("127.0.0.1", (ushort) port);
            _client.CollectAvailableData();

            Assert.Equal([SocketError.ConnectionRefused], _disconnections);
        }

        [Fact]
        public void HalfPacketOfALostConnectionIsForgotten()
        {
            var world = new World();
            PacketHandlers handler = PacketHandlers.Handler;

            Connect().Dispose();
            handler.ParsePackets(_client, world, [0xBF]);

            // After the old 0xBF these bytes would be a malformed length, which closes the connection.
            using TcpClient connection = Connect();
            handler.ParsePackets(_client, world, [0x00, 0x01]);

            Assert.True(_client.IsConnected);
            handler.ClearReceived();
        }

        private int Port => ((IPEndPoint) _server.LocalEndpoint).Port;

        private TcpClient Connect()
        {
            _client.Connect("127.0.0.1", (ushort) Port);

            return _server.AcceptTcpClient();
        }
    }
}
