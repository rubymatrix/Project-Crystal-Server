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
using System.Text;

namespace Crystal.FrontMissionOnline
{
    // Builds the messages that start a battle and fill it with wanzers.
    static class BattleReplies
    {
        public const uint DEFAULT_MAP = 26; // Fairly flat, with ground everywhere
        public const uint POP_PLAYER = 0;
        public const uint POP_NPC = 1;
        public const uint POP_READY = 3;

        // How far the battle area reaches from the middle of the map, where the player starts. This is the
        // size the game falls back to. Outside it the player has 30 seconds before the game leaves the battle.
        private const short BATTLE_AREA_REACH = 1024;

        private const int BATTLE_SECONDS = 30 * 60;
        private const uint MAX_NPCS = 20;
        private const uint WANZER_MOTIONS = 0xEE7D; // The set the hangar loads
        private const byte OCU = 1;
        private const byte USN = 2;
        private const ushort LINE_COLOR = 0x65;

        // Offsets in the battle request
        private const int REQUEST_LOGIN_INFO = 0x34;
        private const int REQUEST_MESSAGE = 0xDD4;
        private const int REQUEST_SIZE = 0xE14;

        // Offsets in a spawn
        private const int POP_SETUP = 0x58;
        private const int POP_ITEMS = POP_SETUP + 0x34;
        private const int POP_NPC_ARMOUR = POP_ITEMS + 0x99;
        private const int POP_BATTLE_LOOK = POP_SETUP + 0x160;

        // Offsets in the character creation packet
        private const int MAKE_NAMES = 0x4;
        private const int MAKE_SEX = 0x26;
        private const int MAKE_COUNTRY = 0x28;
        private const int MAKE_WANZER_TYPE = 0x2A;
        private const int MAKE_PAINT = 0x2C;
        private const int MAKE_LINE_COLOR = 0x2E;
        private const int MAKE_PILOT_MODEL = 0x30;

        // A wanzer the game offers new pilots. All four frame parts share one number.
        private record struct StarterWanzer(ushort Frame, byte WeaponSlot, byte WeaponKind, ushort Weapon, ushort Backpack);

        private const int BACKPACK_SLOT = 10;

        private static readonly StarterWanzer[,] StarterWanzers =
        {
            // Machine gun, missiles, long range
            { new(1, 4, 0x12, 1, 1), new(21, 7, 0x72, 1, 1), new(26, 4, 0x12, 49, 141) }, // O.C.U.
            { new(51, 4, 0x12, 1, 1), new(61, 7, 0x72, 1, 1), new(66, 4, 0x12, 49, 141) }, // U.S.N.
        };

        // 0x14E - Calls the player out of the lobby and into a battle.
        public static byte[] BattleRequest(Character chara, IPEndPoint battleServer, uint mapNo)
        {
            byte[] data = new byte[REQUEST_SIZE];
            BinaryPrimitives.WriteUInt32LittleEndian(data, 1); // Battle session
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x4), 1); // Mission session

            // Port and address high byte first, as for the lobby map.
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(0x8), 1);
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(0xA), (ushort)battleServer.Port);
            battleServer.Address.MapToIPv4().GetAddressBytes().CopyTo(data, 0xC);

            // The battle group and its server at 0x1C stay empty.
            WriteLoginInfo(data.AsSpan(REQUEST_LOGIN_INFO), chara, mapNo);
            Encoding.ASCII.GetBytes("Battle test").CopyTo(data, REQUEST_MESSAGE); // Shown in the chat
            return data;
        }

        private static void WriteLoginInfo(Span<byte> info, Character chara, uint mapNo)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(info, mapNo);
            // The battle script, music and NPC scripts stay 0, which is none.
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x8..], MAX_NPCS);
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x10..], 1); // Players
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x18..], 1); // A new battle
            for (int side = 0; side < 4; side++)
                BinaryPrimitives.WriteUInt32LittleEndian(info[(0x38 + side * 4)..], 100); // Percent of ammunition
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x48..], (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x4C..], BATTLE_SECONDS);
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x54..], WANZER_MOTIONS);
            BinaryPrimitives.WriteUInt32LittleEndian(info[0x70..], chara.FmoId); // Leader
            BinaryPrimitives.WriteInt16LittleEndian(info[0xC48..], -BATTLE_AREA_REACH); // Lowest x
            BinaryPrimitives.WriteInt16LittleEndian(info[0xC4A..], -BATTLE_AREA_REACH); // Lowest z
            BinaryPrimitives.WriteInt16LittleEndian(info[0xC4C..], BATTLE_AREA_REACH); // Highest x
            BinaryPrimitives.WriteInt16LittleEndian(info[0xC4E..], BATTLE_AREA_REACH); // Highest z
            info[0xC55] = chara.MakeChar?[MAKE_COUNTRY] == USN ? USN : OCU; // The player's side
        }

        // Battle 0x002 - Lets the player in and sets the clock.
        public static byte[] LoginOk()
        {
            byte[] data = new byte[0xC];
            uint now = (uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            BinaryPrimitives.WriteUInt32LittleEndian(data, now);
            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x4), now); // When the battle started
            return data;
        }

        // Battle 0x007 - The player's own wanzer, in the middle of the map.
        public static byte[] PlayerPop(Character chara, uint kind)
        {
            byte[] data = new byte[0x1C8];
            WriteUnit(data, kind, chara.FmoId, chara.FmoId, 0f, 0f, 0f);
            if (chara.MakeChar == null)
                return data;

            ReadOnlySpan<byte> make = chara.MakeChar;
            Span<byte> setup = data.AsSpan(POP_SETUP);
            make.Slice(MAKE_NAMES, 34).CopyTo(setup);
            make.Slice(MAKE_SEX, 4).CopyTo(setup[0x22..]); // Sex, world, country, character type
            make.Slice(MAKE_PILOT_MODEL, 8).CopyTo(setup[0x130..]);
            WriteWanzer(data, make[MAKE_COUNTRY], make[MAKE_WANZER_TYPE],
                BinaryPrimitives.ReadUInt16LittleEndian(make[MAKE_PAINT..]),
                BinaryPrimitives.ReadUInt16LittleEndian(make[MAKE_LINE_COLOR..]));
            return data;
        }

        // Battle 0x007 - An enemy on the other side. The player's game runs it.
        public static byte[] EnemyPop(Character chara, uint unitId, float x, float z)
        {
            byte[] data = new byte[0x1C8];
            WriteUnit(data, POP_NPC, unitId, chara.FmoId, x, z, MathF.PI);

            byte country = chara.MakeChar?[MAKE_COUNTRY] == USN ? OCU : USN;
            Span<byte> setup = data.AsSpan(POP_SETUP);
            Encoding.ASCII.GetBytes("Test").CopyTo(setup);
            Encoding.ASCII.GetBytes("Enemy").CopyTo(setup[0x11..]);
            setup[0x24] = country;
            WriteWanzer(data, country, 1, (ushort)(country == OCU ? 113 : 106), LINE_COLOR);
            data[POP_NPC_ARMOUR] = 10; // Tenths of full armour, so 0 would spawn it with none
            return data;
        }

        private static void WriteUnit(Span<byte> pop, uint kind, uint unitId, uint ownerId, float x, float z, float direction)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(pop, kind);
            BinaryPrimitives.WriteUInt32LittleEndian(pop[0x4..], unitId);
            BinaryPrimitives.WriteSingleLittleEndian(pop[0x1C..], x);
            // The height at 0x20 stays 0. The game puts the unit on the ground.
            BinaryPrimitives.WriteSingleLittleEndian(pop[0x24..], z);
            BinaryPrimitives.WriteSingleLittleEndian(pop[0x28..], direction);
            BinaryPrimitives.WriteUInt32LittleEndian(pop[0x2C..], ownerId);
            // The unit type in the setup stays 0, which is a wanzer.
        }

        private static void WriteWanzer(Span<byte> pop, byte country, byte type, ushort paint, ushort lineColor)
        {
            StarterWanzer wanzer = StarterWanzers[country == USN ? 1 : 0, Math.Clamp((int)type, 1, 3) - 1];
            WriteItem(pop, 0, 0x11, wanzer.Frame); // Body
            WriteItem(pop, 1, 0x21, wanzer.Frame); // Legs
            WriteItem(pop, 2, 0x31, wanzer.Frame); // Arms
            WriteItem(pop, 3, 0x31, wanzer.Frame);
            WriteItem(pop, wanzer.WeaponSlot, wanzer.WeaponKind, wanzer.Weapon);
            WriteItem(pop, BACKPACK_SLOT, 0x41, wanzer.Backpack);

            Span<byte> look = pop[POP_BATTLE_LOOK..];
            BinaryPrimitives.WriteUInt16LittleEndian(look, paint);
            BinaryPrimitives.WriteUInt16LittleEndian(look[0x2..], lineColor);
            look[0xD] = country;
        }

        private static void WriteItem(Span<byte> pop, int slot, byte kind, ushort part)
        {
            Span<byte> item = pop.Slice(POP_ITEMS + slot * 0xC, 0xC);
            BinaryPrimitives.WriteUInt16LittleEndian(item, part);
            item[0x2] = kind;
        }
    }
}
