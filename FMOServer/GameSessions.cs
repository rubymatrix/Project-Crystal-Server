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
using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace Crystal.FrontMissionOnline
{
    class GameSession
    {
        public required string PolId { get; init; }
        public required uint LoginSessionId { get; init; }
        public required byte[] EncryptionKey { get; init; }
    }

    // Logins waiting to come back on their second connection, by the FMO ID given to them.
    static class GameSessions
    {
        private static readonly ConcurrentDictionary<uint, GameSession> Sessions = new();

        public static GameSession Create(uint fmoId, string polId, byte[] randomValue)
        {
            uint loginSessionId = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));

            // The game builds the same key: the PlayOnline random value, then the login session ID.
            byte[] key = new byte[0x14];
            randomValue.AsSpan(0, 0x10).CopyTo(key);
            BitConverter.TryWriteBytes(key.AsSpan(0x10), loginSessionId);

            GameSession session = new() { PolId = polId, LoginSessionId = loginSessionId, EncryptionKey = key };
            Sessions[fmoId] = session;
            return session;
        }

        public static bool TryGet(uint fmoId, out GameSession session) => Sessions.TryGetValue(fmoId, out session);
    }
}
