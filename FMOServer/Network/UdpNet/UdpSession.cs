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

using Crystal.Common;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Text;

namespace Crystal.FrontMissionOnline.Network.UdpNet
{
    // One player on a map server. The lobby map and the battle map use the same connection.
    abstract class UdpSession
    {
        private const int MAX_PACKET_SIZE = 1400;

        protected readonly Character Character;
        private readonly FmoBlowfish Cipher;

        // Commands stay here until the game confirms them, and are sent again with every packet.
        private readonly List<UdpCommand> Unconfirmed = new();
        private ushort FirstUnconfirmed;
        private ushort? NextFromGame;

        // Set once the player has left, so a battle is not ended twice.
        public bool HasLeft { get; protected set; }

        protected UdpSession(Character character, IPEndPoint mapServer, string keySuffix)
        {
            Character = character;

            // The game builds the same key from its FMO ID and the map server address it was given.
            // It reads the port and address low byte first, although they are sent high byte first.
            uint address = BinaryPrimitives.ReadUInt32LittleEndian(mapServer.Address.MapToIPv4().GetAddressBytes());
            ushort port = BinaryPrimitives.ReverseEndianness((ushort)mapServer.Port);
            uint number = unchecked(character.FmoId + port + address);
            byte[] key = Encoding.ASCII.GetBytes($"{number:x}{keySuffix}");
            Cipher = new FmoBlowfish(key, key.Length);
        }

        // Handles one packet and returns the answer, or null when the packet is not valid.
        public byte[] Update(byte[] data)
        {
            lock (Unconfirmed)
                return UpdateLocked(data);
        }

        private byte[] UpdateLocked(byte[] data)
        {
            UdpPacket packet = UdpPacket.Read(Cipher, data);
            if (packet == null)
                return null;

            int confirmed = UdpPacket.SequenceDistance(FirstUnconfirmed, packet.Header.AckedSeq);
            if (confirmed <= Unconfirmed.Count)
            {
                Unconfirmed.RemoveRange(0, confirmed);
                FirstUnconfirmed = packet.Header.AckedSeq;
            }

            // The game repeats commands until they are confirmed, so skip the ones already handled.
            NextFromGame ??= packet.Header.StartSeq;
            ushort sequence = packet.Header.StartSeq;
            foreach (UdpCommand command in packet.Commands)
            {
                if (sequence == NextFromGame)
                {
                    HandleCommand(command);
                    NextFromGame = UdpPacket.SequenceAdd(sequence, 1);
                }
                sequence = UdpPacket.SequenceAdd(sequence, 1);
            }

            List<UdpCommand> toSend = new();
            int size = UdpPacket.HEADER_SIZE;
            foreach (UdpCommand command in Unconfirmed)
            {
                size += 0x10 + command.Data.Length;
                if (size > MAX_PACKET_SIZE)
                    break;
                toSend.Add(command);
            }
            return UdpPacket.Write(Cipher, packet.Header, FirstUnconfirmed, NextFromGame.Value, toSend);
        }

        // Also called from the server console, so it takes the same lock as Update.
        // The source is the unit a command is about, or 0 for the server itself.
        protected void Queue(uint commandId, byte[] data, uint sourceId = 0)
        {
            lock (Unconfirmed)
                Unconfirmed.Add(new UdpCommand(commandId, sourceId, data));
        }

        protected abstract void HandleCommand(UdpCommand command);
    }
}
