using System;

namespace YPool.Server.Rooms;

/// <summary>Runs work on the game thread. All room, table and session state is only touched from there.</summary>
public interface IGameScheduler
{
    void Post(Action work);
}
