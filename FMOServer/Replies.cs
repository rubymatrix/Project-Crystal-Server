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
using System.IO;
using System.Net;

namespace Crystal.FrontMissionOnline
{
    // Builds the replies the login needs. Layouts come from the debug info in the PS2 release.
    static class Replies
    {
        private const int NAME_SIZE = 17;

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

        // 0x12F - The character slots. A slot with no name is free for a new character.
        public static byte[] CharacterList(Character chara)
        {
            byte[] data = new byte[0x504];
            BinaryPrimitives.WriteInt32LittleEndian(data, 1);
            Span<byte> slot = data.AsSpan(4, 0x28);
            BinaryPrimitives.WriteUInt32LittleEndian(slot, chara.FmoId);
            chara.MakeChar?.AsSpan(MAKE_NAMES, NAME_SIZE * 2).CopyTo(slot[4..]);
            return data;
        }

        // 0x19D - How the players are split between the two sides, shown when making a character.
        public static byte[] MilitaryBalance()
        {
            byte[] data = new byte[0x24];
            BinaryPrimitives.WriteInt32LittleEndian(data, 1); // Players on the first side
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x4), 1); // Players on the second side
            // The next two numbers, one per side, close that side to new characters when negative.
            data[0x10] = 1; // Show the balance panel
            return data;
        }

        // 0x14A - The full character sheet, sent when a character is picked.
        public static byte[] CharacterDetail(Character chara)
        {
            byte[] data = new byte[0x7F0];
            if (chara.MakeChar == null)
                return data;

            ReadOnlySpan<byte> make = chara.MakeChar;
            Span<byte> detail = data.AsSpan(0x8);
            make.Slice(MAKE_NAMES, NAME_SIZE * 2).CopyTo(detail[0x4..]);
            make.Slice(MAKE_SEX, 4).CopyTo(detail[0x26..]); // Sex, world, country, character type
            detail[0x2B] = 1; // Current setup
            detail[0x2D] = make[MAKE_MILITARY_ID];
            make.Slice(MAKE_PILOT_MODEL, 8).CopyTo(detail[0x34..]);
            return data;
        }

        // 0x166 - All wanzer setups. The saved copy is shorter than what the game reads.
        public static byte[] AllSetup()
        {
            byte[] data = File.ReadAllBytes("./packets/all_setup");
            Array.Resize(ref data, 0x1148);
            return data;
        }

        // 0x153 - Sends the game to a lobby map.
        public static byte[] LoginArea(IPEndPoint mapServer)
        {
            byte[] data = File.ReadAllBytes("./packets/login_area");

            // The game wants this port and address high byte first, unlike the ones in 0x322.
            BinaryPrimitives.WriteInt16LittleEndian(data, 1);
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(2), (ushort)mapServer.Port);
            mapServer.Address.MapToIPv4().GetAddressBytes().CopyTo(data, 4);
            return data;
        }

        // Lobby map 0x002 - Lets the player in and sets the clock.
        public static byte[] LobbyLoginOk()
        {
            byte[] data = new byte[0xC];
            BinaryPrimitives.WriteUInt32LittleEndian(data, (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            return data;
        }

        // Lobby map 0x007 - Puts a test NPC next to where players arrive.
        public static byte[] TestNpcPop() => File.ReadAllBytes("./packets/cmd_pop_npc");

        // Floor of lobby map 101, the one login_area picks.
        private const float LOBBY_FLOOR_HEIGHT = 3f;

        // Lobby map 0x007 - Puts a player's pilot on the map.
        public static byte[] PlayerPop(Character chara)
        {
            byte[] data = new byte[0x1C8];
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x4), chara.FmoId);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x2C), chara.FmoId); // Controlled by the player
            // Open floor beside the middle of the map. The game does not drop pilots to the ground, so the height must be right.
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x1C), 8f);
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x20), LOBBY_FLOOR_HEIGHT);
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x24), 0f);
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x38), 1.8f); // Height
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x3C), 60f); // Weight
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x40), 0.3f); // How wide the pilot is
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(0x44), 2f); // Name above the head
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x48), 0x1); // Show the name

            if (chara.MakeChar == null)
                return data;

            ReadOnlySpan<byte> make = chara.MakeChar;
            Span<byte> setup = data.AsSpan(0x58);
            make.Slice(MAKE_NAMES, NAME_SIZE * 2).CopyTo(setup);
            make.Slice(MAKE_SEX, 4).CopyTo(setup[0x22..]); // Sex, world, country, character type
            setup[0x31] = 4; // A pilot on foot
            make.Slice(MAKE_PILOT_MODEL, 8).CopyTo(setup[0x130..]);
            return data;
        }
    }
}
