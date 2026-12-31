include "Kernel.dfy"
include "Reports.dfy"
include "BallSets.dfy"
include "NextShot.dfy"

// The balls and the rules always agree on which balls are on the table: as they are racked, after every shot and what the rules
// put back, and when a ball is placed. So a move the rules allow is about a ball that is there.
module InStep {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened WhatHappened
  import opened WhatIsReported
  import opened TheShotsReport
  import BallSet
  import BallSets
  import BetweenShots
  import Placing
  import PoolRules
  import Racks
  import Reports
  import Settling
  import Table
  import WholeShot
  import BackOnTheTable

  ghost predicate Agree(balls: Balls, game: RulesState) { forall i :: 0 <= i < Table.Count ==> (Table.IsInPlay(balls[i]) <==> BallSet.Has(game.OnTable, i)) }

  predicate Drops(before: Balls, after: Balls, ball: int) requires 0 <= ball < Table.Count { Table.IsInPlay(before[ball]) && !Table.IsInPlay(after[ball]) }
  predicate StaysOut(before: Balls, after: Balls, ball: int) requires 0 <= ball < Table.Count { Table.IsInPlay(after[ball]) ==> Table.IsInPlay(before[ball]) }

  // ---- a step, a tick, a shot ----

  lemma Either(a: seq<Contact>, b: seq<Contact>, ball: int) ensures HasDropped(a + b, ball) <==> HasDropped(a, ball) || HasDropped(b, ball)
  {
    if HasDropped(a, ball) { var i :| 0 <= i < |a| && a[i].Kind == ContactKind.Pocket && a[i].Ball == ball; assert (a + b)[i] == a[i]; }
    if HasDropped(b, ball) { var i :| 0 <= i < |b| && b[i].Kind == ContactKind.Pocket && b[i].Ball == ball; assert (a + b)[|a| + i] == b[i]; }
    if HasDropped(a + b, ball) { var i :| 0 <= i < |a + b| && (a + b)[i].Kind == ContactKind.Pocket && (a + b)[i].Ball == ball; if i < |a| { assert a[i] == (a + b)[i]; } else { assert b[i - |a|] == (a + b)[i]; } }
  }

  lemma JustOne(one: Contact, ball: int) ensures HasDropped([one], ball) <==> one.Kind == ContactKind.Pocket && one.Ball == ball { assert [one][0] == one; if one.Kind == ContactKind.Pocket && one.Ball == ball { assert [one][0].Kind == ContactKind.Pocket && [one][0].Ball == ball; } }
  lemma NothingDropped(ball: int) ensures !HasDropped([], ball) {}

  lemma DroppedOnes(before: Balls, after: Balls, from: nat, ball: int)
    requires from <= Table.Count && 0 <= ball < Table.Count
    ensures HasDropped(Dropped(before, after, from), ball) <==> from <= ball && Drops(before, after, ball)
    decreases Table.Count - from
  {
    if from < Table.Count {
      DroppedOnes(before, after, from + 1, ball);
      var rest := Dropped(before, after, from + 1);
      if Table.IsInPlay(before[from]) && !Table.IsInPlay(after[from]) {
        var one := Contact(ContactKind.Pocket, from, after[from].Pocket);
        assert Dropped(before, after, from) == [one] + rest;
        JustOne(one, ball);
        Either([one], rest, ball);
      } else { assert Dropped(before, after, from) == [] + rest == rest; }
    }
  }

  lemma StepDrops(balls: Balls, boost: Boost, log: ContactLog, logged: int32, left: int32, ball: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 < left <= Unit && 0 <= ball < Table.Count
    ensures var after := Table.Step(balls, boost, log, logged, left).1; StaysOut(balls, after, ball) && (HasDropped(StepLog(balls, left), ball) <==> Drops(balls, after, ball))
  {
    var first := Table.First(balls, left);
    var (held, after) := Table.Guard(balls, Table.Move(balls, first.Time));
    var (next, count) := Table.LogPotted(balls, after, log, logged);
    FirstIsResolvable(balls, left);
    StepLogUnfolds(balls, left);
    StepUnfolds(balls, boost, log, logged, left);
    NoneComesBack(balls, first.Time, after);
    DroppedOnes(balls, after, 0, ball);
    var dropped, touch := Dropped(balls, after, 0), ContactLogged(after, first.Contact);
    Either(dropped, touch, ball);
    if !held { MeetMovesNone(after, boost, first.Contact, next, count); }
    if Table.Stands(after, first.Contact) { JustOne(first.Contact, ball); }
    hide Table.First, Table.Guard, Table.Move, Table.LogPotted, Table.Meet, Table.Step, Dropped, StepLog, HasDropped, WholeShot.Legal;
  }

  lemma InTurn(a: Balls, b: Balls, c: Balls, first: seq<Contact>, second: seq<Contact>, ball: int)
    requires 0 <= ball < Table.Count && StaysOut(a, b, ball) && StaysOut(b, c, ball) && (HasDropped(first, ball) <==> Drops(a, b, ball)) && (HasDropped(second, ball) <==> Drops(b, c, ball))
    ensures StaysOut(a, c, ball) && (HasDropped(first + second, ball) <==> Drops(a, c, ball))
  { Either(first, second, ball); hide HasDropped; }

  lemma TickDrops(balls: Balls, boost: Boost, blank: ContactLog, log: ContactLog, logged: int32, left: int32, steps: int32, ball: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= logged <= Table.LogSize && 0 <= left <= Unit && 0 <= steps <= Table.MostContacts && 0 <= ball < Table.Count
    ensures var after := Table.Tick_Loop1(balls, boost, log, logged, left, steps).0; StaysOut(balls, after, ball) && (HasDropped(TickLog(balls, boost, blank, left, steps), ball) <==> Drops(balls, after, ball))
    decreases Table.MostContacts - steps
  {
    var last := Table.Tick_Loop1(balls, boost, log, logged, left, steps).0;
    if steps < Table.MostContacts && left > 0 {
      var (rest, after, next, now, count) := Table.Step(balls, boost, log, logged, left);
      StepDrops(balls, boost, log, logged, left, ball);
      StepIgnoresLog(balls, boost, log, blank, logged, 0, left);
      TickDrops(after, next, blank, now, count, rest, steps + 1, ball);
      assert last == Table.Tick_Loop1(after, next, now, count, rest, steps + 1).0 by { hide Table.Step; }
      var tail := TickLog(after, next, blank, rest, steps + 1);
      assert TickLog(balls, boost, blank, left, steps) == StepLog(balls, left) + tail by { hide Table.Step, StepLog; }
      InTurn(balls, after, last, StepLog(balls, left), tail, ball);
    } else {
      assert last == Table.Slow(balls);
      assert last[ball] == Table.Slowed(balls[ball]);
      assert TickLog(balls, boost, blank, left, steps) == [];
      NothingDropped(ball);
    }
  }

  lemma NextDrops(balls: Balls, boost: Boost, log: ContactLog, tick: int32, ball: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && 0 <= ball < Table.Count
    ensures var after := WholeShot.Next(balls, boost, log, 0, tick).1; StaysOut(balls, after, ball) && (HasDropped(TickLog(balls, boost, log, Unit, 0), ball) <==> Drops(balls, after, ball))
  {
    TickDrops(balls, boost, log, log, 0, Unit, 0, ball);
    var (now, power, next, count) := Table.Tick(balls, boost, log, 0);
    assert now == Table.Tick_Loop1(balls, boost, log, 0, Unit, 0).0 by { hide Table.Tick_Loop1; }
    var stopped := WholeShot.Stop(now);
    StopKeeps(now, ball);
    SettleKeeps(stopped, ball);
    hide Table.Tick, WholeShot.Stop, Settling.Settle, HasDropped, TickLog, WholeShot.Legal, WholeShot.AnyGoing;
  }
  lemma StopKeeps(balls: Balls, ball: int) requires WholeShot.Legal(balls) && 0 <= ball < Table.Count ensures WholeShot.Stop(balls)[ball].Pocket == balls[ball].Pocket {}
  lemma SettleKeeps(balls: Balls, ball: int) requires WholeShot.Legal(balls) && 0 <= ball < Table.Count ensures Settling.Settle(balls)[ball].Pocket == balls[ball].Pocket { hide Settling.Settle; }

  lemma ShotDrops(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32, ball: int)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && Reports.Sound(report) && 0 <= ball < Table.Count
    ensures var after := WholeShot.Play(balls, boost, report, log, struck, tick).1; StaysOut(balls, after, ball) && (HasDropped(ShotLog(balls, boost, log, tick), ball) <==> Drops(balls, after, ball))
    decreases WholeShot.MostTicks - tick
  {
    hide *; reveal WholeShot.MostTicks, WholeShot.Legal, Table.LogSize, Table.MostContacts, Table.Count, Unit;
    var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick);
    NextDrops(balls, boost, log, tick, ball);
    var last := WholeShot.Play(balls, boost, report, log, struck, tick).1;
    BallsUnfold(balls, boost, report, log, struck, tick);
    var here := TickLog(balls, boost, log, Unit, 0);
    LogUnfolds(balls, boost, log, tick);
    if goesOn {
      var told := Reports.With(report, now, count, struck);
      ShotDrops(after, next, told, now, struck, tick + 1, ball);
      InTurn(balls, after, last, here, ShotLog(after, next, now, tick + 1), ball);
    }
  }
  lemma LogUnfolds(balls: Balls, boost: Boost, log: ContactLog, tick: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks
    ensures var (goesOn, after, next, now, _) := WholeShot.Next(balls, boost, log, 0, tick); var here := TickLog(balls, boost, log, Unit, 0);
      ShotLog(balls, boost, log, tick) == if goesOn then here + ShotLog(after, next, now, tick + 1) else here
  { hide *; reveal ShotLog, WholeShot.MostTicks, Table.LogSize, Table.MostContacts, Unit; }
  lemma NoneIsReal(log: ContactLog) ensures Table.Real(log, 0) { reveal Table.Real; }
  lemma BallsUnfold(balls: Balls, boost: Boost, report: Report, log: ContactLog, struck: int32, tick: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= tick < WholeShot.MostTicks && Reports.Sound(report)
    ensures Table.Real(log, 0)
    ensures var (goesOn, after, next, now, count) := WholeShot.Next(balls, boost, log, 0, tick); Table.Real(now, count) && WholeShot.Play(balls, boost, report, log, struck, tick).1 == if goesOn then WholeShot.Play(after, next, Reports.With(report, now, count, struck), now, struck, tick + 1).1 else after
  { hide *; reveal WholeShot.MostTicks, Table.LogSize, Unit; NoneIsReal(log); PlayUnfolds(balls, boost, report, log, struck, tick); }

  // THE THEOREM: the balls the rules are told of are those that were on the table and aren't any more, and no ball comes back by
  // itself.
  lemma T15_WhatDropped(balls: Balls, boost: Boost, log: ContactLog, struck: int32, ball: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && 0 <= ball < Table.Count
    ensures var (_, after, report) := WholeShot.Play(balls, boost, Reports.Nothing(), log, struck, 0);
      StaysOut(balls, after, ball) && (BallSet.Has(report.Potted, ball) <==> Drops(balls, after, ball))
  {
    TheReportIsTrue(balls, boost, Reports.Nothing(), log, struck, 0);
    ShotDrops(balls, boost, Reports.Nothing(), log, struck, 0, ball);
    PottedIsTrue(Reports.Nothing(), ShotLog(balls, boost, log, 0), struck, ball);
    BallSets.HasNone(ball);
    hide WholeShot.Play, ShotLog, HasDropped, Told;
  }

  // ---- they agree ----

  ghost predicate HasRoomFor(balls: Balls, back: bv32)
  {
    BetweenShots.Legal(balls) && (BallSet.Has(back, 9) ==> Placing.HasRoom(balls, 9, Placing.NineSpot(), Placing.MostPlaces))
    && (BallSet.Has(back, 0) ==> Placing.HasRoom(BetweenShots.NineBack(balls, back), 0, Placing.CueSpot(), Placing.MostPlaces))
  }
  ghost predicate CanJudge(game: RulesState) { game.Phase == RulesPhase.Moving && 0 <= game.Fouls0 < PoolRules.LosingFoul && 0 <= game.Fouls1 < PoolRules.LosingFoul }

  // Only the cue ball and the 9 ever go back.
  predicate IsBack(back: bv32) { back == 0 || back == PoolRules.CueBallSet || back == PoolRules.NineBallSet || back == BallSet.Either(PoolRules.NineBallSet, PoolRules.CueBallSet) || back == BallSet.Either(PoolRules.NineBallSet, 0) || back == BallSet.Either(0, PoolRules.CueBallSet) || back == BallSet.Either(0, 0) }
  lemma OnlyTheTwo(back: bv32, i: int) requires IsBack(back) && 0 <= i < 32 && i != 0 && i != 9 ensures !BallSet.Has(back, i)
  {
    BallSets.HasNone(i);
    assert !BallSet.Has(PoolRules.CueBallSet, i) && !BallSet.Has(PoolRules.NineBallSet, i) by { BallSets.SetOnly(0); BallSets.SetOnly(9); BallSets.SetHas(BallSet.Only(0), i); BallSets.SetHas(BallSet.Only(9), i); reveal BallSet.Only; }
    BallSets.HasEither(PoolRules.NineBallSet, PoolRules.CueBallSet, i); BallSets.HasEither(PoolRules.NineBallSet, 0, i); BallSets.HasEither(0, PoolRules.CueBallSet, i); BallSets.HasEither(0, 0, i);
  }
  // What the rules say is on the table then: what was left, and what goes back.
  predicate WithThese(table: bv32, left: bv32, back: bv32) { IsBack(back) && ((back == 0 && table == left) || table == BallSet.Either(left, back)) }
  lemma JudgedTable(game: RulesState, shot: Shot)
    requires -1 <= shot.FirstHit < 32 && CanJudge(game)
    ensures var judged := PoolRules.Judge(game, shot); WithThese(judged.State.OnTable, BallSet.Without(game.OnTable, shot.Potted), judged.Respot)
  {
    var left := game.(OnTable := BallSet.Without(game.OnTable, shot.Potted), Break := false);
    if !game.Training { if game.Kind == GameKind.NineBall { JudgedNine(game, shot, left); } else { JudgedEight(game, shot, left); } }
    hide PoolRules.JudgeNineBall, PoolRules.JudgeEightBall, WithThese;
    if game.Training { reveal WithThese; }
  }
  lemma KeepsTheTable(state: RulesState, seat: int32, inHand: bool)
    ensures PoolRules.NextShot(state, seat, inHand).OnTable == state.OnTable && PoolRules.End(state, seat).OnTable == state.OnTable && PoolRules.SetFouls(state, seat, 0).OnTable == state.OnTable
  { hide PoolRules.CallsPocket; }
  lemma JudgedEight(game: RulesState, shot: Shot, left: RulesState)
    requires -1 <= shot.FirstHit < 32
    ensures var judged := PoolRules.JudgeEightBall(game, shot, left); WithThese(judged.State.OnTable, left.OnTable, judged.Respot)
  {
    forall state: RulesState, seat: int32, inHand: bool {:trigger PoolRules.NextShot(state, seat, inHand)} ensures PoolRules.NextShot(state, seat, inHand).OnTable == state.OnTable { KeepsTheTable(state, seat, inHand); }
    hide PoolRules.IsFoul, PoolRules.CallsPocket, PoolRules.NextShot, PoolRules.GroupOf, PoolRules.BallsOf, PoolRules.OtherSeat, PoolRules.OtherGroup, BallSet.Meet, BallSet.Has, BallSet.Either;
  }
  lemma JudgedNine(game: RulesState, shot: Shot, left: RulesState)
    requires -1 <= shot.FirstHit < 32 && CanJudge(game)
    ensures var judged := PoolRules.JudgeNineBall(game, shot, left); WithThese(judged.State.OnTable, left.OnTable, judged.Respot)
  {
    forall state: RulesState, seat: int32, inHand: bool {:trigger PoolRules.NextShot(state, seat, inHand)} ensures PoolRules.NextShot(state, seat, inHand).OnTable == state.OnTable { KeepsTheTable(state, seat, inHand); }
    hide PoolRules.IsFoul, PoolRules.CallsPocket, PoolRules.NextShot, PoolRules.OtherSeat, BallSet.Has, BallSet.Either, BallSet.IsEmpty;
  }

  lemma PutsBack(balls: Balls, back: bv32, i: int)
    requires HasRoomFor(balls, back) && 0 <= i < Table.Count && (i != 0 && i != 9 ==> !BallSet.Has(back, i))
    ensures Table.IsInPlay(BetweenShots.PutBack(balls, back)[i]) <==> Table.IsInPlay(balls[i]) || BallSet.Has(back, i)
  {
    var nine := BetweenShots.NineBack(balls, back);
    hide Placing.FreePlace, Placing.HasRoom;
    assert BallSet.Has(back, 9) ==> nine[9] == WholeShot.Resting(Placing.FreePlace(balls, 9, Placing.NineSpot()));
    assert BallSet.Has(back, 0) ==> BetweenShots.PutBack(balls, back)[0] == WholeShot.Resting(Placing.FreePlace(nine, 0, Placing.CueSpot()));
    assert i != 0 ==> BetweenShots.PutBack(balls, back)[i] == nine[i];
    assert i != 9 ==> nine[i] == balls[i];
  }

  lemma AgreeOnOne(after: Balls, table: bv32, left: bv32, back: bv32, i: int)
    requires HasRoomFor(after, back) && WithThese(table, left, back) && 0 <= i < Table.Count && (Table.IsInPlay(after[i]) <==> BallSet.Has(left, i))
    ensures Table.IsInPlay(BetweenShots.PutBack(after, back)[i]) <==> BallSet.Has(table, i)
  {
    if i != 0 && i != 9 { OnlyTheTwo(back, i); }
    PutsBack(after, back, i);
    BallSets.HasEither(left, back, i);
    BallSets.HasNone(i);
    hide BetweenShots.PutBack, HasRoomFor;
  }

  // After a shot, and what the rules made of it, and what they put back, for which there is always room.
  lemma T15_AgreeAfterAShot(balls: Balls, boost: Boost, log: ContactLog, struck: int32, game: RulesState, untouched: bool)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && Agree(balls, game) && CanJudge(game)
    ensures var (_, after, report) := WholeShot.Play(balls, boost, Reports.Nothing(), log, struck, 0); var judged := PoolRules.Judge(game, BetweenShots.ForTheRules(report, untouched)); HasRoomFor(after, judged.Respot) && Agree(BetweenShots.PutBack(after, judged.Respot), judged.State)
  {
    var (_, after, report) := WholeShot.Play(balls, boost, Reports.Nothing(), log, struck, 0);
    var shot := BetweenShots.ForTheRules(report, untouched);
    var judged := PoolRules.Judge(game, shot);
    JudgedTable(game, shot);
    BackOnTheTable.BothHaveRoom(after, judged.Respot);
    assert HasRoomFor(after, judged.Respot) by { hide WholeShot.Play, PoolRules.Judge, Placing.HasRoom; }
    forall i | 0 <= i < Table.Count ensures Table.IsInPlay(BetweenShots.PutBack(after, judged.Respot)[i]) <==> BallSet.Has(judged.State.OnTable, i) {
      LeftOver(balls, boost, log, struck, game, i);
      AgreeOnOne(after, judged.State.OnTable, BallSet.Without(game.OnTable, report.Potted), judged.Respot, i);
      hide *;
    }
    hide *; reveal Agree;
  }
  lemma LeftOver(balls: Balls, boost: Boost, log: ContactLog, struck: int32, game: RulesState, i: int32)
    requires WholeShot.Legal(balls) && 0 <= boost.Factor <= 3 * Unit && Agree(balls, game) && 0 <= i < Table.Count
    ensures var (_, after, report) := WholeShot.Play(balls, boost, Reports.Nothing(), log, struck, 0); Table.IsInPlay(after[i]) <==> BallSet.Has(BallSet.Without(game.OnTable, report.Potted), i)
  {
    var (_, after, report) := WholeShot.Play(balls, boost, Reports.Nothing(), log, struck, 0);
    T15_WhatDropped(balls, boost, log, struck, i);
    BallSets.HasWithout(game.OnTable, report.Potted, i);
    hide WholeShot.Play;
  }

  // As they are racked.
  lemma T25_AgreeAtTheStart(balls: Balls, spots: Numbers, right: Numbers, down: Numbers, training: bool, first: int32)
    requires Racks.IsOrder(spots) && Racks.AreOffSpot(right) && Racks.AreOffSpot(down)
    ensures Agree(Racks.EightBall(balls, 0), PoolRules.Start(GameKind.EightBall, training, first)) && Agree(Racks.NineBall(balls, spots, right, down, 0), PoolRules.Start(GameKind.NineBall, training, first))
  {
    reveal BallSet.Has;
    forall i | 0 <= i < 16 ensures BallSet.Has(PoolRules.EightBallRack, i) && (BallSet.Has(PoolRules.NineBallRack, i) <==> i < 10) { RackHas(i); }
  }
  lemma RackHas(i: int) requires 0 <= i < 16 ensures BallSet.Has(PoolRules.EightBallRack, i) && (BallSet.Has(PoolRules.NineBallRack, i) <==> i < 10)
  {
    reveal BallSet.Has;
    if i < 8 { if i < 4 { if i == 0 {} else if i == 1 {} else if i == 2 {} else {} } else { if i == 4 {} else if i == 5 {} else if i == 6 {} else {} } }
    else { if i < 12 { if i == 8 {} else if i == 9 {} else if i == 10 {} else {} } else { if i == 12 {} else if i == 13 {} else if i == 14 {} else {} } }
  }

  // When a ball is placed.
  lemma T21_AgreeAfterAPlacing(balls: Balls, game: RulesState, seat: int32, ball: int32, place: Vec, behindLine: bool)
    requires WholeShot.Legal(balls) && Agree(balls, game) && 0 <= ball < Table.Count && PoolRules.MayPlace(game, seat, ball) && Placing.IsAllowed(balls, ball, place, behindLine)
    ensures Agree(Placing.Put(balls, ball, place), PoolRules.Place(game, seat, ball))
  {
    var after := Placing.Put(balls, ball, place);
    forall i | 0 <= i < Table.Count ensures Table.IsInPlay(after[i]) <==> BallSet.Has(BallSet.Either(game.OnTable, BallSet.Only(ball)), i) {
      Added(game.OnTable, ball, i);
      if i != ball { assert after[i] == balls[i]; }
    }
  }
}
