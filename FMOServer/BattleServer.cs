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
using System.Net;

namespace Crystal.FrontMissionOnline
{
    // Battles, over UDP. Each player is alone in their own battle for now.
    static class BattleServer
    {
        public const ushort PORT = 0x1339;

        private static readonly UdpServer Udp = new("Battle map", PORT);

        // Call this when telling the game where the battle server is.
        public static void Expect(Character character, IPEndPoint battleServer, uint mapNo) =>
            Udp.Expect(character.FmoId, new BattleClient(character, battleServer, mapNo));

        // Sends the player back to the lobby. Returns false when they are not in a battle.
        public static bool End(uint fmoId)
        {
            if (Udp.Find(fmoId) is not BattleClient { HasLeft: false } client)
                return false;
            client.End();
            return true;
        }

        public static void Start() => Udp.Start();
    }
}
