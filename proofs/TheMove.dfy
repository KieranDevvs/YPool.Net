include "Kernel.dfy"
include "InStep.dfy"
include "WhatScreensShow.dfy"
include "TheAim.dfy"
include "RulesOfTheControls.dfy"

// T44 and T19 meet: every move a player's screen sends is one the server takes, if it gets there in time (T45_OfferedIsTaken).
module TheMove {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened RulesOfTheControls
  import Aiming
  import BallSet
  import BetweenShots
  import Controls
  import InStep
  import Placing
  import PoolRules
  import Screens
  import Table
  import TableRules
  import A = TheAim
  import WhatScreensShow
  import TR = TableReached
  import ST = SameTable
  import SR = SameRoom
  import Scoring

  // ---- what the controls go by is what the rules allow ----

  lemma T44_Movable(game: RulesState, seat: int32, ball: int32)
    requires 0 <= ball < Table.Count
    ensures PoolRules.MayPlace(game, seat, ball) <==> PoolRules.MayMove(game, seat, RulesPhase.Aiming) && BallSet.Has(PoolRules.Movable(game), ball)
  {
    assert BallSet.Has(PoolRules.CueBallSet, ball) <==> ball == 0 by { InStep.BallSets.SetOnly(0); InStep.BallSets.SetHas(BallSet.Only(0), ball); reveal BallSet.Only; }
    InStep.BallSets.HasNone(ball);
  }

  // After the news has been followed, it is followed: so it is enough to look at controls that know of it.
  lemma FollowTwice(s: ControlState, l: Lineup, b: Balls)
    requires Controls.Sane(s) && Controls.Ready(b)
    ensures var now := Controls.Follow(s, l, b); (l.Shot == 0 <==> now.Stage == ControlStage.Off) && (l.Shot != 0 ==> GoesOn(now, l, b))
  { T44_TheGameLaysTheCue(s, l, b); hide Controls.FirstCue; }
  lemma AsIfFollowed(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Controls.Sane(s) && Controls.Ready(b) && l.Shot != 0
    ensures Controls.Next(s, l, b, i) == Controls.Next(Controls.Follow(s, l, b), l, b, i) && GoesOn(Controls.Follow(s, l, b), l, b)
  {
    FollowTwice(s, l, b);
    NothingNews(Controls.Follow(s, l, b), l, b);
    hide Controls.Follow, Controls.Press, Controls.Drag, Controls.Release, Controls.KeyDown, Controls.Answered, Controls.Tick, Controls.TakeAway, Controls.Tell;
  }

  // ---- what is sent is what the screen may offer, and the server takes ----

  function Lines(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls): Lineup
    requires ST.Valid(t) && 0 <= elapsed <= TableRules.LastTime
  { Controls.LineupOf(Screens.Seen(t, v), v, elapsed, b, racked) }
  ghost predicate Fit(t: TableState, v: int32, elapsed: int64, b: Balls)
  {
    ST.Valid(t) && 0 <= elapsed && t.Now + elapsed <= TableRules.LastTime && Controls.Ready(b) && InStep.Agree(b, Screens.Seen(t, v).Game)
  }
  // The command that a message is.
  function AsCommand(t: TableState, v: int32, m: Sent): TableCommand
  {
    TableCommand(if m.Kind == SentKind.Strike then TableCommandKind.Strike else if m.Kind == SentKind.PlaceBall then TableCommandKind.PlaceBall else TableCommandKind.CallPocket,
      v, Screens.Seen(t, v).Opening, Screens.Seen(t, v).GameNumber, m.Shot, 0, if m.Kind == SentKind.CallPocket then m.Pocket else m.Ball, false)
  }

  // While a shot is theirs: whose it is, and that the table is there and their game is on.
  ghost predicate IsOn(t: TableState, v: int32, elapsed: int64, shot: int) requires ST.Valid(t) && 0 <= elapsed <= TableRules.LastTime
  {
    var seen := Screens.Seen(t, v); v != 0 && v in t.There && WhatScreensShow.SameAsServer(seen, t) && seen.Game == t.Game && TableRules.SeatOf(seen, v) in {0, 1} && shot == seen.Turn && PoolRules.MayMove(seen.Game, TableRules.SeatOf(seen, v), RulesPhase.Aiming) && (!TableRules.HasClock(seen) || Screens.TimeShown(seen, elapsed) > 0)
  }
  lemma Theirs(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls)
    requires Fit(t, v, elapsed, b)
    ensures Lines(t, v, elapsed, b, racked).Shot != 0 ==> IsOn(t, v, elapsed, Lines(t, v, elapsed, b, racked).Shot)
  {
    if v != 0 && v !in t.There { WhatScreensShow.NotSeated(t, v); }
    if v in t.There { WhatScreensShow.T16_EveryoneThere(t, v); }
    hide TR.Reached, BetweenShots.IsUntouched, PoolRules.Movable, PoolRules.CallsPocket, Controls.TargetOf;
  }

  // The ball the cue is on may be struck.
  lemma TheirBall(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls, s: ControlState)
    requires Fit(t, v, elapsed, b) && Controls.Sane(s) && Lines(t, v, elapsed, b, racked).Shot != 0 && GoesOn(s, Lines(t, v, elapsed, b, racked), b) && s.Stage != ControlStage.Struck && s.Ball != Controls.NoBall
    ensures PoolRules.MayStrike(Screens.Seen(t, v).Game, TableRules.SeatOf(Screens.Seen(t, v), v), s.Ball)
  {
    Theirs(t, v, elapsed, b, racked);
    var seen, l := Screens.Seen(t, v), Lines(t, v, elapsed, b, racked);
    assert l.AnyBall == seen.Game.Training by { hide TR.Reached; }
    assert s.Ball == Controls.BallToStrike(s.Ball, l, b);
    assert Table.IsInPlay(b[s.Ball]) <==> BallSet.Has(seen.Game.OnTable, s.Ball);
    hide Lines, Fit, TR.Reached;
  }

  // What the server asks of a move, besides that the ball fits: all of it is so.
  lemma MayBeOffered(t: TableState, v: int32, elapsed: int64, c: TableCommand)
    requires ST.Valid(t) && 0 <= elapsed && t.Now + elapsed <= TableRules.LastTime && IsOn(t, v, elapsed, c.Turn) && c.Player == v && c.Opening == t.Opening && c.Game == t.GameNumber
    requires var seat := TableRules.SeatOf(Screens.Seen(t, v), v); 0 <= c.Choice < 16 && ((c.Kind == TableCommandKind.Strike && PoolRules.MayStrike(t.Game, seat, c.Choice)) || (c.Kind == TableCommandKind.PlaceBall && PoolRules.MayPlace(t.Game, seat, c.Choice)) || (c.Kind == TableCommandKind.CallPocket && PoolRules.MayCall(t.Game, seat, c.Choice)))
    ensures Screens.Offers(Screens.Seen(t, v), c, true, elapsed)
  {
    var seen := Screens.Seen(t, v);
    var later := TableRules.Pass(seen, seen.Now + elapsed);
    assert later.Opening == seen.Opening && later.There == seen.There && later.Game == seen.Game && later.GameNumber == seen.GameNumber && later.Turn == seen.Turn && TableRules.SeatOf(later, v) == TableRules.SeatOf(seen, v);
    assert seen.There != [];
    hide TR.Reached, PoolRules.MayStrike, PoolRules.MayPlace, PoolRules.MayCall, TableRules.Pass;
  }

  // THE THEOREM (T44, T29, T19): whatever the player does, a strike, a placed ball or a called pocket that goes from their screen is
  // one that it offers for the shot that is on, and it passes the server's own checks of the aim or the place.
  lemma T44_SentIsOffered(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls, s: ControlState, i: Input)
    requires Fit(t, v, elapsed, b) && Controls.Sane(s)
    ensures var l := Lines(t, v, elapsed, b, racked); var m := Controls.Next(s, l, b, i).1;
      m.Kind == SentKind.Strike || m.Kind == SentKind.PlaceBall || m.Kind == SentKind.CallPocket ==> v != 0 && Screens.Offers(Screens.Seen(t, v), AsCommand(t, v, m), true, elapsed) && PassesChecks(m, l, b)
  {
    var l := Lines(t, v, elapsed, b, racked);
    if l.Shot == 0 { T44_ShotLost(s, l, b, i); return; }
    AsIfFollowed(s, l, b, i);
    var now := Controls.Follow(s, l, b);
    var m := Controls.Next(now, l, b, i).1;
    Theirs(t, v, elapsed, b, racked);
    if m.Kind == SentKind.Strike { StrikeOffered(t, v, elapsed, b, racked, now, i); }
    else if m.Kind == SentKind.PlaceBall { PlaceOffered(t, v, elapsed, b, racked, now, i); }
    else if m.Kind == SentKind.CallPocket { CallOffered(t, v, elapsed, b, racked, now, i); }
    hide *;
  }
  ghost predicate PassesChecks(m: Sent, l: Lineup, b: Balls) requires Controls.Ready(b)
  {
    && (m.Kind == SentKind.Strike ==> 0 <= m.Ball < Table.Count && Aiming.IsFair(b, m.Ball, m.At, m.Spin, m.Hint))
    && (m.Kind == SentKind.PlaceBall ==> 0 <= m.Ball < Table.Count && Placing.IsAllowed(b, m.Ball, m.At, l.BehindLine))
  }
  lemma StrikeOffered(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls, s: ControlState, i: Input)
    requires Fit(t, v, elapsed, b) && Controls.Sane(s) && Lines(t, v, elapsed, b, racked).Shot != 0 && GoesOn(s, Lines(t, v, elapsed, b, racked), b) && Controls.Next(s, Lines(t, v, elapsed, b, racked), b, i).1.Kind == SentKind.Strike
    ensures var l := Lines(t, v, elapsed, b, racked); var m := Controls.Next(s, l, b, i).1; v != 0 && Screens.Offers(Screens.Seen(t, v), AsCommand(t, v, m), true, elapsed) && PassesChecks(m, l, b)
  {
    hide *;
    assert ST.Valid(t) && 0 <= elapsed <= TableRules.LastTime && Controls.Ready(b) by { ItIsThere(t, v, elapsed, b); }
    var l := Lines(t, v, elapsed, b, racked);
    var m := Controls.Next(s, l, b, i).1;
    StrikeIs(s, l, b, i);
    Theirs(t, v, elapsed, b, racked);
    TheirBall(t, v, elapsed, b, racked, s);
    assert PassesChecks(m, l, b) by { reveal PassesChecks; }
    assert m.Shot == l.Shot by { reveal GoesOn; }
    reveal IsOn, AsCommand, WhatScreensShow.SameAsServer, Table.Count, Fit;
    MayBeOffered(t, v, elapsed, AsCommand(t, v, m));
  }
  lemma ItIsThere(t: TableState, v: int32, elapsed: int64, b: Balls) requires Fit(t, v, elapsed, b) ensures ST.Valid(t) && 0 <= elapsed <= TableRules.LastTime && Controls.Ready(b) {}
  lemma StrikeIs(s: ControlState, l: Lineup, b: Balls, i: Input)
    requires Controls.Sane(s) && Controls.Ready(b) && GoesOn(s, l, b) && Controls.Next(s, l, b, i).1.Kind == SentKind.Strike
    ensures var m := Controls.Next(s, l, b, i).1; m.Shot == s.Shot && m.Ball == s.Ball && 0 <= s.Ball < Table.Count && s.Ball != Controls.NoBall && s.Stage != ControlStage.Struck && Aiming.IsFair(b, m.Ball, m.At, m.Spin, m.Hint)
  {
    hide *;
    var m := Controls.Next(s, l, b, i).1;
    T44_StrikeSent(s, l, b, i);
    assert s.Stage == ControlStage.Aiming && 0 <= s.Ball < Table.Count && s.Ball != Controls.NoBall by { reveal LetsFly, Controls.Sane, Controls.Fit, Table.Count, Controls.NoBall; }
    FairlySent(s, b, m);
  }
  lemma FairlySent(s: ControlState, b: Balls, m: Sent)
    requires Controls.Sane(s) && Controls.Ready(b) && 0 <= s.Ball < Table.Count && Aiming.IsPulled(Controls.TipOf(s.Cue, s.Pull))
    requires m == Controls.Nothing().(Kind := SentKind.Strike, Shot := s.Shot, Ball := s.Ball, At := Controls.TipOf(s.Cue, s.Pull), Spin := Controls.SpinOf(s.Mark), Hint := Aiming.Ahead(b, s.Ball, Controls.TipOf(s.Cue, s.Pull)).Ball)
    ensures Aiming.IsFair(b, m.Ball, m.At, m.Spin, m.Hint)
  { A.T29_SentIsFair(b, s.Ball, s.Cue, s.Pull, s.Mark); hide Aiming.IsFair, Aiming.IsPulled, Aiming.Ahead, Controls.TipOf, Controls.SpinOf; }
  lemma PlaceOffered(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls, s: ControlState, i: Input)
    requires Fit(t, v, elapsed, b) && Controls.Sane(s) && Lines(t, v, elapsed, b, racked).Shot != 0 && GoesOn(s, Lines(t, v, elapsed, b, racked), b) && Controls.Next(s, Lines(t, v, elapsed, b, racked), b, i).1.Kind == SentKind.PlaceBall
    ensures var l := Lines(t, v, elapsed, b, racked); var m := Controls.Next(s, l, b, i).1; v != 0 && Screens.Offers(Screens.Seen(t, v), AsCommand(t, v, m), true, elapsed) && PassesChecks(m, l, b)
  {
    var l := Lines(t, v, elapsed, b, racked);
    T44_BallSent(s, l, b, i);
    Theirs(t, v, elapsed, b, racked);
    assert l.Movable == PoolRules.Movable(Screens.Seen(t, v).Game);
    T44_Movable(t.Game, TableRules.SeatOf(Screens.Seen(t, v), v), s.Carried);
    MayBeOffered(t, v, elapsed, AsCommand(t, v, Controls.Next(s, l, b, i).1));
    hide Controls.Next, Placing.IsAllowed, Screens.Offers, PoolRules.MayPlace, TR.Reached, Controls.LineupOf, PoolRules.Movable;
  }
  lemma CallOffered(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls, s: ControlState, i: Input)
    requires Fit(t, v, elapsed, b) && Controls.Sane(s) && Lines(t, v, elapsed, b, racked).Shot != 0 && GoesOn(s, Lines(t, v, elapsed, b, racked), b) && Controls.Next(s, Lines(t, v, elapsed, b, racked), b, i).1.Kind == SentKind.CallPocket
    ensures var l := Lines(t, v, elapsed, b, racked); var m := Controls.Next(s, l, b, i).1; v != 0 && Screens.Offers(Screens.Seen(t, v), AsCommand(t, v, m), true, elapsed) && PassesChecks(m, l, b)
  {
    var l := Lines(t, v, elapsed, b, racked);
    T44_PocketCalled(s, l, b, i);
    Theirs(t, v, elapsed, b, racked);
    assert l.Calls == PoolRules.CallsPocket(Screens.Seen(t, v).Game);
    MayBeOffered(t, v, elapsed, AsCommand(t, v, Controls.Next(s, l, b, i).1));
    hide Controls.Next, Screens.Offers, TR.Reached, Controls.LineupOf, PoolRules.CallsPocket;
  }

  // ---- and while a shot is theirs, the controls are live ----

  // A game that both tables have confirmed has a turn with a number.
  predicate Numbered(t: TableState) { t.Turn >= 0 && (TableRules.IsConfirmed(t) ==> t.Turn >= 1) }
  // Either nothing about it changes, or a new turn begins, or the game is over or not yet confirmed.
  predicate TurnsOn(t: TableState, u: TableState) { (u.Turn == t.Turn && (TableRules.IsConfirmed(u) ==> TableRules.IsConfirmed(t))) || u.Turn == TableRules.After(t.Turn) }
  lemma StaysNumbered(t: TableState, u: TableState) requires Numbered(t) && TurnsOn(t, u) ensures Numbered(u) {}

  lemma AsItOpens(opening: int32, settings: TableSettings, maker: int32, now: int64) requires 0 <= now <= TableRules.LastTime && TableRules.IsOffered(settings) ensures Numbered(TableRules.Open(opening, settings, maker, now)) {}
  lemma TakenOff(t: TableState, player: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) ensures var u := TableRules.TakeOff(t, player); u.Turn == t.Turn && u.Game == t.Game { hide TableRules.Sane, TableRules.Due; }
  lemma Pressed(t: TableState, seat: int32, draw: int32) requires !TableRules.IsRunning(t) && TableRules.Sane(t) && t.Now < TableRules.Due(t) && seat in {0, 1} && TableRules.SeatAt(t, seat).Sitter != TableRules.Nobody ensures TurnsOn(t, TableRules.Press(t, seat, draw)) {}
  lemma Confirmed(t: TableState, seat: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && seat in {0, 1} && TableRules.SeatAt(t, seat).Sitter != TableRules.Nobody ensures TurnsOn(t, TableRules.Confirm(t, seat)) { hide PoolRules.Confirm; }
  lemma Ended(t: TableState, game: RulesState) requires TableRules.Sane(t) && game.Phase == RulesPhase.Over ensures TurnsOn(t, TableRules.End(t, game)) && TableRules.End(t, game).Turn == t.Turn && TableRules.End(t, game).Game == game
  {
    var ended := t.(Game := game, Last0 := t.Seat0.Owner, Last1 := t.Seat1.Owner, Seat0 := TableRules.Idle(t.Seat0.Sitter), Seat1 := TableRules.Idle(t.Seat1.Sitter));
    assert TableRules.Sane(ended) && ended.Now < TableRules.Due(ended);
    var first := if t.Seat0.ToLeave then TableRules.TakeOff(ended, t.Seat0.Owner) else ended;
    if t.Seat0.ToLeave { TakenOff(ended, t.Seat0.Owner); }
    if t.Seat1.ToLeave { TakenOff(first, t.Seat1.Owner); }
    hide TableRules.TakeOff, TableRules.Sane, TableRules.Due;
  }
  lemma SatDown(t: TableState, player: int32, seat: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && seat in {0, 1} && player != TableRules.Nobody ensures TurnsOn(t, TableRules.Sit(t, player, seat)) {}
  lemma Emptied(t: TableState, seat: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && seat in {0, 1} ensures TableRules.EmptySeat(t, seat).Turn == t.Turn && TableRules.EmptySeat(t, seat).Game == t.Game { hide TableRules.Sane, TableRules.Due; }
  lemma StoodUp(t: TableState, seat: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && seat in {0, 1} ensures TurnsOn(t, TableRules.Stand(t, seat))
  {
    var over := PoolRules.Cancel(t.Game);
    if t.Game.Phase == RulesPhase.Confirming && !TableRules.SeatAt(t, seat).Confirmed { assert over.Phase == RulesPhase.Over; Ended(t, over); Emptied(TableRules.End(t, over), seat); } else { Emptied(t, seat); }
    hide TableRules.End, TableRules.EmptySeat, TableRules.Sane, TableRules.Due, PoolRules.Cancel;
  }
  lemma Left(t: TableState, player: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) ensures TurnsOn(t, TableRules.Leave(t, player))
  {
    var seat := TableRules.SeatOf(t, player);
    if seat >= 0 { StoodUp(t, seat); TakenOff(TableRules.Stand(t, seat), player); } else { TakenOff(t, player); }
    hide TableRules.Stand, TableRules.TakeOff, TableRules.Sane, TableRules.Due;
  }
  lemma BootedOut(t: TableState, other: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) ensures TurnsOn(t, TableRules.Boot(t, other))
  {
    var there, over := other in t.There, PoolRules.Cancel(t.Game);
    var barred := t.(Invited := t.Invited - {other}, Barred := t.Barred + {other}, Told := if there then t.Told + {other} else t.Told, Unaware := if !there && other in t.Invited then t.Unaware + {other} else t.Unaware);
    assert TableRules.Sane(barred) && barred.Now < TableRules.Due(barred);
    var off := if t.Game.Phase == RulesPhase.Confirming && (t.Seat0.Owner == other || t.Seat1.Owner == other) then TableRules.End(barred, over) else barred;
    if t.Game.Phase == RulesPhase.Confirming { assert over.Phase == RulesPhase.Over; Ended(barred, over); }
    if there { SameWithout(off, other); TakenOff(TableRules.WithoutInvitation(off, other), other); }
    hide TableRules.End, TableRules.TakeOff, TableRules.Sane, TableRules.Due, PoolRules.Cancel;
  }
  lemma SameWithout(t: TableState, player: int32) requires TableRules.Sane(t) && t.Now < TableRules.Due(t) ensures var u := TableRules.WithoutInvitation(t, player); TableRules.Sane(u) && u.Now < TableRules.Due(u) && u.Turn == t.Turn && u.Game == t.Game {}
  // What the server has checked before it lets a command through.
  lemma WhatWasAsked(t: TableState, c: TableCommand, f: TableFacts)
    requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && c.Player != TableRules.Nobody && TableRules.WhyNot(t, c, f) == Refusal.None
    ensures c.Kind == TableCommandKind.Start ==> !TableRules.IsRunning(t) && TableRules.SeatOf(t, c.Player) in {0, 1}
    ensures c.Kind in {TableCommandKind.Confirm, TableCommandKind.Stand, TableCommandKind.Resign} ==> TableRules.SeatOf(t, c.Player) in {0, 1}
    ensures c.Kind == TableCommandKind.Sit ==> c.Choice in {0, 1}
    ensures c.Kind in {TableCommandKind.Resign, TableCommandKind.Forfeit} ==> TableRules.IsRunning(t)
  {}
  lemma AfterACommand(t: TableState, c: TableCommand, f: TableFacts)
    requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && c.Player != TableRules.Nobody && TableRules.WhyNot(t, c, f) == Refusal.None && Numbered(t)
    ensures Numbered(TableRules.Do(t, c, f))
  {
    var seat := TableRules.SeatOf(t, c.Player);
    WhatWasAsked(t, c, f);
    match c.Kind
    case Start => Pressed(t, seat, f.Draw);
    case Confirm => Confirmed(t, seat);
    case Sit => SatDown(t, c.Player, c.Choice);
    case Stand => StoodUp(t, seat);
    case Leave => Left(t, c.Player);
    case LeaveRoom => if c.Player in t.There { Left(t, c.Player); }
    case Boot => BootedOut(t, c.Other);
    case Resign => Ended(t, PoolRules.Resign(t.Game, seat));
    case Forfeit => Ended(t, PoolRules.Resign(t.Game, PoolRules.OtherSeat(seat)));
    case Agree => Ended(t, PoolRules.Cancel(t.Game));
    case CancelAlone => Ended(t, PoolRules.Cancel(t.Game));
    case _ => {}
    hide TableRules.Press, TableRules.Confirm, TableRules.Sit, TableRules.Stand, TableRules.Leave, TableRules.Boot, TableRules.End;
    assert TurnsOn(t, TableRules.Do(t, c, f));
  }
  lemma AsTimePasses(t: TableState, now: int64)
    requires TableRules.Sane(t) && t.Now <= now <= TableRules.LastTime && t.Now < TableRules.Due(t) && Numbered(t)
    ensures Numbered(TableRules.Advance(t, now))
  { InTime(t, now); }
  lemma InTime(t: TableState, now: int64)
    requires TableRules.Sane(t) && t.Now <= now <= TableRules.LastTime && t.Now < TableRules.Due(t) && Numbered(t)
    ensures Numbered(TableRules.Advance_Loop1(t, now))
    decreases if TableRules.Due(t) <= now then now - t.Since + 1 else 0
  {
    if TableRules.Due(t) <= now {
      var due := TableRules.Pass(t, TableRules.Due(t));
      Elapsed(due);
      InTime(TableRules.Elapse(due), now);
    }
    hide TableRules.Elapse;
  }
  lemma Elapsed(t: TableState) requires TableRules.Sane(t) && TableRules.Due(t) == t.Now && Numbered(t) ensures Numbered(TableRules.Elapse(t))
  {
    var over, u := PoolRules.Cancel(t.Game), TableRules.Elapse(t);
    if t.Game.Phase == RulesPhase.Confirming || TableRules.GivenUp(t) <= t.Now { assert over.Phase == RulesPhase.Over; Ended(t, over); assert u == TableRules.End(t, over); }
    else { assert u.Turn == TableRules.After(t.Turn); }
    StaysNumbered(t, u);
    hide TableRules.End, TableRules.Sane, TableRules.Due, TableRules.GivenUp, PoolRules.Cancel, PoolRules.TimeOut;
  }

  // Once a shot has been judged.
  lemma AfterAShot(t: TableState, shot: Shot)
    requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && t.Game.Phase == RulesPhase.Moving && -1 <= shot.FirstHit < 32 && Numbered(t)
    requires 0 <= t.Game.Fouls0 < PoolRules.LosingFoul && 0 <= t.Game.Fouls1 < PoolRules.LosingFoul
    ensures Numbered(TableRules.ShotOver(t, shot).0)
  {
    var judged := PoolRules.Judge(t.Game, shot);
    if judged.State.Phase == RulesPhase.Over { Ended(t, judged.State); }
    hide TableRules.End, TableRules.Sane, TableRules.Due, PoolRules.Judge;
  }

  // From the moment a table opens, whatever happens there, a turn being played has its own number.
  lemma T44_AlwaysNumbered(t: TableState, es: seq<SR.Event>)
    requires ST.Valid(t) && Numbered(t) && SR.CanHappen(t, es)
    ensures ST.Valid(SR.InTheCode(t, es)) && Numbered(SR.InTheCode(t, es))
    decreases |es|
  {
    if es != [] { SR.SameNext(t, es[0]); NumberedAfter(t, es[0]); T44_AlwaysNumbered(SR.After(t, es[0]), es[1..]); }
    hide ST.Valid, SR.After, SR.MayHappen, Numbered;
  }
  lemma NumberedAfter(t: TableState, e: SR.Event)
    requires ST.Valid(t) && Numbered(t) && SR.MayHappen(t, e)
    ensures Numbered(SR.After(t, e))
  {
    match e
    case Asked(c, f) => if TableRules.WhyNot(t, c, f) == Refusal.None { AfterACommand(t, c, f); } else { NoneTheWiser(t, c, TableRules.WhyNot(t, c, f)); }
    case Stopped(s) => FewFouls(t, s); AfterAShot(t, s);
    case Time(now) => AsTimePasses(t, now);
    hide TableRules.WhyNot, TableRules.Do, TableRules.Refuse, TableRules.ShotOver, TableRules.Advance;
  }
  lemma NoneTheWiser(t: TableState, c: TableCommand, why: Refusal) ensures TableRules.Refuse(t, c, why).Turn == t.Turn && TableRules.Refuse(t, c, why).Game == t.Game {}
  lemma FewFouls(t: TableState, s: Shot)
    requires ST.Valid(t) && t.Game.Phase == RulesPhase.Moving && Scoring.ValidShot(t.Game, s)
    ensures 0 <= t.Game.Fouls0 < PoolRules.LosingFoul && 0 <= t.Game.Fouls1 < PoolRules.LosingFoul && -1 <= s.FirstHit < 32
  { assert TR.PlayFits(ST.AsTable(t)); }

  // So whenever a shot is theirs and their clock still runs, their controls are for it.
  lemma T44_TheyAreLive(t: TableState, v: int32, elapsed: int64, b: Balls, racked: Balls, s: ControlState)
    requires Fit(t, v, elapsed, b) && Controls.Sane(s) && Numbered(t) && v != 0
    ensures var seat := TableRules.SeatOf(t, v); var live := seat >= 0 && PoolRules.MayMove(t.Game, seat, RulesPhase.Aiming) && (!TableRules.HasClock(t) || Screens.TimeShown(t, elapsed) > 0);
      if live then Controls.Follow(s, Lines(t, v, elapsed, b, racked), b).Shot == t.Turn != 0 else Controls.Follow(s, Lines(t, v, elapsed, b, racked), b).Stage == ControlStage.Off
  {
    if v !in t.There { WhatScreensShow.NotSeated(t, v); } else { WhatScreensShow.T16_EveryoneThere(t, v); }
    T44_TheGameLaysTheCue(s, Lines(t, v, elapsed, b, racked), b);
    hide TR.Reached, Controls.Follow, BetweenShots.IsUntouched, PoolRules.Movable, PoolRules.CallsPocket, Controls.TargetOf;
  }
}
