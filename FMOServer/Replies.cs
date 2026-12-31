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

using System;
using System.Buffers.Binary;
using System.Net;

namespace Crystal.FrontMissionOnline
{
    // Builds the replies the login needs. Layouts come from the debug info in the PS2 release.
    static class Replies
    {
        // Offsets in the character creation packet
        private const int MAKE_NAMES = 0x4;
        private const int MAKE_SEX = 0x26;
        private const int MAKE_PILOT_MODEL = 0x30;
        private const int MAKE_MILITARY_ID = 0x38;
        public const int MAKE_CHAR_SIZE = 0x4C;

        // Type, port, then the address, all low byte first.
        private static void WriteAddress(Span<byte> dest, IPEndPoint endPoint)
        {
            byte[] ip = endPoint.Address.MapToIPv4().GetAddressBytes();
            BinaryPrimitives.WriteInt16LittleEndian(dest, 1);
            BinaryPrimitives.WriteUInt16LittleEndian(dest[2..], (ushort)endPoint.Port);
            BinaryPrimitives.WriteUInt32LittleEndian(dest[4..], BinaryPrimitives.ReadUInt32BigEndian(ip));
        }

        // 0x322 - Tells the game its FMO ID and which lobby server to connect to next.
        public static byte[] LobbyInfo(uint fmoId, uint loginSessionId, IPEndPoint lobby)
        {
            byte[] data = new byte[0x40];
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x8), loginSessionId);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xC), fmoId);
            WriteAddress(data.AsSpan(0x14), lobby);
            WriteAddress(data.AsSpan(0x28), lobby);
            return data;
        }
    }
}
