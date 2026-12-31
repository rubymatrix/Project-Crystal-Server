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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Crystal.FrontMissionOnline
{
    class Character
    {
        public uint FmoId { get; set; }
        public string PolId { get; set; } = "";

        // The character sheet as the game sent it when creating the character. Null while the slot is empty.
        public byte[] MakeChar { get; set; }
    }

    // One character slot per PlayOnline ID, kept in a JSON file.
    static class CharacterStore
    {
        private const string PATH = "./characters.json";
        private const uint FIRST_FMO_ID = 0x1000001;

        private static readonly object Lock = new();
        private static readonly List<Character> Characters = Load();

        private static List<Character> Load()
        {
            if (!File.Exists(PATH))
                return new();
            return JsonSerializer.Deserialize<List<Character>>(File.ReadAllText(PATH)) ?? new();
        }

        private static void Save()
        {
            string temp = PATH + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(Characters, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, PATH, true);
        }

        public static Character GetOrCreate(string polId)
        {
            lock (Lock)
            {
                Character chara = Characters.FirstOrDefault(c => c.PolId == polId);
                if (chara == null)
                {
                    uint nextId = Characters.Count == 0 ? FIRST_FMO_ID : Characters.Max(c => c.FmoId) + 1;
                    chara = new() { FmoId = nextId, PolId = polId };
                    Characters.Add(chara);
                    Save();
                }
                return chara;
            }
        }

        public static void SetMakeChar(Character chara, byte[] makeChar)
        {
            lock (Lock)
            {
                chara.MakeChar = makeChar;
                Save();
            }
        }
    }
}
