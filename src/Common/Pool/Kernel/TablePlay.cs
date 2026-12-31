namespace YPool.Common.Pool.Kernel;

/// <summary>
/// A table's balls and the rules around them, joined: the only way the one changes the other. What a command does to the balls,
/// what the rules are told of them, and a shot tick by tick until it is judged. Whoever runs a room brings a table up to date,
/// passes on what players send with <see cref="Do"/>, and ticks it with <see cref="Tick"/> while its balls move.
/// </summary>
public static class TablePlay
{
    //@ ghost predicate AreDraws(draws: Draws) { Racks.AreDraws(draws.Order) && Racks.AreOffSpot(draws.Right) && Racks.AreOffSpot(draws.Down) && 1 <= draws.Power <= Unit }
    //@ ghost predicate IsDeal(deal: Deal) { Racks.IsOrder(deal.Spots) && Racks.AreOffSpot(deal.Right) && Racks.AreOffSpot(deal.Down) && 1 <= deal.Power <= Unit }
    //@ ghost predicate IsStroke(stroke: Stroke) { 0 <= stroke.Boost.Factor <= 3 * Unit && Reports.Sound(stroke.Report) && 0 <= stroke.Struck < Table.Count && 0 <= stroke.Tick < WholeShot.MostTicks }
    //@ ghost predicate Fine(game: RulesState, balls: TableBalls) { WholeShot.Legal(balls.Balls) && WholeShot.Legal(balls.Racked) && IsDeal(balls.Deal) && IsStroke(balls.Stroke) && (game.Phase == RulesPhase.Aiming || game.Phase == RulesPhase.ChoosingGroup ==> WholeShot.AllStill(balls.Balls)) }
    // What the proofs show once and for all, and this file goes by: every rack is legal, there is always room for the balls that go back, and a strike the controls make is one the balls can take.
    //@ ghost predicate {:opaque} Shown() { RacksAreLegal() && AlwaysRoom() && StrikesAreLegal() }
    //@ ghost predicate RacksAreLegal() { forall kind: GameKind, deal: Deal :: IsDeal(deal) ==> WholeShot.Legal(Rack(kind, deal)) && WholeShot.AllStill(Rack(kind, deal)) }
    //@ ghost predicate AlwaysRoom() { (forall balls: Balls :: WholeShot.Legal(balls) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces)) && (forall balls: Balls, back: bv32 :: WholeShot.Legal(balls) ==> Placing.HasRoom(BetweenShots.NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces)) }
    //@ ghost predicate StrikesAreLegal() { (forall aim: Aim, boosted: bool :: Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) ==> Strike.IsLegal(Pulled(aim.Tip, boosted), aim.Offset)) && (forall aim: Aim, boosted: bool, varies: bool, power: int32 :: Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) && 1 <= power <= Unit ==> Strike.IsLegal(TipOf(aim, boosted, varies, power), aim.Offset)) }
    //@ lemma ALegalStrike(aim: Aim, boosted: bool, varies: bool, power: int32) requires Shown() && Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) && 1 <= power <= Unit ensures Strike.IsLegal(Pulled(aim.Tip, boosted), aim.Offset) && Strike.IsLegal(TipOf(aim, boosted, varies, power), aim.Offset) { reveal Shown(); hide Strike.IsLegal, TipOf, Pulled, Aiming.IsPulled, Aiming.IsSpin; }
    //@ lemma ALegalReturn(balls: Balls, back: bv32) requires Shown() && WholeShot.Legal(balls) ensures BallSet.Has(back, PoolRules.NineBall) ==> Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces) ensures BallSet.Has(back, PoolRules.CueBall) ==> Placing.HasRoom(BetweenShots.NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces) ensures WholeShot.AllStill(balls) ==> WholeShot.AllStill(BetweenShots.PutBack(balls, back)) { reveal Shown(); hide Placing.HasRoom, Placing.FreePlace, Table.AllSane, Table.AllApart; }
    //@ ghost predicate Waits(game: RulesState) { game.Phase == RulesPhase.Aiming || game.Phase == RulesPhase.ChoosingGroup }
    //@ lemma TimeOnly(table: TableState, now: int64) requires TableRules.Sane(table) && table.Now <= now <= TableRules.LastTime && table.Now < TableRules.Due(table) ensures var after := TableRules.Advance(table, now); (Waits(after.Game) ==> Waits(table.Game)) && (after.Game.Phase == RulesPhase.Moving ==> after.Game == table.Game) { OneByOne(table, now); }
    //@ lemma OnlyPassed(table: TableState, now: int64) requires TableRules.Sane(table) && table.Now <= now <= TableRules.LastTime ensures TableRules.Pass(table, now).Game == table.Game {}
    //@ lemma ThenElapsed(table: TableState) requires TableRules.Sane(table) && TableRules.Due(table) == table.Now ensures var after := TableRules.Elapse(table); (Waits(after.Game) ==> Waits(table.Game)) && (after.Game.Phase == RulesPhase.Moving ==> after.Game == table.Game) { if table.Game.Phase == RulesPhase.Confirming || TableRules.GivenUp(table) <= table.Now { Ended(table, PoolRules.Cancel(table.Game)); } hide TableRules.End, TableRules.Sane, TableRules.Due, TableRules.GivenUp; }
    //@ lemma OneByOne(table: TableState, now: int64) requires TableRules.Sane(table) && table.Now <= now <= TableRules.LastTime && table.Now < TableRules.Due(table) ensures var after := TableRules.Advance_Loop1(table, now); (Waits(after.Game) ==> Waits(table.Game)) && (after.Game.Phase == RulesPhase.Moving ==> after.Game == table.Game) decreases if TableRules.Due(table) <= now then now - table.Since + 1 else 0 { hide TableRules.Pass, TableRules.Elapse, TableRules.Due; if TableRules.Due(table) <= now { var passed := TableRules.Pass(table, TableRules.Due(table)); OnlyPassed(table, TableRules.Due(table)); ThenElapsed(passed); OneByOne(TableRules.Elapse(passed), now); } else { OnlyPassed(table, now); } }
    //@ lemma InARoom(room: RoomState, number: int32, now: int64) requires RoomRules.Sane(room, now) && number in room.Tables && room.Results < RoomRules.LastResult ensures var ready := RoomRules.Advance(room, number, now); number in ready.Tables ==> ready.Tables[number] == TableRules.Advance(room.Tables[number], now) && ready.Tables[number].Now == now {}
    //@ lemma AtOnce(room: RoomState, number: int32, now: int64) requires RoomRules.Sane(room, now) && number in room.Tables && room.Results < RoomRules.LastResult && room.Tables[number].Now == now && !TableRules.IsClosed(room.Tables[number]) ensures RoomRules.Advance(room, number, now) == room { var t := room.Tables[number]; assert TableRules.Advance(t, now) == TableRules.Pass(t, now) == t; assert room.Tables[number := t] == room.Tables; }
    //@ ghost predicate SameOrOver(table: TableState, after: TableState) { after.Settings == table.Settings && after.GameNumber == table.GameNumber && (after.Game == table.Game || after.Game.Phase == RulesPhase.Over) }
    //@ ghost predicate Asks(table: TableState, command: TableCommand, facts: TableFacts) { TableRules.Sane(table) && table.Now < TableRules.Due(table) && command.Player != TableRules.Nobody && TableRules.WhyNot(table, command, facts) == Refusal.None }
    //@ lemma Gone(table: TableState, player: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) ensures TableRules.TakeOff(table, player).Game == table.Game && SameOrOver(table, TableRules.TakeOff(table, player)) {}
    //@ lemma Ended(table: TableState, game: RulesState) requires TableRules.Sane(table) && game.Phase == RulesPhase.Over ensures TableRules.End(table, game).Game == game && SameOrOver(table, TableRules.End(table, game)) { var ended := table.(Game := game, Last0 := table.Seat0.Owner, Last1 := table.Seat1.Owner, Seat0 := TableRules.Idle(table.Seat0.Sitter), Seat1 := TableRules.Idle(table.Seat1.Sitter)); if table.Seat0.ToLeave { Gone(ended, table.Seat0.Owner); } var first := if table.Seat0.ToLeave then TableRules.TakeOff(ended, table.Seat0.Owner) else ended; if table.Seat1.ToLeave { Gone(first, table.Seat1.Owner); } hide TableRules.TakeOff; }
    //@ lemma StandingUp(table: TableState, seat: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) && seat in {0, 1} ensures SameOrOver(table, TableRules.Stand(table, seat)) { Ended(table, PoolRules.Cancel(table.Game)); hide TableRules.End, TableRules.Sane, TableRules.Due; }
    //@ lemma GoingOff(table: TableState, player: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) && player != TableRules.Nobody ensures SameOrOver(table, TableRules.Leave(table, player)) { if TableRules.SeatOf(table, player) >= 0 { StandingUp(table, TableRules.SeatOf(table, player)); Gone(TableRules.Stand(table, TableRules.SeatOf(table, player)), player); } else { Gone(table, player); } hide TableRules.Stand, TableRules.TakeOff, TableRules.Sane, TableRules.Due; }
    //@ lemma Booting(table: TableState, player: int32) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) ensures SameOrOver(table, TableRules.Boot(table, player)) { var barred := table.(Invited := table.Invited - {player}, Barred := table.Barred + {player}, Told := if player in table.There then table.Told + {player} else table.Told, Unaware := if player !in table.There && player in table.Invited then table.Unaware + {player} else table.Unaware); Ended(barred, PoolRules.Cancel(table.Game)); var off := if table.Game.Phase == RulesPhase.Confirming && (table.Seat0.Owner == player || table.Seat1.Owner == player) then TableRules.End(barred, PoolRules.Cancel(table.Game)) else barred; Gone(TableRules.WithoutInvitation(off, player), player); hide TableRules.End, TableRules.TakeOff; }
    //@ lemma Coming(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Come, TableCommandKind.Accept, TableCommandKind.Decline, TableCommandKind.Sit} ensures SameOrOver(table, TableRules.Do(table, command, facts)) {}
    //@ lemma NoInvitationNeeded(table: TableState, player: int32) ensures SameOrOver(table, TableRules.WithoutInvitation(table, player)) {}
    //@ lemma GettingUp(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind == TableCommandKind.Stand ensures SameOrOver(table, TableRules.Do(table, command, facts)) { hide *; reveal Asks, TableRules.Do, TableRules.WhyNot, TableRules.WhyNotPlay; var seat := TableRules.SeatOf(table, command.Player); assert seat in {0, 1} by { reveal TableRules.SeatOf; } StandingUp(table, seat); }
    //@ lemma WalkingOut(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Leave, TableCommandKind.LeaveRoom} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { hide *; reveal Asks, TableRules.Do, TableRules.WhyNot; if command.Player in table.There { GoingOff(table, command.Player); } NoInvitationNeeded(table, command.Player); NoInvitationNeeded(TableRules.Leave(table, command.Player), command.Player); reveal SameOrOver; }
    //@ lemma Going(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Leave, TableCommandKind.LeaveRoom, TableCommandKind.Stand} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { if command.Kind == TableCommandKind.Stand { GettingUp(table, command, facts); } else { WalkingOut(table, command, facts); } hide *; }
    //@ lemma Hosting(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.SetPrivacy, TableCommandKind.Invite, TableCommandKind.Boot} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { if command.Kind == TableCommandKind.Boot { Booting(table, command.Other); } hide TableRules.Boot, TableRules.Sane, TableRules.Due; }
    //@ lemma {:isolate_assertions} OverAtOnce(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Resign, TableCommandKind.Agree, TableCommandKind.CancelAlone, TableCommandKind.Forfeit} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { var seat := TableRules.SeatOf(table, command.Player); Ended(table, PoolRules.Cancel(table.Game)); Ended(table, PoolRules.Resign(table.Game, seat)); Ended(table, PoolRules.Resign(table.Game, PoolRules.OtherSeat(seat))); hide TableRules.End, TableRules.Sane, TableRules.Due; }
    //@ lemma {:isolate_assertions} Asking(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.AskToCancel, TableCommandKind.Refuse} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { hide TableRules.End, TableRules.Sane, TableRules.Due, TableRules.After, TableRules.WithoutRequest; }
    //@ lemma Ending(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Resign, TableCommandKind.AskToCancel, TableCommandKind.Agree, TableCommandKind.Refuse, TableCommandKind.CancelAlone, TableCommandKind.Forfeit} ensures SameOrOver(table, TableRules.Do(table, command, facts)) { if command.Kind == TableCommandKind.AskToCancel || command.Kind == TableCommandKind.Refuse { Asking(table, command, facts); } else { OverAtOnce(table, command, facts); } hide *; }
    //@ lemma Moving(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Strike, TableCommandKind.PlaceBall} ensures table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && facts.Fits && (command.Kind == TableCommandKind.Strike ==> TableRules.Do(table, command, facts).Game.Phase == RulesPhase.Moving) {}
    //@ lemma Choosing(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.CallPocket, TableCommandKind.ChooseGroup} ensures Waits(table.Game) {}
    //@ lemma Starting(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) && command.Kind in {TableCommandKind.Start, TableCommandKind.Confirm} ensures !TableRules.IsConfirmed(table) {}
    //@ lemma ItsPhase(table: TableState, command: TableCommand, facts: TableFacts) requires Asks(table, command, facts) ensures var after := TableRules.Do(table, command, facts); (Waits(after.Game) ==> Waits(table.Game) || !TableRules.IsConfirmed(table) || command.Kind == TableCommandKind.Rerack) && (command.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving) && (command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall ==> table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && facts.Fits) { hide TableRules.Do, TableRules.WhyNot, TableRules.Sane, TableRules.Due; match command.Kind { case Come | Accept | Decline | Sit => Coming(table, command, facts); case Leave | LeaveRoom | Stand => Going(table, command, facts); case SetPrivacy | Invite | Boot => Hosting(table, command, facts); case Resign | AskToCancel | Agree | Refuse | CancelAlone | Forfeit => Ending(table, command, facts); case Strike | PlaceBall => Moving(table, command, facts); case CallPocket | ChooseGroup => Choosing(table, command, facts); case Start | Confirm => Starting(table, command, facts); case Rerack => } }
    //@ lemma AcceptedPhase(table: TableState, command: TableCommand, facts: TableFacts) requires TableRules.Sane(table) && table.Now < TableRules.Due(table) && command.Player != TableRules.Nobody ensures TableRules.WhyNot(table, command, facts) == Refusal.None ==> var after := TableRules.Do(table, command, facts); (Waits(after.Game) ==> Waits(table.Game) || !TableRules.IsConfirmed(table) || command.Kind == TableCommandKind.Rerack) && (command.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving) && (command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall ==> table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && facts.Fits) { if TableRules.WhyNot(table, command, facts) == Refusal.None { ItsPhase(table, command, facts); } }
    //@ lemma ItsTable(ready: RoomState, number: int32, command: TableCommand, facts: TableFacts, now: int64) requires RoomRules.Sane(ready, now) && number in ready.Tables && ready.Results < RoomRules.LastResult - 1 && command.Player != TableRules.Nobody && ready.Tables[number].Now == now && !TableRules.IsClosed(ready.Tables[number]) ensures var done := RoomRules.Do(ready, number, command, facts, now); var table := ready.Tables[number]; done.1 == TableRules.WhyNot(table, command, facts) && (number in done.0.Tables ==> done.0.Tables[number] == if done.1 == Refusal.None then TableRules.Do(table, command, facts) else TableRules.Refuse(table, command, done.1)) { AtOnce(ready, number, now); hide TableRules.Do, TableRules.WhyNot, TableRules.Advance; }
    /// <summary>A table that has just opened: racked, for show.</summary>
    //@ requires Shown()
    //@ ensures Fine(TableRules.NoGame(settings), result)
    //@ reveal Shown()
    public static TableBalls Opened(TableSettings settings) =>
        Racked(settings.Kind, new Deal(Racks.InOrder(), default, default, 1), Nothing());

    /// <summary>The balls as racked, before anyone has struck.</summary>
    //@ requires Shown() && IsDeal(deal) && IsStroke(stroke)
    //@ ensures result.Balls == Rack(kind, deal) && result.Racked == result.Balls && result.Deal == deal && result.Stroke == stroke
    //@ ensures forall game: RulesState :: Fine(game, result)
    //@ reveal Shown()
    private static TableBalls Racked(GameKind kind, Deal deal, Stroke stroke) => new(Rack(kind, deal), Rack(kind, deal), deal, stroke);

    //@ requires IsDeal(deal)
    private static Balls Rack(GameKind kind, Deal deal)
    {
        var balls = default(Balls);

        if (kind == GameKind.NineBall)
        {
            Racks.NineBall(ref balls, deal.Spots, deal.Right, deal.Down, 0);
        }
        else
        {
            Racks.EightBall(ref balls, 0);
        }

        return balls;
    }

    /// <summary>No shot.</summary>
    //@ ensures IsStroke(result)
    private static Stroke Nothing() => new(new Boost(false, false, Fix.One), Reports.Nothing(), PoolRules.CueBall, 0);

    /// <summary>How a new game is racked. In training every ball is exactly on its spot.</summary>
    //@ requires AreDraws(draws)
    //@ ensures IsDeal(result)
    private static Deal Dealt(bool training, Draws draws) => new(
        Racks.Shuffled(Racks.InOrder(), draws.Order, 2),
        training ? default : draws.Right,
        training ? default : draws.Down,
        draws.Power);

    // ---- what a command does ----

    /// <summary>What the rules have to know of the balls to judge a command. The rest of <paramref name="facts"/> stays.</summary>
    //@ requires Fine(table.Game, balls)
    public static TableFacts Facts(TableState table, in TableBalls balls, TableCommand command, Aim aim, TableFacts facts) => facts with
    {
        Fits = table.Game.Phase == RulesPhase.Aiming && command.Choice >= 0 && command.Choice < Table.Count && Fits(table, balls, command, aim),
        IsBreak = BetweenShots.IsUntouched(balls.Balls, balls.Racked, command.Choice),
    };

    /// <summary>The strike is one the controls can make; or the ball may go where it is put, which for a break is behind the line.</summary>
    //@ requires Fine(table.Game, balls) && table.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count
    private static bool Fits(TableState table, in TableBalls balls, TableCommand command, Aim aim) => command.Kind switch
    {
        TableCommandKind.Strike => Aiming.IsFair(balls.Balls, command.Choice, aim.Tip, aim.Offset, aim.Hint),
        TableCommandKind.PlaceBall => Placing.IsAllowed(
            balls.Balls,
            command.Choice,
            aim.Place,
            !table.Settings.Training && BetweenShots.IsUntouched(balls.Balls, balls.Racked, PoolRules.CueBall)),
        _ => false,
    };

    /// <summary>
    /// The balls once <paramref name="command"/>, which was accepted, has made <paramref name="after"/> of <paramref name="before"/>.
    /// A game is dealt when it starts, unless it starts as the last one did; but it is racked only once both tables have confirmed
    /// the start, so nobody sees how before. Training is racked when it starts, and each time the player asks: in the same order,
    /// with another draw for the break.
    /// </summary>
    //@ requires Shown() && Fine(before.Game, balls) && AreDraws(draws)
    //@ requires command.Kind == TableCommandKind.Strike || command.Kind == TableCommandKind.PlaceBall ==> before.Game.Phase == RulesPhase.Aiming && 0 <= command.Choice < Table.Count && Fits(before, balls, command, aim)
    //@ requires after.Game.Phase == RulesPhase.Aiming || after.Game.Phase == RulesPhase.ChoosingGroup ==> before.Game.Phase == RulesPhase.Aiming || before.Game.Phase == RulesPhase.ChoosingGroup || !TableRules.IsConfirmed(before) || command.Kind == TableCommandKind.Rerack
    //@ requires command.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving
    //@ ensures Fine(after.Game, result)
    //@ isolate
    public static TableBalls After(TableState before, TableState after, TableBalls balls, TableCommand command, Aim aim, Draws draws)
    {
        if (command.Kind == TableCommandKind.Strike)
        {
            return Struck(balls, command.Choice, aim);
        }

        if (command.Kind == TableCommandKind.PlaceBall)
        {
            return Put(balls, command.Choice, aim.Place);
        }

        var deal = after.GameNumber != before.GameNumber && !after.SameStart ? Dealt(after.Settings.Training, draws)
            : command.Kind == TableCommandKind.Rerack ? balls.Deal with { Power = draws.Power }
            : balls.Deal;

        return TableRules.IsConfirmed(after) && (!TableRules.IsConfirmed(before) || command.Kind == TableCommandKind.Rerack)
            ? Racked(after.Settings.Kind, deal, balls.Stroke)
            : balls with { Deal = deal };
    }

    //@ requires WholeShot.Legal(balls.Balls) && 0 <= number < Table.Count && TableArea.Lies(place) && (forall i :: 0 <= i < Table.Count && i != number ==> !Placing.Touching(balls.Balls[i], place))
    //@ ensures result == balls.(Balls := Placing.Put(balls.Balls, number, place))
    private static TableBalls Put(TableBalls balls, int number, Vec place)
    {
        var after = balls.Balls;
        Placing.Put(ref after, number, place);

        return balls with { Balls = after };
    }

    /// <summary>
    /// The cue strikes. The game's draw varies the power of a break, and of any other shot with the break's extra power; that one's
    /// pull is made longer first. The rest of the table is as it was.
    /// </summary>
    //@ requires Shown() && WholeShot.Legal(balls.Balls) && WholeShot.Legal(balls.Racked) && WholeShot.AllStill(balls.Balls) && IsDeal(balls.Deal) && 0 <= number < Table.Count
    //@ requires Aiming.IsFair(balls.Balls, number, aim.Tip, aim.Offset, aim.Hint)
    //@ ensures WholeShot.Legal(result.Balls) && IsStroke(result.Stroke) && result.Racked == balls.Racked && result.Deal == balls.Deal
    public static TableBalls Struck(TableBalls balls, int number, Aim aim)
    {
        var boosted = Aiming.IsBoosted(balls.Balls, balls.Racked, number, aim.Hint);
        var varies = boosted || BetweenShots.IsUntouched(balls.Balls, balls.Racked, number);
        var after = balls.Balls;
        //@ by ALegalStrike(aim, boosted, varies, balls.Deal.Power)
        WholeShot.Begin(ref after, number, TipOf(aim, boosted, varies, balls.Deal.Power), aim.Offset);

        return balls with { Balls = after, Stroke = new Stroke(new Boost(boosted, boosted, Fix.One), Reports.Nothing(), number, 0) };
    }

    /// <summary>Where the cue's tip really is as it strikes.</summary>
    //@ requires Aiming.IsPulled(aim.Tip) && 1 <= power <= Unit && Strike.IsLegal(Pulled(aim.Tip, boosted), aim.Offset)
    private static Vec TipOf(Aim aim, bool boosted, bool varies, int power) =>
        varies ? Strike.Varied(Pulled(aim.Tip, boosted), aim.Offset, boosted, power) : Pulled(aim.Tip, boosted);

    //@ requires Aiming.IsPulled(tip)
    private static Vec Pulled(Vec tip, bool boosted) => boosted ? Aiming.Stretched(tip) : tip;

    // ---- a shot, tick by tick ----

    /// <summary>The next tick of a shot. All that happens in it is in <paramref name="log"/>. Gives whether the shot goes on.</summary>
    //@ requires WholeShot.Legal(balls.Balls) && WholeShot.Legal(balls.Racked) && IsDeal(balls.Deal) && IsStroke(balls.Stroke)
    //@ ensures WholeShot.Legal(result.1.Balls) && IsStroke(result.1.Stroke) && result.1.Racked == balls.Racked && result.1.Deal == balls.Deal && (!result.0 ==> WholeShot.AllStill(result.1.Balls))
    //@ ensures 0 <= result.3 <= Table.LogSize && Table.Real(result.2, result.3)
    //@ reveal Table.Real()
    public static bool Roll(ref TableBalls balls, ref ContactLog log, ref int logged)
    {
        var after = balls.Balls;
        var stroke = balls.Stroke;
        var boost = stroke.Boost;
        logged = 0;
        var goesOn = WholeShot.Next(ref after, ref boost, ref log, ref logged, stroke.Tick);
        balls = balls with
        {
            Balls = after,
            Stroke = new Stroke(boost, Reports.With(stroke.Report, log, logged, stroke.Struck), stroke.Struck, goesOn ? stroke.Tick + 1 : 0),
        };

        return goesOn;
    }

    /// <summary>What the rules judge a shot by, once every ball is still.</summary>
    //@ requires IsStroke(balls.Stroke)
    //@ ensures -1 <= result.FirstHit < 32
    public static Shot ShotOf(in TableBalls balls) =>
        BetweenShots.ForTheRules(balls.Stroke.Report, BetweenShots.IsUntouched(balls.Balls, balls.Racked, PoolRules.CueBall));

    /// <summary>The balls once a shot has been judged: <paramref name="back"/> go back to their spots.</summary>
    //@ requires Shown() && WholeShot.Legal(balls.Balls) && WholeShot.AllStill(balls.Balls)
    //@ ensures result == balls.(Balls := result.Balls) && WholeShot.Legal(result.Balls) && WholeShot.AllStill(result.Balls)
    //@ by ALegalReturn(balls.Balls, back)
    public static TableBalls Judged(TableBalls balls, uint back)
    {
        var after = balls.Balls;
        BetweenShots.PutBack(ref after, back);

        return balls with { Balls = after };
    }

    // ---- in a room ----

    /// <summary>
    /// A command for table <paramref name="number"/>, whose balls are <paramref name="balls"/>: what becomes of the room and of
    /// them, and why it was refused if it was.
    /// </summary>
    /// <param name="room">The room as it is.</param>
    /// <param name="balls">The table's balls as they are.</param>
    /// <param name="number">The table's number.</param>
    /// <param name="command">The command.</param>
    /// <param name="aim">What else a move says.</param>
    /// <param name="outside">What the balls don't tell: whether an invitation reaches its player, and the seat drawn for the first shot.</param>
    /// <param name="draws">Drawn for this command, in case it starts a game.</param>
    /// <param name="now">The time, in milliseconds.</param>
    //@ requires Shown() && RoomRules.Sane(room, now) && command.Player != TableRules.Nobody && room.Results < RoomRules.LastResult - 2 && AreDraws(draws)
    //@ requires number in room.Tables ==> Fine(room.Tables[number].Game, balls)
    //@ ensures RoomRules.Sane(result.0, now) && room.Results <= result.0.Results <= room.Results + 2
    //@ ensures number in result.0.Tables ==> Fine(result.0.Tables[number].Game, result.1)
    //@ isolate
    public static (RoomState Room, TableBalls Balls, Refusal Why) Do(RoomState room, TableBalls balls, int number, TableCommand command, Aim aim, TableFacts outside, Draws draws, long now)
    {
        if (!room.Tables.ContainsKey(number))
        {
            return (room, balls, Refusal.Closed);
        }

        var ready = RoomRules.Advance(room, number, now);

        if (!ready.Tables.ContainsKey(number))
        {
            return (ready, balls, Refusal.Closed);
        }

        var before = ready.Tables[number];
        //@ by InARoom(room, number, now)
        //@ by TimeOnly(room.Tables[number], now)
        //@ by ItsTable(ready, number, command, Facts(before, balls, command, aim, outside), now)
        //@ by AcceptedPhase(before, command, Facts(before, balls, command, aim, outside))
        var done = RoomRules.Do(ready, number, command, Facts(before, balls, command, aim, outside), now);

        return done.Why == Refusal.None && done.Room.Tables.ContainsKey(number)
            ? (done.Room, After(before, done.Room.Tables[number], balls, command, aim, draws), Refusal.None)
            : (done.Room, balls, done.Why);
    }

    /// <summary>
    /// A tick at table <paramref name="number"/>, whose balls are <paramref name="balls"/>. If its balls move they move on, and once
    /// they have stopped the shot is judged. Gives whether they still move.
    /// </summary>
    //@ requires Shown() && RoomRules.Sane(room, now) && room.Results < RoomRules.LastResult - 2
    //@ requires number in room.Tables ==> Fine(room.Tables[number].Game, balls) && (room.Tables[number].Game.Phase == RulesPhase.Moving ==> 0 <= room.Tables[number].Game.Fouls0 < PoolRules.LosingFoul && 0 <= room.Tables[number].Game.Fouls1 < PoolRules.LosingFoul)
    //@ ensures RoomRules.Sane(result.1, now) && room.Results <= result.1.Results <= room.Results + 2
    //@ ensures number in result.1.Tables ==> Fine(result.1.Tables[number].Game, result.2)
    //@ ensures 0 <= result.4 <= Table.LogSize && Table.Real(result.3, result.4)
    //@ reveal Table.Real()
    //@ isolate
    public static bool Tick(ref RoomState room, ref TableBalls balls, int number, ref ContactLog log, ref int logged, long now)
    {
        logged = 0;

        if (!room.Tables.ContainsKey(number))
        {
            return false;
        }

        //@ by InARoom(room, number, now)
        //@ by TimeOnly(room.Tables[number], now)
        room = RoomRules.Advance(room, number, now);

        if (!room.Tables.ContainsKey(number) || room.Tables[number].Game.Phase != RulesPhase.Moving)
        {
            return false;
        }

        var goesOn = Roll(ref balls, ref log, ref logged);

        if (goesOn)
        {
            return true;
        }

        var over = RoomRules.ShotOver(room, number, ShotOf(balls), now);
        room = over.Room;
        balls = Judged(balls, over.Respot);

        return false;
    }

    // ---- what is sent ----

    /// <summary>
    /// The balls as the players may know them: how the game is dealt, and its break's draw, only once both tables have confirmed
    /// the start.
    /// </summary>
    public static TableBalls Seen(TableState table, TableBalls balls) =>
        TableRules.IsConfirmed(table) ? balls : balls with { Deal = new Deal(default, default, default, 0) };
}
