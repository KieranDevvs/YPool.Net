using System.Collections.Generic;
using YPool.Common.Pool;
using YPool.Common.Protocol.Wire;

namespace YPool.Common.Games;

/// <summary>Port of <c>common.yutils.Game</c>: seat bookkeeping shared by the board games.</summary>
[SnapshotState]
public abstract partial class Game : IWireSerializable
{
    protected bool[] SeatStarted = [];
    protected int SeatsStartedCount;

    public bool Running { get; set; }

    [SnapshotIgnore]
    protected IGameHandler GameHandler { get; private set; } = null!;

    public static bool CanForceForfeit(IReadOnlyDictionary<string, string> properties) => !properties.ContainsKey("ff");

    public static bool HaveTimePerMove(IReadOnlyDictionary<string, string> properties) => !properties.ContainsKey("pl");

    public static bool IsRated(IReadOnlyDictionary<string, string> properties) => properties.ContainsKey("rd");

    /// <summary>Java <c>getInRange</c>: parse an int property and clamp it, falling back to a default.</summary>
    public static int GetInRange(string key, IReadOnlyDictionary<string, string> properties, int low, int high, int defaultValue)
    {
        if (!properties.TryGetValue(key, out var text))
        {
            return defaultValue;
        }

        var value = defaultValue;

        if (int.TryParse(text, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            value = parsed;
        }

        return value >= low ? value <= high ? value : high : low;
    }

    public virtual bool AllSeatsStarted() => SeatsStartedCount == SeatStarted.Length && !Running;

    public virtual void Close()
    {
        SeatStarted = [];
        GameHandler = null!;
    }

    public abstract void ConfigureStart();

    public void CreateSeats(int count) => SeatStarted = new bool[count];

    public abstract bool DoResign(int turn);

    public abstract bool DoStop();

    protected void DoStop(IWireSerializable? data)
    {
        Running = false;
        GameHandler.HandleStop(data);
        DoUpdateStatus();
    }

    public void DoUpdateStatus() => GameHandler.HandleUpdateStatus(AllSeatsStarted());

    public virtual bool HasPartner() => false;

    public void Initialize(IReadOnlyDictionary<string, string> properties, IGameHandler handler, int seats)
    {
        GameHandler = handler;
        CreateSeats(seats);
        InitializeProperties(properties, handler);
    }

    public abstract void InitializeProperties(IReadOnlyDictionary<string, string> properties, IGameHandler handler);

    public virtual bool IsCurrentTurn(int turn) => false;

    public abstract void Read(WireReader input);

    public virtual void Refresh()
    {
        DoUpdateStatus();

        if (Running)
        {
            GameHandler.HandleStart();
        }
    }

    /// <summary>Java <c>setRunning</c>: starts the game when requested or when every seat is ready.</summary>
    public bool SetRunning(bool value)
    {
        if ((value && !Running) || AllSeatsStarted())
        {
            Running = true;
            GameHandler.HandleStart();
            ConfigureStart();
            DoUpdateStatus();

            return true;
        }

        return false;
    }

    public void SetSeatStarted(int seat, bool started)
    {
        if (SeatStarted[seat] != started)
        {
            SeatStarted[seat] = started;
            SeatsStartedCount += started ? 1 : -1;
            DoUpdateStatus();
        }
    }

    public abstract void Setup();

    public bool Stop() => DoStop();

    public abstract void Write(WireWriter output);
}
