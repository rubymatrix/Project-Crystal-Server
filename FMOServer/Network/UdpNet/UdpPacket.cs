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
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Crystal.FrontMissionOnline.Network.UdpNet
{
    public class UdpPacket
    {
        [StructLayout(LayoutKind.Sequential, Size = 0x10)]
        public struct CommandHeader
        {
            public int Size;
            public uint CommandID;
            public uint SourceClientID;
            public uint Reserved;
        }

        public const int HEADER_SIZE = 0x28;
        private const int COMMAND_HEADER_SIZE = 0x10;
        private const int MD5_START = 0xC;
        private const int MD5_END = 0x1C;
        private const int MAX_COMMAND_SIZE = 0x7FF;

        // Sequence numbers wrap here. The game reads this from every packet.
        public const ushort SEQUENCE_WRAP = 0xFFFF;

        public required UdpPacketHeader Header { get; init; }
        public required List<UdpCommand> Commands { get; init; }

        // Only whole 8 byte blocks are encrypted, so up to 7 bytes at the end stay readable.
        private static int EncryptedLength(int size) => (size - MD5_START) & ~7;

        // Decrypts and checks a packet from the game. Returns null when anything about it is wrong.
        public static UdpPacket Read(FmoBlowfish cipher, byte[] data)
        {
            if (data.Length < HEADER_SIZE || BitConverter.ToUInt16(data, 4) != data.Length)
                return null;

            cipher.Decipher(data, MD5_START, EncryptedLength(data.Length));
            if (!MD5.HashData(data.AsSpan(MD5_END)).AsSpan().SequenceEqual(data.AsSpan(MD5_START, 0x10)))
                return null;

            UdpPacketHeader header = MemoryMarshal.Read<UdpPacketHeader>(data);
            List<UdpCommand> commands = new();
            int count = SequenceDistance(header.StartSeq, header.EndSeq);
            int offset = HEADER_SIZE;
            for (int i = 0; i < count; i++)
            {
                if (offset + COMMAND_HEADER_SIZE > data.Length)
                    return null;
                CommandHeader command = MemoryMarshal.Read<CommandHeader>(data.AsSpan(offset));
                if (command.Size < COMMAND_HEADER_SIZE || command.Size > MAX_COMMAND_SIZE || offset + command.Size > data.Length)
                    return null;
                commands.Add(new UdpCommand(command.CommandID, command.SourceClientID,
                    data[(offset + COMMAND_HEADER_SIZE)..(offset + command.Size)]));
                offset += command.Size;
            }

            return new UdpPacket { Header = header, Commands = commands };
        }

        // Builds an encrypted answer from the server. The game drops it unless it comes back on the
        // channel the request was sent from: 2 for the lobby map, 0 for the battle map.
        public static byte[] Write(FmoBlowfish cipher, in UdpPacketHeader request, ushort startSeq, ushort ackedSeq, IReadOnlyCollection<UdpCommand> commands)
        {
            int commandEnd = HEADER_SIZE;
            foreach (UdpCommand command in commands)
                commandEnd += COMMAND_HEADER_SIZE + command.Data.Length;

            byte[] data = new byte[(commandEnd + 7) & ~7];
            UdpPacketHeader header = new()
            {
                SourceID = 0, // The game takes 0 as the server and drops IDs it does not know.
                Size = (ushort)data.Length,
                ToChannel = request.FromChannel,
                FromChannel = request.ToChannel,
                StartSeq = startSeq,
                EndSeq = SequenceAdd(startSeq, commands.Count),
                AckedSeq = ackedSeq,
                MaxRecvCmds = SEQUENCE_WRAP,
                CommandDataSize = (ushort)commandEnd,
            };
            MemoryMarshal.Write(data, header);

            int offset = HEADER_SIZE;
            foreach (UdpCommand command in commands)
            {
                Span<byte> bytes = command.AsSpan();
                bytes.CopyTo(data.AsSpan(offset));
                offset += bytes.Length;
            }

            MD5.HashData(data.AsSpan(MD5_END)).CopyTo(data, MD5_START);
            cipher.Encipher(data, MD5_START, EncryptedLength(data.Length));
            return data;
        }

        public static ushort SequenceAdd(ushort sequence, int count) => (ushort)((sequence + count) % SEQUENCE_WRAP);

        public static int SequenceDistance(ushort from, ushort to) => (to - from + SEQUENCE_WRAP) % SEQUENCE_WRAP;
    }
}
