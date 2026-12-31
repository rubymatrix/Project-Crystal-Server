/*
===========================================================================
Copyright (C) 2019-2026 Project Crystal Dev Team

This file is part of Project Crystal Server.

Project Crystal Server is free software: you can redistribute it and/or modify
it under the terms of the GNU Affero General Public License as published by
the Free Software Foundation, either version 3 of the License, or
(at your option) any later version.

Project Crystal Server is distributed in the hope that it will be useful,
but WITHOUT ANY WARRANTY; without even the implied warranty of
MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
GNU Affero General Public License for more details.

You should have received a copy of the GNU Affero General Public License
along with Project Crystal Server. If not, see <https://www.gnu.org/licenses/>.
===========================================================================
*/

using Crystal.FrontMissionOnline.Network.UdpNet;
using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Crystal.FrontMissionOnline
{
    // A UDP port that players are sent to by the login server.
    class UdpServer
    {
        private readonly string Name;
        private readonly ushort Port;

        // Players the login server has sent here, by FMO ID.
        private readonly ConcurrentDictionary<uint, UdpSession> Sessions = new();

        public UdpServer(string name, ushort port)
        {
            Name = name;
            Port = port;
        }

        // Starts the player's session over.
        public void Expect(uint fmoId, UdpSession session) => Sessions[fmoId] = session;

        public UdpSession Find(uint fmoId) => Sessions.TryGetValue(fmoId, out UdpSession session) ? session : null;

        public void Start()
        {
            Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.Bind(new IPEndPoint(IPAddress.Any, Port));
            Program.Log.Info($"{Name} server is on UDP {Port}...");
            new Thread(() => MainLoop(socket)) { IsBackground = true }.Start();
        }

        private void MainLoop(Socket socket)
        {
            byte[] buffer = new byte[4096];
            while (true)
            {
                EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                try
                {
                    int size = socket.ReceiveFrom(buffer, ref sender);

                    // The FMO ID at the start is not encrypted.
                    if (size < 4 || !Sessions.TryGetValue(BitConverter.ToUInt32(buffer), out UdpSession session))
                        continue;

                    byte[] answer = session.Update(buffer[..size]);
                    if (answer != null)
                        socket.SendTo(answer, sender);
                    else
                        Program.Log.Info($"{sender} sent a {Name} packet that could not be read.");
                }
                catch (SocketException)
                {
                    // Windows reports a player who went away as an error on the next read.
                }
                catch (Exception e)
                {
                    Program.Log.Error(e, $"Could not handle a {Name} packet from {sender}.");
                }
            }
        }
    }
}
