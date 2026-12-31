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
using System.Net;

namespace Crystal.FrontMissionOnline.Network.UdpNet
{
    // One player in a battle, with a single enemy. The game itself runs the enemy, movement and damage.
    class BattleClient : UdpSession
    {
        private const uint CMD_LOGIN = 0x001;
        private const uint CMD_LOGIN_OK = 0x002;
        private const uint CMD_POP = 0x007;
        private const uint CMD_DEPOP = 0x008;
        private const uint CMD_GAME_START = 0x009;
        private const uint CMD_GAME_IN = 0x00A;
        private const uint CMD_LOGOUT = 0x00B;
        private const uint CMD_GAME_END = 0x00C;
        private const uint CMD_RELOGIN = 0x00F;
        private const uint CMD_SHOT_HITS = 0x02B;
        private const uint CMD_REQUEST_DEPOP = 0x070;
        private const uint CMD_RETURN_TO_LOBBY = 0x0DC;
        private const uint CMD_PING = 0x12C;
        private const uint CMD_PONG = 0x12D;

        private const uint ENEMY_ID = 1;
        private const float ENEMY_DISTANCE = 150f;

        private readonly uint MapNo;
        private readonly HashSet<uint> LoggedCommands = new();
        private bool LoggedIn;
        private bool InGame;

        public BattleClient(Character character, IPEndPoint battleServer, uint mapNo) : base(character, battleServer, "battle")
        {
            MapNo = mapNo;
        }

        public void End() => Queue(CMD_RETURN_TO_LOBBY, new byte[4]);

        protected override void HandleCommand(UdpCommand command)
        {
            switch (command.CommandID)
            {
                // The game keeps asking to log in again until the battle has started.
                case CMD_LOGIN:
                case CMD_RELOGIN:
                    if (LoggedIn)
                        break;
                    LoggedIn = true;
                    Program.Log.Info($"{Character.PolId} connected to the battle on map {MapNo}.");
                    Queue(CMD_LOGIN_OK, BattleReplies.LoginOk());
                    Queue(CMD_GAME_START, new byte[0x1C]); // No battle group server
                    break;
                case CMD_GAME_IN:
                    if (InGame)
                        break;
                    InGame = true;
                    Program.Log.Info($"{Character.PolId} is in the battle. Sending the wanzers.");
                    // The first spawn makes the player's wanzer. Without a battle group the game then waits
                    // for a second one of the "ready" kind, which would make a spectator if sent first.
                    Queue(CMD_POP, BattleReplies.PlayerPop(Character, BattleReplies.POP_PLAYER));
                    Queue(CMD_POP, BattleReplies.PlayerPop(Character, BattleReplies.POP_READY));
                    Queue(CMD_POP, BattleReplies.EnemyPop(Character, ENEMY_ID, 0f, ENEMY_DISTANCE));
                    break;
                // A shooter only reports what its shots hit. The damage is done by the game that runs the
                // target, when it receives the report. This player runs every unit, so it goes back to them.
                case CMD_SHOT_HITS:
                    if (LoggedCommands.Add(command.CommandID))
                        Program.Log.Info($"First hits in {Character.PolId}'s battle, by unit 0x{command.SourceID:X}.");
                    Queue(CMD_SHOT_HITS, command.Data, command.SourceID);
                    break;
                // The game decides when a unit is destroyed and asks for it to be removed.
                case CMD_REQUEST_DEPOP:
                    if (command.Data.Length < 0x10)
                        break;
                    Program.Log.Info($"Unit 0x{BitConverter.ToUInt32(command.Data):X} was removed from {Character.PolId}'s battle.");
                    Queue(CMD_DEPOP, command.Data[..0x10]);
                    break;
                case CMD_LOGOUT:
                case CMD_GAME_END:
                    HasLeft = true;
                    Program.Log.Info($"{Character.PolId} left the battle.");
                    break;
                // The answer is the game's own time back, then ours.
                case CMD_PING:
                    byte[] pong = new byte[0xC];
                    command.Data.AsSpan(0, Math.Min(4, command.Data.Length)).CopyTo(pong);
                    BitConverter.TryWriteBytes(pong.AsSpan(4), Environment.TickCount);
                    Queue(CMD_PONG, pong);
                    break;
                case CMD_PONG:
                    break;
                // Movement, shots and radar arrive all the time and only matter to other players.
                default:
                    if (LoggedCommands.Add(command.CommandID))
                        Program.Log.Info($"No answer is written for battle command 0x{command.CommandID:X} yet. Only the first one is logged.\n{Utils.ByteArrayToHex(command.Data)}");
                    break;
            }
        }
    }
}
