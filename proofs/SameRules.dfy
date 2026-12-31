include "Scoring.dfy"
// Move by move, the game's code and the rules agree.
module SameRules {
  import opened CSharp
  import opened KernelTypes
  import opened BallSets
  import opened Scoring
  import BallSet
  import PoolRules
  import R = TheRules

  lemma SameBallsOf(g: BallGroup)
    ensures g != BallGroup.None ==> SetOf(PoolRules.BallsOf(g)) == R.BallsOf(AsColour(g))
    ensures g == BallGroup.None ==> SetOf(PoolRules.BallsOf(g)) == {}
  { Named(); }

  // The balls the shooter may hit first.
  lemma SameRightBalls(s: RulesState)
    requires Valid(s)
    ensures SetOf(PoolRules.RightBalls(s)) == R.RightBalls(AsGame(s))
  {
    if s.Kind == GameKind.NineBall { SameNineBall(s); } else { SameEightBall(s); }
  }
  lemma SameNineBall(s: RulesState)
    requires Valid(s) && s.Kind == GameKind.NineBall
    ensures SetOf(PoolRules.RightBalls(s)) == R.RightBalls(AsGame(s))
  {
    var rest := BallSet.Without(s.OnTable, PoolRules.CueBallSet);
    SetWithout(s.OnTable, PoolRules.CueBallSet); Named(); SetLowest(rest);
    SameLowest(SetOf(s.OnTable), SetOf(rest));
  }
  lemma SameLowest(table: set<int>, others: set<int>)
    requires others == table - {R.CUE}
    ensures (set b | b in others && (forall c | c in others :: b <= c)) == (set b | b in table && b != R.CUE && (forall c | c in table && c != R.CUE :: b <= c))
  {
    forall b ensures (b in others && (forall c | c in others :: b <= c)) <==> (b in table && b != R.CUE && (forall c | c in table && c != R.CUE :: b <= c))
    {
      if b in others && (forall c | c in others :: b <= c) { forall c | c in table && c != R.CUE ensures b <= c { assert c in others; } }
      if b in table && b != R.CUE && (forall c | c in table && c != R.CUE :: b <= c) { forall c | c in others ensures b <= c { assert c in table; } }
    }
  }
  lemma SameEightBall(s: RulesState)
    requires Valid(s) && s.Kind == GameKind.EightBall
    ensures SetOf(PoolRules.RightBalls(s)) == R.RightBalls(AsGame(s))
  {
    var g := AsGame(s);
    var group := PoolRules.GroupOf(s, s.Turn);
    SameBallsOf(group); SetBoth(s.OnTable, PoolRules.BallsOf(group)); SetEmpty(BallSet.Both(s.OnTable, PoolRules.BallsOf(group)));
    Named(); SetBoth(s.OnTable, PoolRules.EightBallSet);
    SetBoth(s.OnTable, PoolRules.ColouredSet); SetEmpty(BallSet.Both(s.OnTable, PoolRules.ColouredSet));
    if s.Group0 == BallGroup.None { AllButTwo(g.table); } else { assert g.groups[g.shooter] == AsColour(group); }
  }
  lemma AllButTwo(table: set<int>)
    requires table <= R.Rack(false)
    ensures table * (R.SOLIDS + R.STRIPES) == table - {R.CUE, R.EIGHT}
    ensures table - {R.CUE, R.EIGHT} == {} <==> table == table * {R.CUE, R.EIGHT}
  {
    assert table == table * {R.CUE, R.EIGHT} + (table - {R.CUE, R.EIGHT});
  }

  lemma SameCallsPocket(s: RulesState)
    requires Valid(s)
    ensures PoolRules.CallsPocket(s) == R.EightIsRight(AsGame(s))
  { SameRightBalls(s); SetSame(PoolRules.RightBalls(s), PoolRules.EightBallSet); Named(); }

  lemma SameFoul(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot)
    ensures PoolRules.IsFoul(s, shot) == R.Foul(AsGame(s), AsShot(shot))
  {
    SameRightBalls(s); SetEmpty(shot.Potted); SetHas(shot.Potted, 0);
    if shot.FirstHit >= 0 {
      SetHas(PoolRules.RightBalls(s), shot.FirstHit);
      assert {shot.FirstHit} <= R.RightBalls(AsGame(s)) <==> shot.FirstHit in R.RightBalls(AsGame(s));
    }
  }

  lemma SameNextShot(s: RulesState, seat: int32, ballInHand: bool)
    requires Valid(s.(Phase := RulesPhase.Aiming, Turn := seat, BallInHand := ballInHand, FoulBeforeChoice := false, CalledPocket := -1))
    ensures AsGame(PoolRules.NextShot(s, seat, ballInHand)) == R.NextShot(AsGame(s), seat, ballInHand)
    ensures Valid(PoolRules.NextShot(s, seat, ballInHand))
  {
    var next := s.(Phase := RulesPhase.Aiming, Turn := seat, BallInHand := ballInHand, FoulBeforeChoice := false);
    var plain := next.(CalledPocket := -1);
    SamePocketAnyCall(next, plain);
    SameCallsPocket(plain);
    hide PoolRules.CallsPocket; hide R.EightIsRight;
    assert AsGame(plain) == AsGame(s).(stage := R.Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {});
    if PoolRules.CallsPocket(next) { assert PoolRules.NextShot(s, seat, ballInHand) == plain.(CalledPocket := 1); } else { assert PoolRules.NextShot(s, seat, ballInHand) == plain; }
  }
  lemma SamePocketAnyCall(a: RulesState, b: RulesState)
    requires b == a.(CalledPocket := -1)
    ensures PoolRules.CallsPocket(a) == PoolRules.CallsPocket(b)
  {}

  // ---- the moves ----
  lemma SameStart(kind: GameKind, training: bool, first: int32)
    requires first in {0, 1}
    ensures Valid(PoolRules.Start(kind, training, first))
    ensures AsGame(PoolRules.Start(kind, training, first)) == R.Start(kind == GameKind.NineBall, training, first)
  { Named(); }

  lemma SameReady(s: RulesState)
    requires Valid(s)
    ensures AsGame(PoolRules.Confirm(s)) == R.Step(AsGame(s), R.Ready) && Valid(PoolRules.Confirm(s))
  {}

  lemma SameStrike(s: RulesState, seat: int32, ball: int32, isBreak: bool)
    requires Valid(s) && 0 <= ball < 32
    ensures AsGame(PoolRules.Strike(s, seat, ball, isBreak)) == R.Step(AsGame(s), R.Strike(seat, ball, isBreak))
    ensures Valid(PoolRules.Strike(s, seat, ball, isBreak))
  {
    SetHas(s.OnTable, ball);
  }

  lemma SamePlace(s: RulesState, seat: int32, ball: int32)
    requires Valid(s) && 0 <= ball < 32
    ensures AsGame(PoolRules.Place(s, seat, ball)) == R.Step(AsGame(s), R.Place(seat, ball))
    ensures Valid(PoolRules.Place(s, seat, ball))
  {
    SameMayPlace(s, seat, ball); SetOnly(ball); SetEither(s.OnTable, BallSet.Only(ball)); Named();
    hide PoolRules.MayPlace;
    if PoolRules.MayPlace(s, seat, ball) { assert ball in R.Rack(AsGame(s).nineBall); }
  }
  lemma SameMayPlace(s: RulesState, seat: int32, ball: int32)
    requires Valid(s) && 0 <= ball < 32
    ensures PoolRules.MayPlace(s, seat, ball) == (s.Phase == RulesPhase.Aiming && seat == s.Turn && ball in R.Rack(s.Kind == GameKind.NineBall) && (s.Training || (ball == R.CUE && s.BallInHand)))
  {
    Named();
    var rack := if s.Kind == GameKind.NineBall then PoolRules.NineBallRack else PoolRules.EightBallRack;
    SetHas(rack, ball);
  }

  lemma SameCall(s: RulesState, seat: int32, pocket: int32)
    requires Valid(s)
    ensures AsGame(PoolRules.CallPocket(s, seat, pocket)) == R.Step(AsGame(s), R.Call(seat, pocket))
    ensures Valid(PoolRules.CallPocket(s, seat, pocket))
  { SameCallsPocket(s); }

  lemma SameChoose(s: RulesState, seat: int32, group: BallGroup)
    requires Valid(s) && group != BallGroup.None
    ensures AsGame(PoolRules.ChooseGroup(s, seat, group)) == R.Step(AsGame(s), R.Choose(seat, AsColour(group)))
    ensures Valid(PoolRules.ChooseGroup(s, seat, group))
  {
    if PoolRules.MayChoose(s, seat, group) {
      var chosen := s.(Group0 := if s.Turn == 0 then group else PoolRules.OtherGroup(group));
      var next := if s.FoulBeforeChoice then PoolRules.OtherSeat(s.Turn) else s.Turn;
      var plain := chosen.(Phase := RulesPhase.Aiming, Turn := next, BallInHand := s.FoulBeforeChoice, FoulBeforeChoice := false, CalledPocket := -1);
      assert AsGame(chosen).groups == map[seat := AsColour(group), R.Other(seat) := R.OtherColour(AsColour(group))];
      assert AsGame(chosen) == AsGame(s).(groups := map[seat := AsColour(group), R.Other(seat) := R.OtherColour(AsColour(group))]);
      assert Valid(plain);
      SameNextShot(chosen, next, s.FoulBeforeChoice);
    }
  }

  // Choosing neither changes nothing, whoever asks.
  lemma SameChooseNone(s: RulesState, seat: int32) ensures PoolRules.ChooseGroup(s, seat, BallGroup.None) == s {}

  lemma SameTimeOut(s: RulesState)
    requires Valid(s)
    ensures AsGame(PoolRules.TimeOut(s)) == R.Step(AsGame(s), R.TimeOut) && Valid(PoolRules.TimeOut(s))
  {
    if !s.Training && (s.Phase == RulesPhase.Aiming || s.Phase == RulesPhase.ChoosingGroup) {
      SameNextShot(s, PoolRules.OtherSeat(s.Turn), true);
    }
  }

  lemma SameResign(s: RulesState, seat: int32)
    requires Valid(s) && seat in {0, 1}
    ensures AsGame(PoolRules.Resign(s, seat)) == R.Step(AsGame(s), R.Resign(seat)) && Valid(PoolRules.Resign(s, seat))
  {}
  lemma SameCancel(s: RulesState)
    requires Valid(s)
    ensures AsGame(PoolRules.Cancel(s)) == R.Step(AsGame(s), R.Cancel) && Valid(PoolRules.Cancel(s))
  {}
  lemma SameRerack(s: RulesState)
    requires Valid(s)
    ensures AsGame(PoolRules.Rerack(s)) == R.Step(AsGame(s), R.Rerack) && Valid(PoolRules.Rerack(s))
  { if s.Training && s.Phase != RulesPhase.Over { SameStart(s.Kind, true, 0); } }
}
