include "RulesOfTheTable.dfy"
include "Fairness.dfy"
// More of the plan's rules around the game: how a game starts and ends (T28, T34, T35, T38, T40).
module RulesOfEnding {
  import opened TheTable
  import opened TableReached
  import opened RulesOfTheTable
  import R = TheRules
  import P = RulesOfPlay
  import F = Fairness

  ghost predicate Ends(t: Table, e: Event) requires Reached(t) { t.play.Play? && (Next(t, e).play.None? || Next(t, e).play.number != t.play.number) }

  // ---- T34 ----

  // "Players resign only for themselves", and lose by it (T24).
  lemma T34_ResignForYourself(t: Table, p: Player, game: int, f: Facts)
    requires Reached(t) && Allowed(t, p, Resign(game), f)
    ensures var after := Next(t, Asked(p, Resign(game), f));
      after.play.None? && after.last.Last? && t.play.whose[SeatOf(t, p)] == p && after.last.winner == if t.settings.training then {} else {Other(SeatOf(t, p))}
  {}
  // Every way a command can end a game: a resignation, T34's right, a yes to the other player's request, or a start called
  // off (T35). "Any other cancel by the players takes both."
  ghost predicate EndsIt(t: Table, p: Player, c: Command)
    requires Reached(t) && Running(t)
  {
    || c.Resign? || c.EndAlone?
    || (c.Answer? && c.yes && Other(SeatOf(t, p)) in t.play.asked)
    || (t.play.game.stage == R.Confirming && (c.Stand? || c.Leave? || c.LeaveRoom?) && Seated(t, p) && SeatOf(t, p) !in t.play.confirmed)
    || (t.play.game.stage == R.Confirming && c.Boot? && p in t.host && c.who in t.play.whose.Values)
  }
  lemma T34_OnlyByRight(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && Allowed(t, p, c, f)
    ensures Ends(t, Asked(p, c, f)) <==> EndsIt(t, p, c)
    ensures Ends(t, Asked(p, c, f)) ==> Next(t, Asked(p, c, f)).play.None?
  {
    match c
    case Leave => if Seated(t, p) { StandsKeeps(t, p); }
    case LeaveRoom => if p in t.there && Seated(t, p) { StandsKeeps(t, p); }
    case Stand => StandsKeeps(t, p);
    case Boot(who) => BootsKeeps(t, who);
    case Moves(_, _, move) => assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), move, f);
    case Answer(_, _, _) =>
    case _ =>
  }
  // "A player can have only one request open, and once their opponent has refused can ask again only after another shot has
  // been struck or a new game has started."
  lemma T34_Asking(t: Table, p: Player, game: int, toLeave: bool, f: Facts)
    requires Reached(t) && Allowed(t, p, Ask(game, toLeave), f)
    ensures SeatOf(t, p) !in t.play.asked && SeatOf(t, p) !in t.play.refused
    ensures var after := Next(t, Asked(p, Ask(game, toLeave), f)); SeatOf(t, p) in after.play.asked && after.play.asked[SeatOf(t, p)].toLeave == toLeave && after.play.game == t.play.game
  {}
  lemma T34_Refusing(t: Table, p: Player, game: int, request: int, f: Facts)
    requires Reached(t) && Allowed(t, p, Answer(game, request, false), f)
    ensures var after := Next(t, Asked(p, Answer(game, request, false), f)); Other(SeatOf(t, p)) !in after.play.asked && Other(SeatOf(t, p)) in after.play.refused && after.play.game == t.play.game
  {}
  lemma T34_AskingAgain(t: Table, e: Event, seat: int)
    requires Reached(t) && Running(t) && seat in t.play.refused && Next(t, e).play.Play? && Next(t, e).play.number == t.play.number
    ensures seat in Next(t, e).play.refused
      || (e.Asked? && Allowed(t, e.who, e.what, e.facts) && ((e.what.Moves? && e.what.move.Strike?) || (e.what.Sit? && e.what.seat == seat && t.play.whose[seat] != e.who)))
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { Unmoved(t, p, c, f); }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { TimeRefusesNothing(t, now); }
  }
  // What most commands leave alone.
  lemma Unmoved(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && Allowed(t, p, c, f)
    ensures (c.Leave? || c.LeaveRoom? || c.Stand? || c.Boot? || c.Come? || c.Accept? || c.Decline? || c.Invite? || c.SetPrivacy?) && Done(t, p, c, f).play.Play? ==> Done(t, p, c, f).play == t.play
  {
    match c
    case Leave => LeavesKeeps(t, p);
    case LeaveRoom => if p in t.there { LeavesKeeps(t, p); }
    case Stand => StandsKeeps(t, p);
    case Boot(who) => BootsKeeps(t, who);
    case _ =>
  }
  lemma TimeRefusesNothing(t: Table, now: int)
    requires Reached(t) && t.now <= now && Running(t)
    ensures Later(t, now).play.Play? ==> Later(t, now).play.refused == t.play.refused && Later(t, now).play.number == t.play.number && Later(t, now).play.struck == t.play.struck
    ensures Later(t, now).play.Play? && Later(t, now).play.asked != map[] ==> Later(t, now).play.asked == t.play.asked && Later(t, now).play.turn == t.play.turn
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if t.play.game.stage == R.Confirming { }
    else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { }
    else if OnTheClock(t) && TurnEnds(t) <= now { Passed(t); TimeRefusesNothing(TurnPasses(Wait(t, TurnEnds(t))), now); }
  }
  // "A request lapses when it is refused ..., a shot is struck or judged, a turn's time runs out, a seat changes hands, or
  // the game ends." Otherwise it stays open.
  ghost predicate Lapses(t: Table, e: Event, seat: int)
    requires Reached(t) && Running(t)
  {
    || (e.Stopped? && t.play.game.stage == R.Moving && R.LegalShot(t.play.game, e.shot))
    || (e.Time? && RunsOut(t, e.now))
    || (e.Asked? && Allowed(t, e.who, e.what, e.facts)
        && ((e.what.Moves? && e.what.move.Strike?) || (e.what.Sit? && t.play.whose[e.what.seat] != e.who) || (e.what.Answer? && !e.what.yes && Other(SeatOf(t, e.who)) == seat)))
  }
  predicate RunsOut(t: Table, now: int) { OnTheClock(t) && TurnEnds(t) <= now }
  lemma T34_Lapsing(t: Table, e: Event, seat: int)
    requires Reached(t) && Running(t) && seat in t.play.asked && Next(t, e).play.Play? && Next(t, e).play.number == t.play.number
    ensures seat !in Next(t, e).play.asked <==> Lapses(t, e, seat)
    ensures seat in Next(t, e).play.asked ==> Next(t, e).play.asked[seat] == t.play.asked[seat]
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { Unmoved(t, p, c, f); if c.Ask? { assert SeatOf(t, p) != seat; } }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { TimeLapses(t, now); }
  }
  lemma TimeLapses(t: Table, now: int)
    requires Reached(t) && t.now <= now && Running(t) && Later(t, now).play.Play?
    ensures Later(t, now).play.asked == if RunsOut(t, now) then map[] else t.play.asked
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if RunsOut(t, now) && t.play.game.stage != R.Confirming { Passed(t); TimeLapses(TurnPasses(Wait(t, TurnEnds(t))), now); }
  }

  // "A resignation, a forfeit, a cancel alone or a yes to a request to cancel ends the game there and then", even while balls
  // are moving.
  lemma T34_AYesEndsIt(t: Table, p: Player, game: int, request: int, f: Facts)
    requires Reached(t) && Allowed(t, p, Answer(game, request, true), f)
    ensures var after := Next(t, Asked(p, Answer(game, request, true), f)); after.play.None? && after.last.Last? && after.last.winner == {}
  {}
  // "If both players have left a rated game, it waits three minutes for either to come back, then is cancelled."
  lemma T34_BothLeft(t: Table, now: int)
    requires Reached(t) && Deserted(t) && t.now <= now
    ensures now < t.emptied + THREE_MINUTES ==> Later(t, now).play.Play? && Later(t, now).play.number == t.play.number
    ensures now >= t.emptied + THREE_MINUTES ==> Later(t, now).play.None? && Later(t, now).last.Last? && Later(t, now).last.winner == {}
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { }
    else if RunsOut(t, now) { Passed(t); T34_BothLeft(TurnPasses(Wait(t, TurnEnds(t))), now); }
  }
  // "a player who had asked to cancel so that they could leave, and whose request was agreed to or still open, leaves then,
  // but nobody else has to."
  ghost predicate Leaving(t: Table, p: Player) requires Reached(t) && Running(t)
  { exists seat :: seat in t.play.asked && t.play.asked[seat].toLeave && t.play.whose[seat] == p }
  lemma T34_WhoLeaves(t: Table, winner: set<int>, p: Player)
    requires Reached(t) && Running(t)
    ensures p in Finish(t, winner).there <==> p in t.there && !Leaving(t, p)
  {
    var ended := t.(play := None, last := Last(t.play.number, t.play.whose, t.play.first, t.play.struck, winner));
    assert Reached(ended);
    var zero, one := 0 in t.play.asked && t.play.asked[0].toLeave, 1 in t.play.asked && t.play.asked[1].toLeave;
    assert Leaving(t, p) <==> (zero && t.play.whose[0] == p) || (one && t.play.whose[1] == p);
    var mid := if zero then TakenOff(ended, t.play.whose[0]) else ended;
    if zero { TakenOffIs(ended, t.play.whose[0]); OffIsFewer(ended, t.play.whose[0]); }
    if one { TakenOffIs(mid, t.play.whose[1]); OffIsFewer(mid, t.play.whose[1]); }
  }

  // ---- T35: a game starts only by consent ----

  // "It starts as soon as, and only when, no game is running, both seats are taken by two different players, and both have
  // pressed start since the last game ended or a seat changed, whichever is later (in an unrated game, one of them is
  // enough)"; a press "lapses after three minutes".
  ghost predicate Consent(t: Table, p: Player, against: Player)
  {
    && !Running(t) && Seated(t, p)
    && (t.settings.training || (Other(SeatOf(t, p)) in t.seated && t.seated[Other(SeatOf(t, p))] == against && against != p
        && (!t.settings.rated || (Other(SeatOf(t, p)) in t.pressed && t.now < t.pressed[Other(SeatOf(t, p))] + THREE_MINUTES))))
  }
  lemma T35_OnlyByConsent(t: Table, e: Event)
    requires Reached(t) && !Running(t) && !Gone(t)
    ensures Running(Next(t, e)) <==> e.Asked? && e.what.Start? && Consent(t, e.who, e.what.against)
  {
    match e
    case Asked(p, c, f) =>
      if c.Start? && Seated(t, p) && Other(SeatOf(t, p)) in t.seated { assert t.seated[Other(SeatOf(t, p))] != t.seated[SeatOf(t, p)]; }
      if Allowed(t, p, c, f) { match c case Leave => NoGame(t, p); case LeaveRoom => if p in t.there { NoGame(t, p); } case Boot(who) => case _ => }
    case Stopped(_) =>
    case Time(_) =>
  }
  lemma NoGame(t: Table, p: Player) requires Reached(t) && !Running(t) && p in t.there ensures !Running(Leaves(t, p)) {}
  // A press stands for the player who made it and the one they made it against: any change of seat, and the end of a game,
  // leaves none.
  lemma T35_PressesGo(t: Table, e: Event)
    requires Reached(t) && Reached(Next(t, e))
    ensures Next(t, e).seated != t.seated ==> Next(t, e).pressed == map[]
    ensures Running(t) ==> Next(t, e).pressed == map[]
    ensures Next(t, e).pressed != map[] ==> Next(t, e).pressed == t.pressed || (e.Asked? && e.what.Start? && Seated(t, e.who) && Next(t, e).pressed == t.pressed[SeatOf(t, e.who) := t.now])
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { PressesAfter(t, p, c, f); }
    case Stopped(s) => if Next(t, e) != t { PressesFinished(t, R.Step(t.play.game, R.Stopped(s)).winner); }
    case Time(now) => if t.now <= now { PressesLater(t, now); }
  }
  lemma PressesFinished(t: Table, winner: set<int>)
    requires Reached(t) && Running(t)
    ensures Finish(t, winner).pressed == map[]
  {}
  lemma PressesLater(t: Table, now: int)
    requires Reached(t) && t.now <= now
    ensures Later(t, now).pressed == t.pressed && (Later(t, now).seated == t.seated || t.pressed == map[])
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  {
    if t.play.None? { }
    else if t.play.game.stage == R.Confirming { if t.play.since + CONFIRMING <= now { PressesOff(t, t.play.since + CONFIRMING); } }
    else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { PressesOff(t, t.emptied + THREE_MINUTES); }
    else if RunsOut(t, now) { Passed(t); PressesLater(TurnPasses(Wait(t, TurnEnds(t))), now); }
  }
  lemma PressesOff(t: Table, at: int)
    requires Reached(t) && Running(t) && t.now <= at
    ensures Finish(Wait(t, at), {}).pressed == map[]
  {}
  lemma PressesAfter(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Allowed(t, p, c, f)
    ensures var after := Done(t, p, c, f);
      && (after.seated != t.seated ==> after.pressed == map[]) && (Running(t) ==> after.pressed == map[])
      && (after.pressed != map[] ==> after.pressed == t.pressed || (c.Start? && after.pressed == t.pressed[SeatOf(t, p) := t.now]))
  {
    match c
    case Boot(who) => BootPresses(t, who);
    case Leave => LeavePresses(t, p);
    case LeaveRoom => if p in t.there { LeavePresses(t, p); }
    case Moves(_, _, move) => assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), move, f);
    case _ =>
  }
  lemma LeavePresses(t: Table, p: Player)
    requires Reached(t) && p in t.there
    ensures var after := Leaves(t, p); (after.seated != t.seated ==> after.pressed == map[]) && (after.pressed == map[] || after.pressed == t.pressed)
  {}
  lemma BootPresses(t: Table, who: Player)
    requires Reached(t)
    ensures var after := Boots(t, who); (after.seated != t.seated ==> after.pressed == map[]) && (after.pressed == map[] || after.pressed == t.pressed)
  {}

  // "Nobody can strike, and no clock runs, until both players' tables have confirmed the start".
  lemma T35_NothingYet(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && t.play.game.stage == R.Confirming
    ensures !OnTheClock(t) && !KeepsWaiting(t, 0) && !KeepsWaiting(t, 1)
    ensures c.Moves? || c.Rerack? || c.Resign? || c.Ask? || c.Answer? || c.EndAlone? ==> !Allowed(t, p, c, f)
  {}
  lemma T35_BothConfirm(t: Table, p: Player, f: Facts)
    requires Reached(t) && Running(t) && t.play.game.stage == R.Confirming && Seated(t, p) && SeatOf(t, p) !in t.play.confirmed
    ensures !Gone(t) && Allowed(t, p, Confirm(t.play.number), f)
    ensures var after := Next(t, Asked(p, Confirm(t.play.number), f));
      if Other(SeatOf(t, p)) in t.play.confirmed then WaitsForAMove(after) && after.play.since == t.now else after.play.game == t.play.game && SeatOf(t, p) in after.play.confirmed
  { assert t.seated[SeatOf(t, p)] in t.there; }
  // "If a player stands up or leaves before their table has, is booted before both have, or a table doesn't within a stated
  // delay, the game is cancelled, with no winner."
  lemma T35_CalledOff(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && t.play.game.stage == R.Confirming && Allowed(t, p, c, f)
    requires ((c.Stand? || c.Leave? || c.LeaveRoom?) && Seated(t, p) && SeatOf(t, p) !in t.play.confirmed) || (c.Boot? && c.who in t.play.whose.Values)
    ensures var after := Next(t, Asked(p, c, f)); after.play.None? && after.last.Last? && after.last.winner == {}
  {}
  lemma T35_NotInTime(t: Table, now: int)
    requires Reached(t) && Running(t) && t.play.game.stage == R.Confirming && t.now <= now
    ensures now >= t.play.since + CONFIRMING ==> Later(t, now).play.None? && Later(t, now).last.Last? && Later(t, now).last.winner == {}
    ensures now < t.play.since + CONFIRMING ==> Later(t, now).play == t.play
  { if now < t.play.since + CONFIRMING { assert Wait(t, now).play.kept == t.play.kept; } }
}
