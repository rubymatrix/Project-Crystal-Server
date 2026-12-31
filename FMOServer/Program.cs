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
using Crystal.FrontMissionOnline.FmoUtils;
using NLog;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Crystal.FrontMissionOnline
{
    class Program
    {
        public static readonly Logger Log = LogManager.GetCurrentClassLogger();

        static void Main(string[] args)
        {
            // Packet, config and character files sit next to the program.
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);

            using (var nlogStream = typeof(Program).Assembly.GetManifestResourceStream("Crystal.FrontMissionOnline.NLog.config"))
            using (var nlogReader = new StreamReader(nlogStream))
                LogManager.Configuration = new NLog.Config.XmlLoggingConfiguration(nlogReader, null);

            Console.ForegroundColor = ConsoleColor.Cyan;
            Log.Info("======================================");
            Log.Info("Front Mission Online Server");
            Log.Info($"Build {BuildInfo.Summary}");
            Log.Info("======================================");
            Console.ForegroundColor = ConsoleColor.Gray;

            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

            // Usage: FMOServer [port] [--config <file>]
            ushort serverPort = Server.LOGIN_PORT;
            string cfgPath = "./fmoserver.cfg";
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals("--config") && i + 1 < args.Length)
                    cfgPath = args[++i];
                else
                    serverPort = ushort.Parse(args[i]);
            }

            Database.LoadConfig(cfgPath);

            Server server = new Server("0.0.0.0", serverPort);
            server.StartServer();
            MapServer.Start();
            BattleServer.Start();
            Log.Info("Type \"battle\" or \"battle <map>\" to call players in the lobby into a battle, \"endbattle\" to bring them back.");

            while (true)
            {
                string command = Console.ReadLine();

                // No console to read from, so just stay running.
                if (command == null)
                {
                    Thread.Sleep(Timeout.Infinite);
                    continue;
                }

                string[] cArgs = command.Split(" ");
                if (command.StartsWith("send") && cArgs.Length >= 4)
                {
                    if (ushort.TryParse(cArgs[2], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out ushort cmdId) 
                        && uint.TryParse(cArgs[3], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out uint sessionId))
                        server.DebugSendToAll(cmdId, sessionId, $"./{cArgs[1]}");
                }
                else if (cArgs[0] == "battle")
                {
                    uint mapNo = BattleReplies.DEFAULT_MAP;
                    if (cArgs.Length > 1 && !uint.TryParse(cArgs[1], out mapNo))
                        Log.Info($"\"{cArgs[1]}\" is not a map number.");
                    else
                        Log.Info($"Called {server.StartBattles(mapNo)} player(s) into a battle on map {mapNo}.");
                }
                else if (cArgs[0] == "endbattle")
                    Log.Info($"Ended {server.EndBattles()} battle(s).");
                else if (command.Equals("clear"))
                    Console.Clear();

                Thread.Sleep(200);
            }
        }
    }
}
