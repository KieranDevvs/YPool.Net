include "TheShot.dfy"
include "SameRoom.dfy"
include "NextShot.dfy"
include "BreakDraw.dfy"
include "TheBoost.dfy"
// The balls and the rules, joined (TablePlay in Kernel.dfy): what the scoring takes for granted of a shot is what the physics
// gives, at every table that can come about.

// A shot that has been told truly is one the rules can judge.
module TheShotIsLegal {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened TheShotSoFar
  import BallSet
  import BallSets
  import BetweenShots
  import PoolRules
  import R = TheRules
  import Reports
  import Scoring
  import Table
  import WholeShot

  // Racked balls are on the table or not in the game, never in a pocket.
  ghost predicate RackOnly(racked: Balls) { forall i :: 0 <= i < Table.Count ==> racked[i].Pocket == Table.InPlay || racked[i].Pocket == Table.Absent }

  lemma T15_IsLegal(game: RulesState, after: Balls, racked: Balls, report: Report, struck: int32)
    requires SoFar(game.OnTable, after, report, struck) && RackOnly(racked) && 0 <= struck < Table.Count && (!game.Training ==> struck == 0)
    ensures Scoring.ValidShot(game, BetweenShots.ForTheRules(report, BetweenShots.IsUntouched(after, racked, 0)))
  {
    var untouched := BetweenShots.IsUntouched(after, racked, 0);
    var shot := BetweenShots.ForTheRules(report, untouched);
    var g, s := Scoring.AsGame(game), Scoring.AsShot(shot);
    reveal AllTold;
    forall i | i in s.potted ensures i in g.table && 0 <= i < Table.Count && (untouched ==> i == 0) && (s.firstHit == {} && !game.Training ==> i == 0) {
      BallSets.SetHas(report.Potted, i);
      BallSets.SetHas(game.OnTable, i);
      assert Told1(game.OnTable, after[i], report.Potted, i);
      if untouched && i != 0 { assert after[i].Pocket == racked[i].Pocket; }
    }
    if report.FirstHit >= 0 { BallSets.SetHas(game.OnTable, report.FirstHit); }
    if 6 in s.potted { BallSets.SetHas(report.Potted, 6); assert Told1(game.OnTable, after[6], report.Potted, 6); }
  }
}

// What TablePlay goes by and doesn't show itself.
module WhatIsShown {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import FrictionAddsNone
  import Aiming
  import BackOnTheTable
  import BetweenShots
  import BreaksDraw = TheBreaksDraw
  import Fix
  import Lengths
  import OffTheCushion
  import Placing
  import PoolRules
  import Racks
  import TheRacks = LegalRacks
  import Strike
  import Table
  import TablePlay
  import Vectors
  import WholeShot

  // A spin the mark can give is on the ball.
  lemma SpinIsOnTheBall(offset: Vec) requires Aiming.IsSpin(offset) ensures Vectors.Bounded(offset) && Vectors.Length(offset) < 10 * Unit
  {
    var a: int, b: int := offset.X / 65536, offset.Y / 65536;
    assert offset.X == a * 65536 && offset.Y == b * 65536 && a * a + b * b <= 42;
    assert offset.X as int * offset.X as int + offset.Y as int * offset.Y as int == (a * a + b * b) * (65536 * 65536);
    var X, Y := offset.X as real, offset.Y as real;
    assert X * X + Y * Y == (offset.X as int * offset.X as int + offset.Y as int * offset.Y as int) as real;
    assert (a * a + b * b) * (65536 * 65536) <= 42 * (65536 * 65536);
    assert X * X + Y * Y <= 458752.0 * 458752.0;
    assert OffTheCushion.AtMost(offset, 458752.0) by { reveal Lengths.Shorter(); }
    FrictionAddsNone.LengthIsNoMore(offset, 458752.0);
  }
  // A pull the controls give, made 1.4 times longer, is one the kernel takes.
  lemma StretchedIsLegal(tip: Vec) requires Aiming.IsPulled(tip) ensures Vectors.Length(Aiming.Stretched(tip)) <= 12189696
  {
    var after := Aiming.Stretched(tip);
    assert Within(tip.X, 0x100_0000) && Within(tip.Y, 0x100_0000);
    BreaksDraw.SideTimes(tip.X, 91750); BreaksDraw.SideTimes(tip.Y, 91750);
    BreaksDraw.ItsLength(tip, after, 91750);
  }
  lemma PulledIsLegal(aim: Aim, boosted: bool, varies: bool, power: int32) requires Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) && 1 <= power <= Unit
    ensures Strike.IsLegal(TablePlay.Pulled(aim.Tip, boosted), aim.Offset) && Strike.IsLegal(TablePlay.TipOf(aim, boosted, varies, power), aim.Offset)
  {
    SpinIsOnTheBall(aim.Offset);
    StretchedIsLegal(aim.Tip);
    BreaksDraw.AsAgreed(TablePlay.Pulled(aim.Tip, boosted), aim.Offset, boosted, power);
    hide Strike.Varied, Vectors.Length, Aiming.Stretched;
  }

  lemma RackIsLegal(kind: GameKind, deal: Deal) requires TablePlay.IsDeal(deal) ensures WholeShot.Legal(TablePlay.Rack(kind, deal)) && WholeShot.AllStill(TablePlay.Rack(kind, deal))
  {
    var blank: Balls := seq(16, _ => Ball.Ball(Vec(0, 0), Motion(Vec(0, 0), Vec(0, 0), 0, false), Slide(0, 0, Vec(0, 0), Vec(0, 0), Vec(0, 0), Vec(0, 0)), 0));
    TheRacks.EightBallIsLegal(blank);
    TheRacks.NineBallIsLegal(blank, deal.Spots, deal.Right, deal.Down);
  }

  lemma AllRacks() ensures TablePlay.RacksAreLegal()
  {
    forall kind: GameKind, deal: Deal | TablePlay.IsDeal(deal) ensures WholeShot.Legal(TablePlay.Rack(kind, deal)) && WholeShot.AllStill(TablePlay.Rack(kind, deal)) { RackIsLegal(kind, deal); }
    hide *;
    reveal TablePlay.RacksAreLegal;
  }
  lemma AllReturns() ensures TablePlay.AlwaysRoom()
  {
    forall balls: Balls | WholeShot.Legal(balls) ensures Placing.HasRoom(balls, PoolRules.NineBall, Placing.NineSpot(), Placing.MostPlaces) { BackOnTheTable.BothHaveRoom(balls, 0); }
    forall balls: Balls, back: bv32 | WholeShot.Legal(balls) ensures Placing.HasRoom(BetweenShots.NineBack(balls, back), PoolRules.CueBall, Placing.CueSpot(), Placing.MostPlaces) { BackOnTheTable.BothHaveRoom(balls, back); }
    hide *;
    reveal TablePlay.AlwaysRoom;
  }
  lemma AllStrikes() ensures TablePlay.StrikesAreLegal()
  {
    forall aim: Aim, boosted: bool | Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) ensures Strike.IsLegal(TablePlay.Pulled(aim.Tip, boosted), aim.Offset) { PulledIsLegal(aim, boosted, false, 1); }
    forall aim: Aim, boosted: bool, varies: bool, power: int32 | Aiming.IsPulled(aim.Tip) && Aiming.IsSpin(aim.Offset) && 1 <= power <= Unit
      ensures Strike.IsLegal(TablePlay.TipOf(aim, boosted, varies, power), aim.Offset) { PulledIsLegal(aim, boosted, varies, power); }
    hide *;
    reveal TablePlay.StrikesAreLegal;
  }
  // THE THEOREM: every rack is legal, the balls that go back always have room, and every strike the controls can make is one the
  // balls can take, made longer and varied or not.
  lemma ItIsShown() ensures TablePlay.Shown() { AllRacks(); AllReturns(); AllStrikes(); hide *; reveal TablePlay.Shown; }
}

// A table and its balls, whatever happens there.
module TheTableAndItsBalls {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened SameTable
  import opened TheShotIsLegal
  import Aiming
  import BallSet
  import BallSets
  import BetweenShots
  import Placing
  import P = RulesOfPlay
  import PoolRules
  import R = TheRules
  import Racks
  import Reports
  import Scoring
  import Strike
  import Table
  import TablePlay
  import TableRules
  import TheyAgree = InStep
  import TheShotSoFar
  import WhatIsShown
  import WholeShot

  // While nobody's balls move, just the balls the rules have on the table are there, and all are still. While they move, what has
  // been told of the shot is true. And the balls were racked as the game was dealt.
  ghost predicate Racked(t: TableState, b: TableBalls) { RackOnly(b.Racked) && TablePlay.IsDeal(b.Deal) && (TableRules.IsConfirmed(t) ==> b.Racked == TablePlay.Rack(t.Settings.Kind, b.Deal)) }
  ghost predicate InHand(game: RulesState, b: TableBalls)
  {
    && (TablePlay.Waits(game) ==> TheyAgree.Agree(b.Balls, game))
    && (game.Phase == RulesPhase.Moving ==> TheShotSoFar.SoFar(game.OnTable, b.Balls, b.Stroke.Report, b.Stroke.Struck) && (!game.Training ==> b.Stroke.Struck == 0))
  }
  ghost predicate Good(t: TableState, b: TableBalls) { Valid(t) && TablePlay.Fine(t.Game, b) && Racked(t, b) && InHand(t.Game, b) }

  lemma FacesOf(t: TableState) requires Valid(t) ensures t.Game.Kind == t.Settings.Kind && t.Game.Training == t.Settings.Training && 0 <= t.Game.Fouls0 < PoolRules.LosingFoul + 1 && 0 <= t.Game.Fouls1 < PoolRules.LosingFoul + 1
    ensures t.Game.Phase == RulesPhase.Moving ==> TheyAgree.CanJudge(t.Game)
  {}

  // ---- a rack ----

  lemma ARack(kind: GameKind, deal: Deal, training: bool, first: int32) requires TablePlay.IsDeal(deal)
    ensures RackOnly(TablePlay.Rack(kind, deal)) && TheyAgree.Agree(TablePlay.Rack(kind, deal), PoolRules.Start(kind, training, first))
  {
    var blank: Balls := seq(16, _ => Ball.Ball(Vec(0, 0), Motion(Vec(0, 0), Vec(0, 0), 0, false), Slide(0, 0, Vec(0, 0), Vec(0, 0), Vec(0, 0), Vec(0, 0)), 0));
    TheyAgree.T25_AgreeAtTheStart(blank, deal.Spots, deal.Right, deal.Down, training, first);
  }
  lemma JustOpened(settings: TableSettings) requires TablePlay.Shown() ensures RackOnly(TablePlay.Opened(settings).Racked)
  { ARack(settings.Kind, TablePlay.Opened(settings).Deal, settings.Training, 0); }

  // ---- time ----

  // What only the clock can do to a game: end it, or pass the turn; no ball leaves or joins the table.
  ghost predicate ByTime(t: TableState, after: TableState)
  {
    && after.Settings == t.Settings
    && (TablePlay.Waits(after.Game) ==> TablePlay.Waits(t.Game) && after.Game.OnTable == t.Game.OnTable)
    && (after.Game.Phase == RulesPhase.Moving ==> after.Game == t.Game)
    && (TableRules.IsConfirmed(after) ==> TableRules.IsConfirmed(t))
  }
  lemma TimeOnly(t: TableState, now: int64) requires Valid(t) && t.Now <= now <= TableRules.LastTime ensures ByTime(t, TableRules.Advance(t, now)) { OneByOne(t, now); }
  lemma OneByOne(t: TableState, now: int64)
    requires TableRules.Sane(t) && t.Now <= now <= TableRules.LastTime && t.Now < TableRules.Due(t)
    ensures ByTime(t, TableRules.Advance_Loop1(t, now))
    decreases if TableRules.Due(t) <= now then now - t.Since + 1 else 0
  {
    if TableRules.Due(t) <= now {
      var passed := TableRules.Pass(t, TableRules.Due(t));
      var next := TableRules.Elapse(passed);
      AtItsTime(passed);
      OneByOne(next, now);
      hide TableRules.Elapse, TableRules.Sane;
    }
  }
  lemma AtItsTime(t: TableState) requires TableRules.Sane(t) && t.Now == TableRules.Due(t) ensures ByTime(t, TableRules.Elapse(t))
  { TablePlay.Ended(t, PoolRules.Cancel(t.Game)); EndKeepsSettings(t, PoolRules.Cancel(t.Game)); hide TableRules.End; }
  lemma EndKeepsSettings(t: TableState, game: RulesState) requires TableRules.Sane(t) && game.Phase == RulesPhase.Over ensures TableRules.End(t, game).Settings == t.Settings {}

  lemma GoodThen(t: TableState, b: TableBalls, after: TableState) requires Good(t, b) && Valid(after) && ByTime(t, after) ensures Good(after, b)
  { FacesOf(t); FacesOf(after); hide Valid, TheShotSoFar.SoFar; }
  lemma T16_TimeGoesBy(t: TableState, b: TableBalls, now: int64) requires Good(t, b) && t.Now <= now <= TableRules.LastTime ensures Good(TableRules.Advance(t, now), b)
  { SameAdvance(t, now); TimeOnly(t, now); GoodThen(t, b, TableRules.Advance(t, now)); hide *; }

  // ---- a command ----

  ghost predicate Accepted(t: TableState, c: TableCommand, f: TableFacts) { Valid(t) && c.Player != 0 && TableRules.WhyNot(t, c, f) == Refusal.None }

  lemma StaysValid(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) ensures Valid(TableRules.Do(t, c, f)) { SameDo(t, c, f); hide *; }

  // Most commands are like time: they leave the balls alone, or end the game.
  ghost predicate LikeTime(t: TableState, after: TableState) { ByTime(t, after) && after.GameNumber == t.GameNumber }
  lemma Around(t: TableState, c: TableCommand, f: TableFacts)
    requires Accepted(t, c, f) && c.Kind !in {TableCommandKind.Start, TableCommandKind.Confirm, TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.CallPocket, TableCommandKind.ChooseGroup, TableCommandKind.Rerack}
    ensures LikeTime(t, TableRules.Do(t, c, f))
  {
    match c.Kind {
      case Come | Accept | Decline | Sit => TablePlay.Coming(t, c, f);
      case Leave | LeaveRoom | Stand => TablePlay.Going(t, c, f);
      case SetPrivacy | Invite | Boot => TablePlay.Hosting(t, c, f);
      case Resign | AskToCancel | Agree | Refuse | CancelAlone | Forfeit => TablePlay.Ending(t, c, f);
    }
    hide TableRules.Do, TableRules.WhyNot, TableRules.Sane, TableRules.Due;
  }
  // So do calling a pocket and choosing a group.
  lemma CallingOrChoosing(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) && c.Kind in {TableCommandKind.CallPocket, TableCommandKind.ChooseGroup} ensures LikeTime(t, TableRules.Do(t, c, f))
  {}
  lemma LikeTimeIsGood(t: TableState, b: TableBalls, after: TableState, c: TableCommand, aim: Aim, draws: Draws)
    requires Good(t, b) && Valid(after) && LikeTime(t, after) && c.Kind !in {TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.Rerack} && TablePlay.Shown() && TablePlay.AreDraws(draws)
    ensures TablePlay.After(t, after, b, c, aim, draws) == b && Good(after, b)
  { GoodThen(t, b, after); hide Good, Valid, TableRules.IsConfirmed; reveal Good; }

  // What TablePlay makes of a command that is accepted: the table and its balls after it.
  ghost predicate IsAsked(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws)
  { Good(t, b) && c.Player != 0 && TablePlay.Shown() && TablePlay.AreDraws(draws) && TableRules.WhyNot(t, c, TablePlay.Facts(t, b, c, aim, outside)) == Refusal.None }
  ghost predicate Follows(t: TableState, after: TableState, b: TableBalls, c: TableCommand, aim: Aim, draws: Draws)
  {
    && TablePlay.Shown() && TablePlay.Fine(t.Game, b) && TablePlay.AreDraws(draws)
    && (c.Kind == TableCommandKind.Strike || c.Kind == TableCommandKind.PlaceBall ==> t.Game.Phase == RulesPhase.Aiming && 0 <= c.Choice < Table.Count && TablePlay.Fits(t, b, c, aim))
    && (after.Game.Phase == RulesPhase.Aiming || after.Game.Phase == RulesPhase.ChoosingGroup ==> t.Game.Phase == RulesPhase.Aiming || t.Game.Phase == RulesPhase.ChoosingGroup || !TableRules.IsConfirmed(t) || c.Kind == TableCommandKind.Rerack)
    && (c.Kind == TableCommandKind.Strike ==> after.Game.Phase == RulesPhase.Moving)
  }
  lemma ItFollows(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws) requires IsAsked(t, b, c, aim, outside, draws)
    ensures Accepted(t, c, TablePlay.Facts(t, b, c, aim, outside)) && Follows(t, TableRules.Do(t, c, TablePlay.Facts(t, b, c, aim, outside)), b, c, aim, draws)
  {
    var f := TablePlay.Facts(t, b, c, aim, outside);
    hide TableRules.Do, TableRules.WhyNot, TablePlay.Fits, TableRules.IsConfirmed, WholeShot.Legal, WholeShot.AllStill, BetweenShots.IsUntouched;
    TablePlay.ItsPhase(t, c, f);
  }
  ghost function Then(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws): (TableState, TableBalls) requires IsAsked(t, b, c, aim, outside, draws)
  {
    ItFollows(t, b, c, aim, outside, draws);
    var after := TableRules.Do(t, c, TablePlay.Facts(t, b, c, aim, outside));
    (after, TablePlay.After(t, after, b, c, aim, draws))
  }

  // A press may start a game. It is dealt then  // A press may start a game. It is dealt then, but nobody sees a ball of it before both tables have confirmed.
  lemma Pressing(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) && c.Kind == TableCommandKind.Start
    ensures var after := TableRules.Do(t, c, f); !TableRules.IsConfirmed(t) && (LikeTime(t, after) || (after.Settings == t.Settings && after.GameNumber != t.GameNumber && exists first: int32 :: after.Game == PoolRules.Start(t.Settings.Kind, t.Settings.Training, first)))
  {}
  lemma Confirming(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) && c.Kind == TableCommandKind.Confirm
    ensures var after := TableRules.Do(t, c, f); !TableRules.IsConfirmed(t) && !t.Settings.Training && (LikeTime(t, after) || (after.Settings == t.Settings && after.GameNumber == t.GameNumber && t.Game.Phase == RulesPhase.Confirming && after.Game == PoolRules.Confirm(t.Game)))
  {}

  // It is dealt afresh, unless it starts as the last one did, and every ball stays where it was; training is racked at once.
  lemma AStart(t: TableState, b: TableBalls, after: TableState, c: TableCommand, aim: Aim, draws: Draws, first: int32)
    requires Good(t, b) && Valid(after) && c.Kind == TableCommandKind.Start && TablePlay.Shown() && TablePlay.AreDraws(draws) && !TableRules.IsConfirmed(t)
    requires after.Settings == t.Settings && after.GameNumber != t.GameNumber && after.Game == PoolRules.Start(t.Settings.Kind, t.Settings.Training, first)
    ensures Good(after, TablePlay.After(t, after, b, c, aim, draws))
    ensures var now := TablePlay.After(t, after, b, c, aim, draws); now.Deal == (if after.SameStart then b.Deal else TablePlay.Dealt(t.Settings.Training, draws)) && (!t.Settings.Training ==> now.Balls == b.Balls && now.Racked == b.Racked)
  {
    var now := TablePlay.After(t, after, b, c, aim, draws);
    ARack(t.Settings.Kind, now.Deal, t.Settings.Training, first);
    hide Valid, TablePlay.Rack, TablePlay.Dealt, RackOnly, WholeShot.Legal, TheyAgree.Agree;
  }

  // Both have confirmed: now it is racked, as it was dealt.
  lemma BothConfirmed(t: TableState, b: TableBalls, after: TableState, c: TableCommand, aim: Aim, draws: Draws)
    requires Good(t, b) && Valid(after) && c.Kind == TableCommandKind.Confirm && TablePlay.Shown() && TablePlay.AreDraws(draws) && t.Game.Phase == RulesPhase.Confirming
    requires after.Settings == t.Settings && after.GameNumber == t.GameNumber && after.Game == PoolRules.Confirm(t.Game)
    ensures var now := TablePlay.After(t, after, b, c, aim, draws); Good(after, now) && now.Deal == b.Deal && now.Balls == now.Racked == TablePlay.Rack(t.Settings.Kind, b.Deal)
  {
    hide *; reveal Good, TablePlay.Fine, TablePlay.Waits, InHand, Racked, TablePlay.After, TableRules.IsConfirmed, TableRules.IsRunning, PoolRules.Confirm;
    var now := TablePlay.After(t, after, b, c, aim, draws);
    ARack(t.Settings.Kind, now.Deal, false, 0);
    AllOfTheRack(t);
    assert now == TablePlay.Racked(t.Settings.Kind, b.Deal, b.Stroke);
    assert TheyAgree.Agree(now.Balls, after.Game) by { reveal TheyAgree.Agree; }
  }
  // A game that waits to be confirmed has every ball of its rack.
  lemma AllOfTheRack(t: TableState) requires Valid(t) && t.Game.Phase == RulesPhase.Confirming
    ensures forall i :: 0 <= i < Table.Count ==> (BallSet.Has(t.Game.OnTable, i) <==> BallSet.Has(PoolRules.Start(t.Settings.Kind, false, 0).OnTable, i))
  {
    var g := Scoring.AsGame(t.Game);
    assert P.Reached(g) && g.stage == R.Confirming;
    assert g.table == R.Rack(g.nineBall);
    var full := PoolRules.Start(t.Settings.Kind, false, 0).OnTable;
    Scoring.Named();
    assert BallSets.SetOf(full) == R.Rack(g.nineBall);
    forall i | 0 <= i < Table.Count ensures BallSet.Has(t.Game.OnTable, i) <==> BallSet.Has(full, i) { BallSets.SetHas(t.Game.OnTable, i); BallSets.SetHas(full, i); }
  }

  lemma ARerack(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws)
    requires IsAsked(t, b, c, aim, outside, draws) && c.Kind == TableCommandKind.Rerack
    ensures var (after, now) := Then(t, b, c, aim, outside, draws); Good(after, now) && now.Deal == b.Deal.(Power := draws.Power)
  {
    hide Valid, TablePlay.Rack, RackOnly, WholeShot.Legal, WholeShot.AllStill, TableRules.Do, TableRules.WhyNot, TheyAgree.Agree, TablePlay.Facts, TheShotSoFar.SoFar;
    var f := TablePlay.Facts(t, b, c, aim, outside);
    var (after, now) := Then(t, b, c, aim, outside, draws);
    ItFollows(t, b, c, aim, outside, draws);
    StaysValid(t, c, f);
    ItIsRacked(t, c, f);
    ARack(t.Settings.Kind, now.Deal, true, 0);
  }
  lemma ItIsRacked(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) && c.Kind == TableCommandKind.Rerack
    ensures var after := TableRules.Do(t, c, f);
      after.Settings == t.Settings && after.GameNumber == t.GameNumber && after.Game == PoolRules.Start(t.Settings.Kind, true, 0) && t.Settings.Training && TableRules.IsConfirmed(t)
  {}

  lemma AStrike(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws)
    requires IsAsked(t, b, c, aim, outside, draws) && c.Kind == TableCommandKind.Strike
    ensures var (after, now) := Then(t, b, c, aim, outside, draws); Good(after, now)
  {
    hide Valid, TablePlay.Rack, RackOnly, WholeShot.Legal, WholeShot.AllStill, TableRules.Do, TableRules.WhyNot, TheyAgree.Agree, TablePlay.Facts, TablePlay.Struck, TheShotSoFar.SoFar, TableRules.IsConfirmed;
    var f := TablePlay.Facts(t, b, c, aim, outside);
    var (after, now) := Then(t, b, c, aim, outside, draws);
    ItFollows(t, b, c, aim, outside, draws);
    StaysValid(t, c, f);
    ItStrikes(t, c, f);
    assert now == TablePlay.Struck(b, c.Choice, aim);
    AsStruck(t, b, c.Choice, aim);
    assert TableRules.IsConfirmed(after) by { reveal TableRules.IsConfirmed; }
  }
  lemma AsStruck(t: TableState, b: TableBalls, number: int32, aim: Aim)
    requires Good(t, b) && t.Game.Phase == RulesPhase.Aiming && 0 <= number < Table.Count && TablePlay.Shown() && Aiming.IsFair(b.Balls, number, aim.Tip, aim.Offset, aim.Hint)
    ensures var now := TablePlay.Struck(b, number, aim); TheShotSoFar.SoFar(t.Game.OnTable, now.Balls, now.Stroke.Report, number) && now.Stroke.Struck == number
  {
    var boosted := Aiming.IsBoosted(b.Balls, b.Racked, number, aim.Hint);
    var varies := boosted || BetweenShots.IsUntouched(b.Balls, b.Racked, number);
    TablePlay.ALegalStrike(aim, boosted, varies, b.Deal.Power);
    TheShotSoFar.T15_TrueAtFirst(b.Balls, t.Game, number, TablePlay.TipOf(aim, boosted, varies, b.Deal.Power), aim.Offset);
    hide TheShotSoFar.SoFar, WholeShot.Begin, TablePlay.TipOf, Aiming.IsBoosted, BetweenShots.IsUntouched, WholeShot.Legal, Strike.IsLegal, Valid, Racked, TheyAgree.Agree;
  }
  lemma ItStrikes(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) && c.Kind == TableCommandKind.Strike
    ensures var after := TableRules.Do(t, c, f);
      after.Settings == t.Settings && after.GameNumber == t.GameNumber && after.Game.OnTable == t.Game.OnTable && after.Game.Training == t.Game.Training && after.Game.Phase == RulesPhase.Moving && f.Fits && TableRules.IsConfirmed(t) && t.Game.Phase == RulesPhase.Aiming && 0 <= c.Choice < Table.Count && (!t.Game.Training ==> c.Choice == 0)
  {}

  lemma APlacing(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws)
    requires IsAsked(t, b, c, aim, outside, draws) && c.Kind == TableCommandKind.PlaceBall
    ensures var (after, now) := Then(t, b, c, aim, outside, draws); Good(after, now)
  {
    hide Valid, TablePlay.Rack, RackOnly, WholeShot.Legal, WholeShot.AllStill, TableRules.Do, TableRules.WhyNot, TheyAgree.Agree, TablePlay.Facts, TheShotSoFar.SoFar, TableRules.IsConfirmed, Placing.Put, Placing.IsAllowed, PoolRules.Place, PoolRules.MayPlace, BetweenShots.IsUntouched;
    var f := TablePlay.Facts(t, b, c, aim, outside);
    var (after, now) := Then(t, b, c, aim, outside, draws);
    ItFollows(t, b, c, aim, outside, draws);
    StaysValid(t, c, f);
    ItIsPut(t, c, f);
    var behind := !t.Settings.Training && BetweenShots.IsUntouched(b.Balls, b.Racked, 0);
    assert Placing.IsAllowed(b.Balls, c.Choice, aim.Place, behind);
    assert now == b.(Balls := Placing.Put(b.Balls, c.Choice, aim.Place));
    TheyAgree.T21_AgreeAfterAPlacing(b.Balls, t.Game, TableRules.SeatOf(t, c.Player), c.Choice, aim.Place, behind) by { reveal WholeShot.Legal; }
    assert TableRules.IsConfirmed(after) by { reveal TableRules.IsConfirmed; }
  }
  lemma ItIsPut(t: TableState, c: TableCommand, f: TableFacts) requires Accepted(t, c, f) && c.Kind == TableCommandKind.PlaceBall
    ensures var after := TableRules.Do(t, c, f); var seat := TableRules.SeatOf(t, c.Player);
      after.Settings == t.Settings && after.GameNumber == t.GameNumber && seat in {0, 1} && 0 <= c.Choice < Table.Count && PoolRules.MayPlace(t.Game, seat, c.Choice) && after.Game == PoolRules.Place(t.Game, seat, c.Choice) && after.Game.Phase == RulesPhase.Aiming && f.Fits && TableRules.IsConfirmed(t) && t.Game.Phase == RulesPhase.Aiming
  {}

  // THE THEOREM for a command, accepted or refused.
  lemma T16_AfterACommand(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws)
    requires Good(t, b) && c.Player != 0 && TablePlay.Shown() && TablePlay.AreDraws(draws)
    ensures var f := TablePlay.Facts(t, b, c, aim, outside); var why := TableRules.WhyNot(t, c, f);
      if why == Refusal.None then var (after, now) := Then(t, b, c, aim, outside, draws); Good(after, now) else Good(TableRules.Refuse(t, c, why), b)
  {
    assert TableRules.Sane(t);
    hide TablePlay.Facts, Then, TableRules.WhyNot, TablePlay.Shown, TablePlay.AreDraws, TableRules.Refuse, TablePlay.Fine, Valid, Racked, InHand;
    var f := TablePlay.Facts(t, b, c, aim, outside);
    if TableRules.WhyNot(t, c, f) != Refusal.None { ARefusal(t, b, c, f); }
    else if c.Kind == TableCommandKind.Strike { AStrike(t, b, c, aim, outside, draws); }
    else if c.Kind == TableCommandKind.PlaceBall { APlacing(t, b, c, aim, outside, draws); }
    else if c.Kind == TableCommandKind.Rerack { ARerack(t, b, c, aim, outside, draws); }
    else { AnotherCommand(t, b, c, aim, outside, draws); }
  }
  lemma AnotherCommand(t: TableState, b: TableBalls, c: TableCommand, aim: Aim, outside: TableFacts, draws: Draws)
    requires IsAsked(t, b, c, aim, outside, draws) && c.Kind !in {TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.Rerack}
    ensures var (after, now) := Then(t, b, c, aim, outside, draws); Good(after, now)
  {
    hide *; reveal TableRules.Nobody, Accepted, Follows, LikeTime, Good, Valid, IsAsked, Then;
    var f := TablePlay.Facts(t, b, c, aim, outside);
    ItFollows(t, b, c, aim, outside, draws);
    var after := TableRules.Do(t, c, f);
    StaysValid(t, c, f);
    if c.Kind == TableCommandKind.Start { AStartOrNot(t, b, c, f, aim, draws); }
    else if c.Kind == TableCommandKind.Confirm { AConfirming(t, b, c, f, aim, draws); }
    else {
      if c.Kind in {TableCommandKind.CallPocket, TableCommandKind.ChooseGroup} { CallingOrChoosing(t, c, f); } else { Around(t, c, f); }
      LikeTimeIsGood(t, b, after, c, aim, draws);
    }
  }
  lemma AStartOrNot(t: TableState, b: TableBalls, c: TableCommand, f: TableFacts, aim: Aim, draws: Draws)
    requires Good(t, b) && Accepted(t, c, f) && c.Kind == TableCommandKind.Start && Follows(t, TableRules.Do(t, c, f), b, c, aim, draws)
    ensures var after := TableRules.Do(t, c, f); Good(after, TablePlay.After(t, after, b, c, aim, draws))
  {
    hide *; reveal TableRules.Nobody, Accepted, Follows, LikeTime, Good, Valid;
    var after := TableRules.Do(t, c, f);
    StaysValid(t, c, f);
    Pressing(t, c, f);
    if LikeTime(t, after) { LikeTimeIsGood(t, b, after, c, aim, draws); }
    else { var first: int32 :| after.Game == PoolRules.Start(t.Settings.Kind, t.Settings.Training, first); AStart(t, b, after, c, aim, draws, first); }
  }
  lemma AConfirming(t: TableState, b: TableBalls, c: TableCommand, f: TableFacts, aim: Aim, draws: Draws)
    requires Good(t, b) && Accepted(t, c, f) && c.Kind == TableCommandKind.Confirm && Follows(t, TableRules.Do(t, c, f), b, c, aim, draws)
    ensures var after := TableRules.Do(t, c, f); Good(after, TablePlay.After(t, after, b, c, aim, draws))
  {
    hide *; reveal TableRules.Nobody, Accepted, Follows, LikeTime, Good, Valid;
    var after := TableRules.Do(t, c, f);
    StaysValid(t, c, f);
    Confirming(t, c, f);
    if LikeTime(t, after) { LikeTimeIsGood(t, b, after, c, aim, draws); } else { BothConfirmed(t, b, after, c, aim, draws); }
  }
  lemma ARefusal(t: TableState, b: TableBalls, c: TableCommand, f: TableFacts)
    requires Good(t, b) && c.Player != 0 && TableRules.WhyNot(t, c, f) != Refusal.None
    ensures Good(TableRules.Refuse(t, c, TableRules.WhyNot(t, c, f)), b)
  {
    var why := TableRules.WhyNot(t, c, f);
    var after := TableRules.Refuse(t, c, why);
    if c.Opening != t.Opening { assert why == Refusal.Closed && after == t; }
    else if !Means(c) { assert why != Refusal.Barred && after == t; }
    else { SameTurnedAway(t, c, f); }
    assert ByTime(t, after) by { hide TableRules.WhyNot; }
    GoodThen(t, b, after) by { hide TableRules.WhyNot, Good; }
    hide *;
  }

  // ---- a tick ----

  // What is so once a ball has moved on.
  ghost predicate RolledOn(t: TableState, b: TableBalls, goesOn: bool, now: TableBalls)
  {
    && now.Racked == b.Racked && now.Deal == b.Deal && now.Stroke.Struck == b.Stroke.Struck
    && TheShotSoFar.SoFar(t.Game.OnTable, now.Balls, now.Stroke.Report, now.Stroke.Struck) && WholeShot.Legal(now.Balls) && (!goesOn ==> WholeShot.AllStill(now.Balls)) && TablePlay.IsStroke(now.Stroke)
  }
  lemma ATick(t: TableState, b: TableBalls, log: ContactLog, logged: int32)
    requires Good(t, b) && t.Game.Phase == RulesPhase.Moving
    ensures var (goesOn, now, _, _) := TablePlay.Roll(b, log, logged); RolledOn(t, b, goesOn, now) && Good(t, now)
  {
    hide Valid, TablePlay.Rack, RackOnly, WholeShot.Legal, WholeShot.AllStill, TheShotSoFar.SoFar, WholeShot.Next, Reports.With, TablePlay.Roll, TableRules.IsConfirmed;
    var (goesOn, now, _, _) := TablePlay.Roll(b, log, logged);
    TheShotSoFar.T15_StaysTrue(t.Game.OnTable, b.Balls, b.Stroke.Boost, log, b.Stroke.Tick, b.Stroke.Report, b.Stroke.Struck);
    RollIs(b, log, logged);
  }
  lemma RollIs(b: TableBalls, log: ContactLog, logged: int32) requires TablePlay.IsStroke(b.Stroke) && WholeShot.Legal(b.Balls) && WholeShot.Legal(b.Racked) && TablePlay.IsDeal(b.Deal)
    ensures var (goesOn, now, _, _) := TablePlay.Roll(b, log, logged); var (on, after, boost, next, count) := WholeShot.Next(b.Balls, b.Stroke.Boost, log, 0, b.Stroke.Tick);
      Table.Real(next, count) && goesOn == on && now.Balls == after && now.Stroke.Report == Reports.With(b.Stroke.Report, next, count, b.Stroke.Struck) && now.Stroke.Struck == b.Stroke.Struck
  { reveal Table.Real(); hide WholeShot.Next, Reports.With, WholeShot.Legal; }

  // THE THEOREM (T15, T18, T42): the shot the rules judge when the balls have stopped is one they know, and once it is judged and
  // the balls that go back are back, the table is in good order again.
  lemma T15_JudgedAsItWas(t: TableState, b: TableBalls)
    requires Good(t, b) && t.Game.Phase == RulesPhase.Moving && WholeShot.AllStill(b.Balls) && TablePlay.Shown()
    ensures Scoring.ValidShot(t.Game, TablePlay.ShotOf(b))
    ensures var (after, back) := TableRules.ShotOver(t, TablePlay.ShotOf(b)); Good(after, TablePlay.Judged(b, back))
  {
    FacesOf(t);
    T15_IsLegal(t.Game, b.Balls, b.Racked, b.Stroke.Report, b.Stroke.Struck);
    var shot := TablePlay.ShotOf(b);
    SameShotOver(t, shot);
    var judged := PoolRules.Judge(t.Game, shot);
    var (after, back) := TableRules.ShotOver(t, shot);
    var now := TablePlay.Judged(b, back);
    TheyAgree.JudgedTable(t.Game, shot);
    TablePlay.ALegalReturn(b.Balls, back);
    ItIsOver(t, shot);
    assert TheyAgree.HasRoomFor(b.Balls, back) by { hide PoolRules.Judge, Placing.HasRoom, TableRules.ShotOver; }
    forall i | 0 <= i < Table.Count ensures Table.IsInPlay(now.Balls[i]) <==> BallSet.Has(judged.State.OnTable, i) {
      WhatIsLeft(t.Game, b, i);
      TheyAgree.AgreeOnOne(b.Balls, judged.State.OnTable, BallSet.Without(t.Game.OnTable, shot.Potted), back, i);
      hide *;
    }
    assert TheyAgree.Agree(now.Balls, judged.State) by { hide *; reveal TheyAgree.Agree; }
    hide Valid, TablePlay.Rack, RackOnly, WholeShot.Legal, WholeShot.AllStill, TheShotSoFar.SoFar, PoolRules.Judge, TableRules.ShotOver, TheyAgree.Agree, TablePlay.ShotOf, BetweenShots.PutBack;
  }
  lemma ItIsOver(t: TableState, shot: Shot)
    requires Valid(t) && t.Game.Phase == RulesPhase.Moving && Scoring.ValidShot(t.Game, shot) && TheyAgree.CanJudge(t.Game)
    ensures var after := TableRules.ShotOver(t, shot).0; after.Settings == t.Settings && after.Game == PoolRules.Judge(t.Game, shot).State && after.Game.Phase != RulesPhase.Moving && after.Game.Phase != RulesPhase.Confirming
  {
    var judged := PoolRules.Judge(t.Game, shot).State;
    assert judged.Phase != RulesPhase.Moving && judged.Phase != RulesPhase.Confirming;
    if judged.Phase == RulesPhase.Over { TablePlay.Ended(t, judged); }
    hide TableRules.End, PoolRules.Judge;
  }
  lemma WhatIsLeft(game: RulesState, b: TableBalls, i: int) requires TheShotSoFar.SoFar(game.OnTable, b.Balls, b.Stroke.Report, b.Stroke.Struck) && 0 <= i < Table.Count && TablePlay.IsStroke(b.Stroke)
    ensures Table.IsInPlay(b.Balls[i]) <==> BallSet.Has(BallSet.Without(game.OnTable, TablePlay.ShotOf(b).Potted), i)
  {
    reveal TheShotSoFar.AllTold;
    assert TheShotSoFar.Told1(game.OnTable, b.Balls[i], b.Stroke.Report.Potted, i);
    BallSets.HasWithout(game.OnTable, b.Stroke.Report.Potted, i);
  }
}
