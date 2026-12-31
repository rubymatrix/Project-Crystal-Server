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
using System.Net;

namespace Crystal.FrontMissionOnline.Network.UdpNet
{
    // One player on the lobby map.
    class Client : UdpSession
    {
        private const uint CMD_LOGIN = 0x001;
        private const uint CMD_LOGIN_OK = 0x002;
        private const uint CMD_POP = 0x007;
        private const uint CMD_LOGOUT = 0x00B;
        private const uint CMD_GAME_END = 0x00C;
        private const uint CMD_MOVE = 0x0F0;

        public Client(Character character, IPEndPoint mapServer) : base(character, mapServer, "lobby")
        {
        }

        protected override void HandleCommand(UdpCommand command)
        {
            switch (command.CommandID)
            {
                case CMD_LOGIN:
                    Program.Log.Info($"{Character.PolId} entered the lobby map.");
                    Queue(CMD_LOGIN_OK, Replies.LobbyLoginOk());
                    Queue(CMD_POP, Replies.PlayerPop(Character));
                    Queue(CMD_POP, Replies.TestNpcPop());
                    break;
                case CMD_LOGOUT:
                case CMD_GAME_END:
                    Program.Log.Info($"{Character.PolId} left the lobby map.");
                    break;
                case CMD_MOVE:
                    break;
                case 0x12C:
                    Queue(0x12C, []);
                    break;
                case 0x12D:
                    Queue(0x12D, new byte[4]);
                    break;
                default:
                    Program.Log.Info($"No answer is written for lobby map command 0x{command.CommandID:X} yet.\n{Utils.ByteArrayToHex(command.Data)}");
                    break;
            }
        }
    }
}
