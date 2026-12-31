include "Rail.dfy"
include "WhatScreensShow.dfy"
include "TheBalls.dfy"
// Where each ball is drawn (BallView in Kernel.dfy), against the plan's T47: a ball is drawn where it is, and nowhere else.
module WhereBallsAreDrawn {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened OnTheRail
  import opened WhoIsOnTheRail
  import BallView
  import Rail
  import Table

  // Any two states of a table one after the other, and any moment between them.
  ghost predicate AMoment(railBefore: RailState, railAfter: RailState, ball: int32, part: int32)
  { Rail.Orderly(railBefore) && Rail.Orderly(railAfter) && 0 <= ball < Table.Count && 0 <= part <= BallView.Whole }

  // ---- "Never between a pocket and the rail" ----

  // THE THEOREM (T47): whatever came before, and at any moment, a ball that has dropped is drawn on the rail, or not at all.
  lemma T47_NeverOnTheTableOnceItHasDropped(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32, part: int32)
    requires AMoment(railBefore, railAfter, ball, part) && Rail.HasDropped(after[ball])
    ensures var drawn := BallView.InTick(before, railBefore, after, railAfter, ball, part);
      drawn.Where == Whereabouts.Unseen || (drawn.Where == Whereabouts.OnRail && BallView.LiesOnRail(drawn.Centre))
  {}

  // As long as it waits for the rail it isn't drawn at all.
  lemma T47_NotWhileItWaits(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32, part: int32)
    requires AMoment(railBefore, railAfter, ball, part) && Rail.HasDropped(after[ball]) && (ball as int !in Rolling(railAfter))
    ensures BallView.InTick(before, railBefore, after, railAfter, ball, part).Where == Whereabouts.Unseen
  {
    if BallView.At(after, railAfter, ball).Where == Whereabouts.OnRail {
      var i :| 0 <= i < railAfter.Out && railAfter.Line[i].Ball == ball;
      assert Rolling(railAfter)[i] == ball as int;
    }
  }

  // One that comes from a pocket to the rail, or from the rail back to the table, is there at once: nothing is drawn on the way.
  lemma T47_ThereAtOnce(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32, part: int32)
    requires AMoment(railBefore, railAfter, ball, part) && BallView.At(before, railBefore, ball).Where != BallView.At(after, railAfter, ball).Where
    ensures BallView.InTick(before, railBefore, after, railAfter, ball, part) == BallView.At(after, railAfter, ball)
  {}

  // ---- "Along its own way" ----

  // THE THEOREM (T47): a ball on the table is drawn on the table, and never further than where the tick took it.
  lemma T47_OnItsOwnWay(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32, part: int32)
    requires AMoment(railBefore, railAfter, ball, part) && Table.IsInPlay(after[ball])
    ensures var drawn := BallView.InTick(before, railBefore, after, railAfter, ball, part);
      drawn.Where == Whereabouts.OnTable
      && if Table.IsInPlay(before[ball]) then BallView.IsBetween(drawn.Centre.X, before[ball].Place.X, after[ball].Place.X) && BallView.IsBetween(drawn.Centre.Y, before[ball].Place.Y, after[ball].Place.Y)
         else drawn.Centre == after[ball].Place
  {}

  // A tick begins just where the last one ended, and ends just where the ball is: nothing jumps from one tick to the next.
  lemma T47_FromWhereItWas(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32)
    requires AMoment(railBefore, railAfter, ball, 0) && BallView.At(before, railBefore, ball).Where == BallView.At(after, railAfter, ball).Where
    ensures BallView.InTick(before, railBefore, after, railAfter, ball, 0) == BallView.At(before, railBefore, ball)
  {}
  lemma T47_ToWhereItIs(before: Balls, railBefore: RailState, after: Balls, railAfter: RailState, ball: int32)
    requires AMoment(railBefore, railAfter, ball, BallView.Whole)
    ensures BallView.InTick(before, railBefore, after, railAfter, ball, BallView.Whole) == BallView.At(after, railAfter, ball)
  {}

  // It never goes back: later in the tick it is no less far along.
  lemma T47_NeverBack(from: int32, to: int32, sooner: int32, later: int32)
    requires 0 <= sooner <= later <= BallView.Whole
    ensures BallView.IsBetween(BallView.PartWay(from, to, sooner), from, BallView.PartWay(from, to, later))
  {
    var way := to as int - from as int;
    if way >= 0 { assert way * sooner as int <= way * later as int; } else { assert way * later as int <= way * sooner as int; }
  }

  // A ball that is put somewhere, and a table at rest: at every moment it is drawn where it is.
  lemma T47_AtRest(balls: Balls, rail: RailState, ball: int32, part: int32)
    requires AMoment(rail, rail, ball, part)
    ensures BallView.InTick(balls, rail, balls, rail, ball, part) == BallView.At(balls, rail, ball)
  {}

  // ---- "Every ball that is there is drawn" ----

  // THE THEOREM (T47): none is left out. Once the rail has come to rest, which it does within eleven seconds
  // (T17_WithinElevenSeconds), every ball of the game is drawn: where it lies on the table, or in its place on the rail.
  lemma T47_NoneIsLeftOut(balls: Balls, rail: RailState, ball: int32)
    requires Rail.Orderly(rail) && Holds(rail, balls) && AllLie(rail) && 0 <= ball < Table.Count && (Table.IsInPlay(balls[ball]) || Rail.HasDropped(balls[ball]))
    ensures var drawn := BallView.At(balls, rail, ball);
      if Table.IsInPlay(balls[ball]) then drawn == DrawnBall(Whereabouts.OnTable, balls[ball].Place)
      else drawn.Where == Whereabouts.OnRail && exists i :: 0 <= i < rail.Out && rail.Line[i].Ball == ball && drawn.Centre == Vec(((470 - 20 * i) * Unit) as int32, (BallView.RailY as int * Unit) as int32)
  {
    if !Table.IsInPlay(balls[ball]) {
      assert Waiting(rail) == [];
      assert ball as int in Order(rail);
      var i :| 0 <= i < |Order(rail)| && Order(rail)[i] == ball as int;
      assert Order(rail)[i] == Rolling(rail)[i];
      var number := Rail.NumberOf(rail, ball);
      assert number < rail.Out;
      assert rail.Line[number].X as int == 470 - 20 * number as int;
    }
  }

  // Two balls on the rail are never drawn over one another, once they lie there.
  lemma T47_SideBySide(balls: Balls, rail: RailState, one: int32, other: int32)
    requires Rail.Orderly(rail) && 0 <= one < Table.Count && 0 <= other < Table.Count && one != other
    requires BallView.At(balls, rail, one).Where == BallView.At(balls, rail, other).Where == Whereabouts.OnRail
    ensures Size(BallView.At(balls, rail, one).Centre.X as int - BallView.At(balls, rail, other).Centre.X as int) >= 20 * Unit
  {
    var i :| 0 <= i < rail.Out && rail.Line[i].Ball == one && BallView.At(balls, rail, one).Centre.X as int == rail.Line[i].X as int * Unit;
    var j :| 0 <= j < rail.Out && rail.Line[j].Ball == other && BallView.At(balls, rail, other).Centre.X as int == rail.Line[j].X as int * Unit;
    if i < j { assert Rail.Follows(rail.Line[i], rail.Line[j]); } else { assert j < i; assert Rail.Follows(rail.Line[j], rail.Line[i]); }
  }

  // ---- the tick in which a ball drops ----

  // Whatever drops, or comes back, a ball that wasn't on the rail isn't let onto it by that: it waits first.
  lemma FollowLetsNoneOut(rail: RailState, before: Balls, after: Balls, from: int32, ball: int)
    requires Rail.Orderly(rail) && 0 <= from <= Rail.Room && ball !in Rolling(rail)
    ensures ball !in Rolling(Rail.Follow_Loop1(rail, before, after, from))
    decreases Rail.Room - from
  {
    if from < Rail.Room {
      var had, has := Rail.HasDropped(before[from]), Rail.HasDropped(after[from]);
      var next := Followed(rail, from, had, has);
      if had && !has { TakingLetsNoneOut(rail, from, ball); } else if has && !had { assert Rolling(Rail.Add(rail, from)) == Rolling(rail); }
      assert ball !in Rolling(next);
      FollowLetsNoneOut(next, before, after, from + 1, ball);
    }
  }
  lemma TakingLetsNoneOut(rail: RailState, taken: int32, ball: int)
    requires Rail.Orderly(rail) && ball !in Rolling(rail)
    ensures ball !in Rolling(Rail.Take(rail, taken))
  {
    var number, after := Rail.NumberOf(rail, taken), Rail.Take(rail, taken);
    if number < rail.Out {
      forall i | 0 <= i < after.Out ensures Rolling(after)[i] != ball {
        assert after.Line[i] == Rail.Closed(rail.Line, number as int, rail.Out as int, i);
        assert Rolling(rail)[i] != ball && Rolling(rail)[i + 1] != ball;
      }
    } else { assert Rolling(after) == Rolling(rail); }
  }

  // THE THEOREM (T47): from the tick in which a ball drops it is gone from the screen, at every moment of that tick.
  lemma T47_GoneAsItDrops(before: Balls, rail: RailState, after: Balls, ball: int32, part: int32)
    requires Rail.Orderly(rail) && Holds(rail, before) && 0 <= ball < Table.Count && 0 <= part <= BallView.Whole
    requires Table.IsInPlay(before[ball]) && Rail.HasDropped(after[ball])
    ensures BallView.InTick(before, rail, after, Rail.Tick(Rail.Follow(rail, before, after)), ball, part).Where == Whereabouts.Unseen
  {
    var followed := Rail.Follow(rail, before, after);
    var ticked := Rail.Tick(followed);
    assert ball as int !in Rolling(rail) by {
      if ball as int in Rolling(rail) { assert ball as int in Order(rail); assert Rail.HasDropped(before[ball]); }
    }
    FollowLetsNoneOut(rail, before, after, 0, ball as int);
    if BallView.At(after, ticked, ball).Where == Whereabouts.OnRail {
      var i :| 0 <= i < ticked.Out && ticked.Line[i].Ball == ball && BallView.At(after, ticked, ball).Centre.X as int == ticked.Line[i].X as int * Unit;
      if i < followed.Out { assert Rolling(followed)[i] == ball as int; } else { assert ticked.Line[i].X == Rail.Start; }
    }
  }
}

// Who is shown the balls at all.
module WhoSeesTheBalls {
  import opened CSharp
  import opened KernelTypes
  import opened SameTable
  import opened TheTableAndItsBalls
  import PoolRules
  import Scoring
  import Screens
  import TableRules

  // THE THEOREM (T47, T16): everyone at the table is shown them, or nobody is, whenever they came.
  lemma T47_WheneverTheyCame(t: TableState, one: int32, other: int32)
    requires one in t.There && other in t.There
    ensures Screens.ShowsBalls(Screens.Seen(t, one)) == Screens.ShowsBalls(Screens.Seen(t, other)) == Screens.ShowsBalls(t)
  {}

  // A game that runs has a number.
  ghost predicate Numbered(t: TableState) { TableRules.IsRunning(t) ==> t.GameNumber > 0 }

  // THE THEOREM (T47): while a game is played, everyone at the table is shown its balls.
  lemma T47_NobodySeesAnEmptyTable(t: TableState, viewer: int32)
    requires Numbered(t) && TableRules.IsConfirmed(t) && viewer in t.There
    ensures Screens.ShowsBalls(Screens.Seen(t, viewer))
  {}

  // Every running game has one: a table opens without a game, and neither time, a command nor a shot takes it away.
  lemma T47_AsItOpens(opening: int32, settings: TableSettings, maker: int32, now: int64)
    requires 0 <= now <= TableRules.LastTime && TableRules.IsOffered(settings)
    ensures Numbered(TableRules.Open(opening, settings, maker, now))
  {}
  lemma T47_AsTimeGoesBy(t: TableState, now: int64)
    requires Valid(t) && Numbered(t) && t.Now <= now <= TableRules.LastTime
    ensures Numbered(TableRules.Advance(t, now))
  { StillNumbered(t, now); }
  lemma StillNumbered(t: TableState, now: int64)
    requires TableRules.Sane(t) && Numbered(t) && t.Now <= now <= TableRules.LastTime && t.Now < TableRules.Due(t)
    ensures Numbered(TableRules.Advance_Loop1(t, now))
    decreases if TableRules.Due(t) <= now then now - t.Since + 1 else 0
  { if TableRules.Due(t) <= now { StillNumbered(TableRules.Elapse(TableRules.Pass(t, TableRules.Due(t))), now); } }
  lemma T47_AsTheyAsk(t: TableState, c: TableCommand, f: TableFacts)
    requires Accepted(t, c, f) && Numbered(t)
    ensures Numbered(TableRules.Do(t, c, f))
  {
    match c.Kind {
      case Start | Confirm => AsTheyStart(t, c, f);
      case Strike | PlaceBall | CallPocket => AsTheyShoot(t, c, f);
      case ChooseGroup | Rerack => AsTheyChoose(t, c, f);
      case _ => Around(t, c, f); hide TableRules.Do, TableRules.WhyNot, TableRules.Sane, TableRules.Due;
    }
  }
  lemma AsTheyStart(t: TableState, c: TableCommand, f: TableFacts)
    requires Accepted(t, c, f) && Numbered(t) && c.Kind in {TableCommandKind.Start, TableCommandKind.Confirm}
    ensures Numbered(TableRules.Do(t, c, f))
  {}
  lemma AsTheyShoot(t: TableState, c: TableCommand, f: TableFacts)
    requires Accepted(t, c, f) && Numbered(t) && c.Kind in {TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.CallPocket}
    ensures Numbered(TableRules.Do(t, c, f))
  {}
  lemma AsTheyChoose(t: TableState, c: TableCommand, f: TableFacts)
    requires Accepted(t, c, f) && Numbered(t) && c.Kind in {TableCommandKind.ChooseGroup, TableCommandKind.Rerack}
    ensures Numbered(TableRules.Do(t, c, f))
  {}
  lemma T47_AsAShotEnds(t: TableState, shot: Shot)
    requires Valid(t) && Numbered(t) && t.Now < TableRules.Due(t) && t.Game.Phase == RulesPhase.Moving && Scoring.ValidShot(t.Game, shot)
    ensures Numbered(TableRules.ShotOver(t, shot).0)
  { SameNumber(t, shot); }
  lemma SameNumber(t: TableState, shot: Shot)
    requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && t.Game.Phase == RulesPhase.Moving && -1 <= shot.FirstHit < 32
    requires 0 <= t.Game.Fouls0 < PoolRules.LosingFoul && 0 <= t.Game.Fouls1 < PoolRules.LosingFoul
    ensures TableRules.ShotOver(t, shot).0.GameNumber == t.GameNumber
  { hide PoolRules.Judge, TableRules.Sane, TableRules.Due; }
  lemma T47_AsTheyAreRefused(t: TableState, c: TableCommand, why: Refusal)
    requires Numbered(t)
    ensures Numbered(TableRules.Refuse(t, c, why))
  {}
}
