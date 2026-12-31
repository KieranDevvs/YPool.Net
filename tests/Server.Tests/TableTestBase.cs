using System;
using Microsoft.Extensions.Time.Testing;
using YPool.Common.Pool.Kernel;
using YPool.Common.Protocol.Messages;
using YPool.Server.Rooms;

namespace YPool.Server.Tests;

/// <summary>A room whose players come and play at its tables, with a clock that only goes when it is told to.</summary>
public abstract class TableTestBase
{
    protected static readonly string[] Names = ["alice", "bob", "carol", "dave"];

    private readonly ManualScheduler _scheduler = new();

    protected TableTestBase()
    {
        foreach (var name in Names)
        {
            Database.Add(name);
        }

        Lobby = new Lobby(_scheduler, Database, Clock, new ServerOptions(), Log) { Drawn = _ => 0 };
        Lobby.LoadRooms(Database.RoomRows);
    }

    private protected FakePersistence Database { get; } = new();

    /// <summary>What the lobby has written in its log.</summary>
    private protected WrittenLog Log { get; } = new();

    private protected Lobby Lobby { get; }

    protected FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 10, 25, 12, 0, 0, TimeSpan.Zero));

    protected static TableSettings Rated => new(GameKind.EightBall, false, true, 0, true);

    private protected RoomTables Tables => Lobby.FindRoom("beginner_lounge")!.Tables;

    private protected TestClient Connect(string name)
    {
        var client = new TestClient(Lobby, _scheduler);
        client.Login(name);

        return client;
    }

    /// <summary>What the server has put off until later is done now.</summary>
    protected void RunPending() => _scheduler.RunPending();

    protected void Tick(int count)
    {
        for (; count > 0; count--)
        {
            Clock.Advance(TimeSpan.FromMilliseconds(15));
            Lobby.Tick();
            RunPending();
        }
    }

    /// <summary>So much time goes by, and then the server looks.</summary>
    protected void Wait(long milliseconds)
    {
        Clock.Advance(TimeSpan.FromMilliseconds(milliseconds - 15));
        Tick(1);
    }

    /// <summary>Alice and Bob sit down at a table of hers, and Carol watches.</summary>
    private protected (TestClient Alice, TestClient Bob, TestClient Carol) Meet(TableSettings settings)
    {
        var alice = Connect("alice");
        var bob = Connect("bob");
        var carol = Connect("carol");
        alice.Send(new ClientMessage.NewTable(settings, ""));
        bob.Ask(1, TableCommandKind.Come);
        carol.Ask(1, TableCommandKind.Come);
        alice.Sit(1, 0);
        bob.Sit(1, 1);

        return (alice, bob, carol);
    }

    /// <summary>The same, and they start a game, which Alice breaks.</summary>
    private protected (TestClient Alice, TestClient Bob, TestClient Carol) Play(TableSettings settings)
    {
        var (alice, bob, carol) = Meet(settings);
        Start(alice, bob);

        return (alice, bob, carol);
    }

    /// <summary>Two who sit at the table start a game, and their screens confirm it.</summary>
    private protected void Start(TestClient one, TestClient other)
    {
        one.Start(1);

        if (Tables.StateOf(1).Settings.Rated)
        {
            other.Start(1);
        }

        one.Ask(1, TableCommandKind.Confirm);
        other.Ask(1, TableCommandKind.Confirm);
    }

    protected static Aim Straight(int pull) => new(new Vec(-(pull + 10) << 16, 0), default, 1, default);

    private protected static Aim AimAt(TestClient client, int turned, int pull)
    {
        var tip = new Vec((int)(Math.Cos(turned / 100.0) * (pull + 10) * 65536), (int)(Math.Sin(turned / 100.0) * (pull + 10) * 65536));

        return new Aim(tip, default, Aiming.Ahead(client.Table(1).Balls.Balls, 0, tip).Ball, default);
    }
}
