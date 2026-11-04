using System.Collections.Generic;
using YPool.Common.Games;
using YPool.Common.Protocol.Wire;

namespace YPool.Client.Tests;

/// <summary>A game with the seat bookkeeping of <c>common.yutils.Game</c> and settable turn / partner answers.</summary>
internal sealed class TestGame : Game
{
    public int CurrentTurn = -1;

    public bool Partner { get; set; }

    public override void ConfigureStart()
    {
    }

    public override bool DoResign(int turn) => true;

    public override bool DoStop() => true;

    public override void InitializeProperties(IReadOnlyDictionary<string, string> properties, IGameHandler handler)
    {
    }

    public override bool IsCurrentTurn(int turn) => turn == CurrentTurn;

    public override bool HasPartner() => Partner;

    public override void Read(WireReader input)
    {
    }

    public override void Setup()
    {
    }

    public override void Write(WireWriter output)
    {
    }
}
