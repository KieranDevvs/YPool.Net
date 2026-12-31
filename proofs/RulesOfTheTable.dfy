include "TableReached.dfy"
// The plan's rules around the game (T28, T33 to T38, T40, T43 and T46), one theorem each, for every table that can be reached.
module RulesOfTheTable {
  import opened TheTable
  import opened TableReached
  import R = TheRules
  import P = RulesOfPlay

  // Whatever can happen at a table: someone asks something of it, the balls stop, or time goes by.
  datatype Event = Asked(who: Player, what: Command, facts: Facts) | Stopped(shot: R.Shot) | Time(now: int)

  // T32: "A refused move changes nothing". (A player turned away at the door learns that they were booted, T43.)
  ghost function Next(t: Table, e: Event): Table
    requires Reached(t)
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) then Done(t, p, c, f) else TurnedAway(t, p, c)
    case Stopped(s) => if Running(t) && t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s) then ShotIsOver(t, s) else t
    case Time(now) => if t.now <= now then Later(t, now) else t
  }
  lemma NextIsReached(t: Table, e: Event)
    requires Reached(t)
    ensures Reached(Next(t, e))
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { DoneIsReached(t, p, c, f); }
    case Stopped(s) => if Running(t) && t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s) { ShotIsOverIs(t, s); }
    case Time(now) => if t.now <= now { LaterIsReached(t, now); }
  }

  // ---- T33: the clock ----

  // However often the server looks at the clock, the same things happen at the same times.
  lemma T33_AnyTicks(t: Table, a: int, b: int)
    requires Reached(t) && t.now <= a <= b
    ensures Later(t, b) == (LaterIsReached(t, a); Later(Later(t, a), b))
    decreases if t.play.None? then 0 else 1 + (if a >= t.play.since then a - t.play.since else 0)
  {
    LaterIsReached(t, a);
    if t.play.None? { return; }
    if t.play.game.stage == R.Confirming {
      if t.play.since + CONFIRMING <= a { WaitThen(t, t.play.since + CONFIRMING); } else { InParts(t, a, b); }
    } else if Deserted(t) && t.emptied + THREE_MINUTES <= a && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) {
      WaitThen(t, t.emptied + THREE_MINUTES);
    } else if OnTheClock(t) && TurnEnds(t) <= a {
      Passed(t);
      T33_AnyTicks(TurnPasses(Wait(t, TurnEnds(t))), a, b);
    } else { InParts(t, a, b); }
  }
  lemma Passed(t: Table)
    requires Reached(t) && OnTheClock(t) && !(Deserted(t) && t.emptied + THREE_MINUTES <= TurnEnds(t))
    ensures Reached(TurnPasses(Wait(t, TurnEnds(t))))
  { P.StepIsReached(t.play.game, R.TimeOut); assert Whole(Wait(t, TurnEnds(t))); }
  // Nothing was due by a: waiting for a and then for b is waiting for b.
  lemma InParts(t: Table, a: int, b: int)
    requires Reached(t) && t.now <= a <= b && t.play.Play? && Later(t, a) == Wait(t, a)
    ensures Reached(Wait(t, a)) && Later(Wait(t, a), b) == Later(t, b)
  {
    LaterIsReached(t, a);
    var w := Wait(t, a);
    if t.play.game.stage == R.Confirming { WaitTwice(t, a, t.play.since + CONFIRMING); WaitTwice(t, a, b); }
    else if Deserted(t) && t.emptied + THREE_MINUTES <= b && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { WaitTwice(t, a, t.emptied + THREE_MINUTES); }
    else if OnTheClock(t) && TurnEnds(t) <= b { WaitTwice(t, a, TurnEnds(t)); }
    else { WaitTwice(t, a, b); }
    hide Wait, TurnPasses, Finish, PeopleFit, PlayFits;
  }
  lemma WaitTwice(t: Table, a: int, b: int)
    requires Whole(t) && t.play.Play?
    ensures Wait(Wait(t, a), b) == Wait(t, b)
  {
    var w := Wait(t, a);
    assert forall seat :: KeepsWaiting(w, seat) == KeepsWaiting(t, seat);
    assert Wait(w, b).play.kept == Wait(t, b).play.kept;
  }

  // "or three minutes for a shot with ball in hand", else "the table's setting".
  lemma T33_FullTime(t: Table)
    requires Reached(t) && OnTheClock(t)
    ensures t.play.game.stage == R.Choosing || !t.play.game.ballInHand ==> TurnEnds(t) - t.play.since == 1000 * t.settings.timer.count && 5_000 <= TurnEnds(t) - t.play.since <= 99_000
    ensures t.play.game.stage == R.Aiming && t.play.game.ballInHand ==> TurnEnds(t) - t.play.since == THREE_MINUTES
  {}
  // "On a timed table the turn passes, with ball in hand, exactly when that runs out, never early": until then the game
  // stands as it did, unless T34 ends it.
  lemma T33_NeverEarly(t: Table, now: int)
    requires Reached(t) && OnTheClock(t) && t.now <= now < TurnEnds(t) && !(Deserted(t) && t.emptied + THREE_MINUTES <= now)
    ensures Later(t, now) == Wait(t, now) && Later(t, now).play.game == t.play.game && Later(t, now).play.turn == t.play.turn
  {}
  lemma T33_ThereAndThen(t: Table)
    requires Reached(t) && OnTheClock(t) && !(Deserted(t) && t.emptied + THREE_MINUTES <= TurnEnds(t))
    ensures var after := Later(t, TurnEnds(t));
      after.play.Play? && after.play.game == R.Step(t.play.game, R.TimeOut) && after.play.game.shooter == Other(t.play.game.shooter) && after.play.game.stage == R.Aiming
      && after.play.game.ballInHand && after.play.since == TurnEnds(t) && after.play.turn == AfterNumber(t.play.turn) && after.seated == t.seated
  {
    Passed(t);
    var after := TurnPasses(Wait(t, TurnEnds(t)));
    assert after.play.since == TurnEnds(t) == after.now;
    assert Later(after, TurnEnds(t)) == Wait(after, TurnEnds(t));
    assert Wait(after, TurnEnds(t)).play.kept == after.play.kept;
  }
  // "On an untimed table it never passes for that".
  lemma T33_UntimedNeverPasses(t: Table, now: int)
    requires Reached(t) && t.now <= now && Confirmed(t) && t.settings.timer == Untimed
    ensures Later(t, now).play.Play? ==> Later(t, now).play.game == t.play.game && Later(t, now).play.turn == t.play.turn
  {}
  // "and never once the shot has been accepted".
  lemma T33_NotOnceAccepted(t: Table, now: int)
    requires Reached(t) && t.now <= now && Confirmed(t) && t.play.game.stage == R.Moving
    ensures Later(t, now).play.Play? ==> Later(t, now).play.game == t.play.game && Later(t, now).play.turn == t.play.turn
  {}

  // "counted from when it became theirs to make": every turn has a number of its own, and its time starts as it does.
  ghost predicate SameTurn(t: Table, u: Table) { t.play.Play? && u.play.Play? && t.play.number == u.play.number && t.play.turn == u.play.turn }
  lemma T33_FromWhenItBecameTheirs(t: Table, e: Event)
    requires Reached(t) && !e.Time? && Next(t, e).play.Play? && WaitsForAMove(Next(t, e))
    ensures SameTurn(t, Next(t, e)) ==> Next(t, e).play.since == t.play.since && t.play.game.stage == Next(t, e).play.game.stage && t.play.game.shooter == Next(t, e).play.game.shooter
    ensures !SameTurn(t, Next(t, e)) ==> Next(t, e).play.since == Next(t, e).now == t.now
  {
    assert t.play.Play? ==> AfterNumber(t.turns) != t.play.turn;
    match e
    case Asked(p, c, f) =>
      if Allowed(t, p, c, f) {
        match c
        case Leave => LeavesKeeps(t, p);
        case LeaveRoom => if p in t.there { LeavesKeeps(t, p); }
        case Stand => StandsKeeps(t, p);
        case Sit(seat) => assert t.play.Play? ==> Sits(t, p, seat).play.game == t.play.game;
        case Boot(who) => BootsKeeps(t, who);
        case Confirm(_) => assert !WaitsForAMove(t);
        case Moves(_, _, move) => assert Next(t, e) == Moved(t, SeatOf(t, p), move, f);
        case _ =>
      }
    case Stopped(s) =>
  }
  // Leaving, standing and booting leave the game as it is, or end it.
  lemma StandsKeeps(t: Table, p: Player)
    requires Reached(t) && Seated(t, p)
    ensures StandsUp(t, p).play.Play? ==> StandsUp(t, p).play == t.play
  {}
  lemma LeavesKeeps(t: Table, p: Player)
    requires Reached(t) && p in t.there
    ensures Leaves(t, p).play.Play? ==> Leaves(t, p).play == t.play
  { if Seated(t, p) { StandsKeeps(t, p); } }
  lemma BootsKeeps(t: Table, who: Player)
    requires Reached(t)
    ensures Boots(t, who).play.Play? ==> Boots(t, who).play == t.play
  {}

  // "A shot or choice sent before the player's own screen shows zero is never too late, on any connection within a stated
  // delay: their screen runs out that much early." The news of the turn takes `there` to arrive, and the move `back`; the
  // player's clock starts as the news arrives, and shows the full time less the delay.
  lemma T33_InTime(t: Table, there: int, back: int, sent: int)
    requires Reached(t) && OnTheClock(t) && 0 <= there && 0 <= back && there + back <= DELAY
    requires t.now <= sent + back && sent < t.play.since + there + (FullTime(t) - DELAY)
    requires !Deserted(t)
    ensures Later(t, sent + back).play.game == t.play.game && Later(t, sent + back).play.turn == t.play.turn && Later(t, sent + back).seated == t.seated
  {}

  // ---- T34: a game ends early only by right ----

  // How long a player has kept the other waiting: time adds to it exactly while they do.
  lemma T34_Counting(t: Table, now: int)
    requires Reached(t) && Running(t) && t.now <= now && Later(t, now) == Wait(t, now)
    ensures forall seat :: seat in {0, 1} ==> Later(t, now).play.kept[seat] == t.play.kept[seat] + (if KeepsWaiting(t, seat) then now - t.now else 0)
  {}
  // "by not moving on an untimed table or by being away on a timed one"; "Only time the waiting player has spent in their own
  // seat counts".
  lemma T34_WhenItCounts(t: Table, seat: int)
    requires Reached(t) && Confirmed(t) && !t.settings.training && seat in {0, 1}
    ensures KeepsWaiting(t, seat) <==> Other(seat) in t.seated && (if t.settings.timer == Untimed then WaitsForAMove(t) && t.play.game.shooter == seat else seat !in t.seated)
  {}
  // "The three minutes start again when the player they are counted against strikes or chooses a group or, on a timed table,
  // comes back" (or someone new takes on either seat, as "Not covered" says). Nothing else touches them.
  ghost predicate StartsAgain(t: Table, e: Event, seat: int)
    requires Reached(t)
  {
    e.Asked? && Allowed(t, e.who, e.what, e.facts) && Running(t) &&
    ((e.what.Moves? && (e.what.move.Strike? || e.what.move.Choose?) && SeatOf(t, e.who) == seat)
     || (e.what.Sit? && ((e.what.seat == seat && t.settings.timer.Seconds?) || t.play.whose[e.what.seat] != e.who)))
  }
  lemma T34_StartsAgain(t: Table, e: Event, seat: int)
    requires Reached(t) && !e.Time? && Running(t) && Next(t, e).play.Play? && Next(t, e).play.number == t.play.number && seat in {0, 1}
    ensures Next(t, e).play.kept[seat] == if StartsAgain(t, e, seat) then 0 else t.play.kept[seat]
  {
    match e
    case Asked(p, c, f) =>
      if Allowed(t, p, c, f) {
        match c
        case Leave => LeavesKeeps(t, p);
        case LeaveRoom => if p in t.there { LeavesKeeps(t, p); }
        case Stand => StandsKeeps(t, p);
        case Boot(who) => BootsKeeps(t, who);
        case Moves(_, _, move) => assert Next(t, e) == Moved(t, SeatOf(t, p), move, f);
        case _ =>
      }
    case Stopped(s) =>
  }
  // "When a player has kept the other waiting for three minutes, plus the delay ..., the other can cancel alone, or forfeit
  // them if the table allows it, but do neither while balls are moving."
  lemma T34_TheRight(t: Table, p: Player, forfeit: bool, f: Facts)
    requires Reached(t) && !Gone(t) && Confirmed(t) && Seated(t, p) && !t.settings.training
    ensures var over := t.play.whose[Other(SeatOf(t, p))];
      Allowed(t, p, EndAlone(t.play.number, over, forfeit), f)
      <==> t.play.kept[Other(SeatOf(t, p))] >= THREE_MINUTES + DELAY && WaitsForAMove(t) && (forfeit ==> t.settings.forfeits)
  {}
  lemma T34_NotWhileMoving(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && c.EndAlone? && Allowed(t, p, c, f)
    ensures t.play.game.stage != R.Moving && t.play.game.stage != R.Confirming
  {}
  // "While the waiting player is in their seat and no balls are moving, the right stays on offer ... until the player it is
  // over next strikes or chooses a group or, on a timed table, comes back, someone new takes that seat, or the game ends."
  lemma T34_StaysOnOffer(t: Table, e: Event, seat: int)
    requires Reached(t) && Running(t) && seat in {0, 1} && !t.settings.training && t.play.kept[Other(seat)] >= THREE_MINUTES + DELAY
    requires Next(t, e).play.Play? && Next(t, e).play.number == t.play.number && !StartsAgain(t, e, Other(seat))
    ensures Reached(Next(t, e))
    ensures Next(t, e).play.kept[Other(seat)] >= THREE_MINUTES + DELAY
    ensures seat in Next(t, e).seated && WaitsForAMove(Next(t, e)) ==> MayEndAlone(Next(t, e), seat)
  {
    NextIsReached(t, e);
    if e.Time? { if t.now <= e.now { KeptOnlyGrows(t, e.now, Other(seat)); } } else { T34_StartsAgain(t, e, Other(seat)); }
  }
  lemma KeptOnlyGrows(t: Table, now: int, seat: int)
    requires Reached(t) && t.now <= now && Running(t) && seat in {0, 1}
    ensures Later(t, now).play.Play? ==> Later(t, now).play.number == t.play.number && Later(t, now).play.kept[seat] >= t.play.kept[seat] && Later(t, now).play.whose == t.play.whose
    ensures Later(t, now).play.Play? ==> Later(t, now).seated == t.seated && Later(t, now).there == t.there
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if t.play.game.stage == R.Confirming { }
    else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { }
    else if OnTheClock(t) && TurnEnds(t) <= now {
      Passed(t);
      KeptOnlyGrows(TurnPasses(Wait(t, TurnEnds(t))), now, seat);
    }
  }
}
