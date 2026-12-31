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

using MySqlConnector;
using System;
using System.Xml;

namespace Crystal.FrontMissionOnline
{
    class Database
    {
        private static string ConnectionString = "";

        // Reads the <database> element, which has the same format as the POLAuth and POLProfile configs.
        public static void LoadConfig(string path)
        {
            XmlDocument doc = new();
            doc.Load(path);

            XmlAttributeCollection db = doc.DocumentElement?.SelectSingleNode("database")?.Attributes;
            if (db == null)
                throw new ApplicationException($"No <database> element in {path}");

            ConnectionString = new MySqlConnectionStringBuilder()
            {
                Server = db["host"]?.InnerText ?? "127.0.0.1",
                Port = uint.Parse(db["port"]?.InnerText ?? "3306"),
                Database = db["database"]?.InnerText ?? "playonline",
                UserID = db["username"]?.InnerText ?? "",
                Password = db["password"]?.InnerText ?? "",
            }.ConnectionString;
        }

        // Finds the PlayOnline login that made this auth code, and the random value it shares with the game.
        public static bool GetPlayonlineSession(byte[] authHash, out string outPolId, out byte[] outRandomValue)
        {
            outPolId = "";
            outRandomValue = Array.Empty<byte>();

            try
            {
                using MySqlConnection conn = new(ConnectionString);
                conn.Open();
                using MySqlCommand cmd = new("SELECT polId, polRandomValueBinary FROM sessions WHERE polContentAuthHash = @authHash", conn);
                cmd.Parameters.AddWithValue("@authHash", authHash);

                using MySqlDataReader reader = cmd.ExecuteReader();
                if (!reader.Read() || reader["polRandomValueBinary"] is not byte[] randomValue || randomValue.Length < 0x10)
                    return false;

                outPolId = Convert.ToString(reader["polId"]) ?? "";
                outRandomValue = randomValue[..0x10];
                return true;
            }
            catch (MySqlException e)
            {
                Program.Log.Error($"PlayOnline database error: {e.Message}");
                return false;
            }
        }
    }
}
