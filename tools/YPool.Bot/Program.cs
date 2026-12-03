using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using YPool.Client.Core;
using YPool.Client.Core.Accounts;
using YPool.Client.Core.Room;
using YPool.Client.Core.Transport;

// A scripted player for setting up server state in UI tests (C# client and original applet screenshots alike).
//
//   YPool.Bot <name> <password> [--host 127.0.0.1] [--port 12998] [--web http://127.0.0.1:5080/] [--room beginner_lounge]
//
// Then reads commands from stdin, one per line:
//   chat <text>              room chat
//   create [rated] [9ball] [training] [timer=N] [dc=text]
//   sit <table> <seat>       join a table and sit
//   tablechat <table> <text>
//   start <table>
//   leave <table>
//   wait <ms>
//   quit
// It prints "ready" once in the room and "ok <command>" after each one; it stays connected until stdin closes.
var name = args[0];
var password = args[1];
var host = Argument("--host", "127.0.0.1");
var port = int.Parse(Argument("--port", "12998"));
var web = Argument("--web", "http://127.0.0.1:5080/");
var room = Argument("--room", "beginner_lounge");

using var http = new HttpClient();
var login = await AccountClient.ForBase(http, new Uri(web)).LoginAsync(name, password);
if (!login.Success)
{
    Console.Error.WriteLine($"login failed: {login.Message}");
    return 1;
}
var game = await GameClient.ConnectAsync(new TcpTransportFactory(), host, port, room, login.Credentials!);
var tables = new Dictionary<int, PoolTableClient>();
game.Room.JoinedTable += table => tables[table.Number] = table;
var lines = new System.Collections.Concurrent.ConcurrentQueue<string>();
var reader = new Thread(() =>
{
    while (Console.ReadLine() is { } line)
    {
        lines.Enqueue(line);
    }

    lines.Enqueue("quit");
}) { IsBackground = true };
var ready = false;
long waitUntil = 0;
reader.Start();
while (true)
{
    var now = Environment.TickCount64;

    if (!game.Poll(now))
    {
        Console.Error.WriteLine("disconnected");
        return 2;
    }

    if (!ready && game.Room.State == RoomState.InRoom)
    {
        ready = true;
        Console.WriteLine("ready");
    }

    if (ready && now >= waitUntil && lines.TryDequeue(out var command))
    {
        var parts = command.Split(' ', 3);

        switch (parts[0])
        {
            case "chat": game.Room.SendChat(command[5..]); break;
            case "create":
            {
                string[] words = [.. parts.Skip(1).SelectMany(x => x.Split(' '))];
                string? OptionValue(string prefix) => words.FirstOrDefault(word => word.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
                var tableOptions = new TableOptions
                {
                    Rated = words.Contains("rated"),
                    NineBall = words.Contains("9ball"),
                    Training = words.Contains("training"),
                    TimerSeconds = OptionValue("timer=") is { } timerText ? int.Parse(timerText) : null,
                    Description = OptionValue("dc="),
                };
                game.Room.CreateTable(tableOptions);

                break;
            }
            case "sit": game.Room.JoinAndSit(int.Parse(parts[1]), int.Parse(parts[2])); break;
            case "tablechat": tables[int.Parse(parts[1])].SendChat(parts[2]); break;
            case "start": tables[int.Parse(parts[1])].StartGame(); break;
            case "leave": game.Room.LeaveTable(int.Parse(parts[1])); break;
            case "wait": waitUntil = now + int.Parse(parts[1]); break;
            case "quit":
                await game.ExitAsync();
                return 0;
        }

        Console.WriteLine($"ok {command}");
    }

    Thread.Sleep(15);
}

string Argument(string key, string fallback)
{
    var index = Array.IndexOf(args, key);
    return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
}
