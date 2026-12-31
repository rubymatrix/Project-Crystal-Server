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
using System.IO;
using System.Net;
using System.Runtime.InteropServices;

namespace Crystal.FrontMissionOnline
{
    class PacketProcessor
    {
        private const ushort CMD_OK = 0x001;
        private const ushort CMD_ERROR = 0x002;

        // The session ID the game listens on for messages it did not ask for.
        private const uint SERVER_PUSH = 0x7FFFFFFE;

        private readonly Server Server;

        public PacketProcessor(Server server)
        {
            Server = server;
        }

        public int ProcessPacket(Client client, ushort commandId, uint sessionId, byte[] payload)
        {
            // The login packet holds the player's auth code, so keep its contents out of the log.
            if (commandId == 0x321)
                Program.Log.Info($"{client} sent a login request.");
            else if (commandId != 0x198)
                Program.Log.Debug($"\nGot TCP Pkt - CommandId: 0x{commandId:X2} - sessionId: 0x{sessionId:X4}. \n--- Packet Data ---\n{Utils.ByteArrayToHex(payload)}");
            byte[] data;

            // Only the version check and the two login steps are allowed before the character is known.
            Character chara = client.Character;
            if (chara == null && commandId != 0x65 && commandId != 0x321 && commandId != 0x15B)
            {
                Program.Log.Info($"{client} sent 0x{commandId:X} before logging in.");
                client.SendPacket(CMD_ERROR, sessionId, errorId: 1);
                return 1;
            }

            switch (commandId)
            {
                // POL Authentication Code
                case 0x321:
                    {
                        if (Server.ServerPort != Server.LOGIN_PORT)
                            break;

                        if (payload.Length < 0x34 || !SqCrypto.DecryptAuthPassword(payload, out byte[] authHash, out _, out _))
                        {
                            Program.Log.Info($"{client} sent an auth code that could not be read.");
                            client.SendPacket(CMD_ERROR, sessionId, errorId: 1);
                            break;
                        }

                        if (!Database.GetPlayonlineSession(authHash, out string polId, out byte[] randomValue))
                        {
                            Program.Log.Info($"{client} has no matching PlayOnline session.");
                            client.SendPacket(CMD_ERROR, sessionId, errorId: 1);
                            break;
                        }

                        uint fmoId = CharacterStore.GetOrCreate(polId).FmoId;
                        GameSession session = GameSessions.Create(fmoId, polId, randomValue);
                        Program.Log.Info($"{client} logged in as {polId}, FMO ID 0x{fmoId:X}.");

                        client.SendPacket(0x322, sessionId, Replies.LobbyInfo(fmoId, session.LoginSessionId, client.LocalEndPoint));
                        break;
                    }
                // Second connection, using the FMO ID from the login reply. Everything after this is encrypted.
                case 0x15B:
                    {
                        if (payload.Length >= 4
                            && GameSessions.TryGet(BitConverter.ToUInt32(payload, 0), out GameSession session)
                            && session != null)
                        {
                            client.Character = CharacterStore.GetOrCreate(session.PolId);
                            client.SendPacket(CMD_OK, sessionId, isEncrypted: false);
                            client.StartEncryption(session.EncryptionKey);
                        }
                        else
                            client.SendPacket(CMD_ERROR, sessionId, errorId: 1);
                        break;
                    }
                // Set server time
                case 0x13B:
                    {
                        data = new byte[0x8];
                        ulong unixTimestamp = Utils.MilisUnixTimeStampUTC(DateTime.UtcNow);
                        uint sTime = (uint)(unixTimestamp / 1000);
                        uint msTime = (uint)((unixTimestamp % 1000) * 1000);

                        MemoryMarshal.Write(data, in sTime);
                        MemoryMarshal.Write(data.AsSpan()[4..], in msTime);
                        client.SendPacket(0x13C, sessionId, data);
                        break;
                    }
                // Ping
                case 0x198:
                    {
                        data = new byte[0x10];
                        ulong unixTimestamp = Utils.MilisUnixTimeStampUTC(DateTime.UtcNow);
                        uint sTime = (uint)(unixTimestamp / 1000);
                        uint msTime = (uint)((unixTimestamp % 1000) * 1000);
                        uint lagSTime = sTime;
                        uint lagMsTime = msTime;

                        MemoryMarshal.Write(data, in sTime);
                        MemoryMarshal.Write(data.AsSpan()[0x4..], in msTime);
                        MemoryMarshal.Write(data.AsSpan()[0x8..], in lagSTime);
                        MemoryMarshal.Write(data.AsSpan()[0xC..], in lagMsTime);

                        client.SendPacket(0x199, sessionId, data);
                        break;
                    }
                // Create Character - Which sides can be joined
                case 0x19C:
                    client.SendPacket(0x19D, sessionId, Replies.MilitaryBalance());
                    break;
                // Create Character - Confirm Name
                case 0x177:
                    client.SendPacket(0x001, sessionId);
                    break;
                // Create Character - Submit
                case 0x13E:
                    if (payload.Length < Replies.MAKE_CHAR_SIZE || chara.MakeChar != null)
                    {
                        client.SendPacket(CMD_ERROR, sessionId, errorId: 1);
                        break;
                    }
                    CharacterStore.SetMakeChar(chara, payload[..Replies.MAKE_CHAR_SIZE]);
                    client.SendPacket(CMD_OK, sessionId);
                    break;
                // Delete Character
                case 0x13F:
                    CharacterStore.SetMakeChar(chara, null);
                    client.SendPacket(0x001, sessionId);
                    break;
                // Change Nations
                case 0x1AB:
                    client.SendPacket(0x001, sessionId);
                    break;
                // Change Nations Submit
                case 0x1AA:
                    client.SendPacket(0x001, sessionId);
                    break;
                // Get Character Data
                case 0x12E:
                    client.SendPacket(0x12F, sessionId, Replies.CharacterList(chara));
                    break;
                // Select Character
                case 0x130:
                    client.SendPacket(0x14A, sessionId, Replies.CharacterDetail(chara));
                    break;
                case 0x154: // Query Groups
                    data = File.ReadAllBytes("./packets/query_groups");
                    client.SendPacket(0x155, sessionId, data);
                    break;
                case 0x132: // Query Items
                    data = File.ReadAllBytes("./packets/query_items");
                    client.SendPacket(0x133, sessionId, data);
                    break;
                case 0x165: // All Setup
                    client.SendPacket(0x166, sessionId, Replies.AllSetup());
                    break;
                case 0x150: // Login Area
                    SendToLobbyMap(client, sessionId, chara);
                    break;
                case 0x16D: // Change Area
                    SendToLobbyMap(client, sessionId, chara);
                    break;
                case 0x152: // Logout?
                    client.SendPacket(0x001, sessionId);
                    break;
                case 0x14D: // Ready to go to the battle it was called to
                    client.SendPacket(CMD_OK, sessionId);
                    break;
                case 0x13D: // Leave the battle map. The game asks for the lobby map next.
                    client.SendPacket(CMD_OK, sessionId);
                    break;
                case 0x65: // Client version, needs no answer
                    break;
                default:
                    Program.Log.Info($"No answer is written for 0x{commandId:X} yet.");
                    break;
            }

            return 1;
        }

        // Calls a player who is standing in the lobby into a battle. The game leaves a few seconds later.
        public static void SendToBattle(Client client, Character chara, uint mapNo)
        {
            IPEndPoint battleServer = new(client.LocalEndPoint.Address, BattleServer.PORT);
            BattleServer.Expect(chara, battleServer, mapNo);
            client.SendPacket(0x14E, SERVER_PUSH, BattleReplies.BattleRequest(chara, battleServer, mapNo));
        }

        private static void SendToLobbyMap(Client client, uint sessionId, Character chara)
        {
            IPEndPoint mapServer = new(client.LocalEndPoint.Address, MapServer.PORT);
            MapServer.Expect(chara, mapServer);
            client.SendPacket(0x153, sessionId, Replies.LoginArea(mapServer));
        }
    }
}
