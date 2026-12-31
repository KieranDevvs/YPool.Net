include "SameRules.dfy"
// The judging of a finished shot: the game's code and the rules agree.
module SameJudge {
  import opened CSharp
  import opened KernelTypes
  import opened BallSets
  import opened Scoring
  import opened SameRules
  import BallSet
  import PoolRules
  import R = TheRules

  ghost predicate Judged(s: RulesState, shot: Shot, j: Judgement)
    requires Valid(s) && s.Phase == RulesPhase.Moving && ValidShot(s, shot)
  {
    Valid(j.State) && AsGame(j.State) == R.Judge(AsGame(s), AsShot(shot)).0 && SetOf(j.Respot) == R.Judge(AsGame(s), AsShot(shot)).1
  }
  function Left(s: RulesState, shot: Shot): RulesState { s.(OnTable := BallSet.Without(s.OnTable, shot.Potted), Break := false) }

  lemma SameJudging(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot)
    requires s.Phase == RulesPhase.Moving
    ensures Judged(s, shot, PoolRules.Judge(s, shot))
  {
    SetWithout(s.OnTable, shot.Potted); Named();
    if s.Training { }
    else if s.Kind == GameKind.NineBall { SameNineBallJudging(s, shot); }
    else { SameEightBallJudging(s, shot); }
  }
  // Nothing is judged at any other time.
  lemma JudgedOnlyWhenMoving(s: RulesState, shot: Shot)
    requires -1 <= shot.FirstHit < 32 && s.Phase != RulesPhase.Moving
    ensures PoolRules.Judge(s, shot).State == s && SetOf(PoolRules.Judge(s, shot).Respot) == {}
  { Named(); }

  // ---- 9-ball ----
  function FoulsOf(s: RulesState): int32 { if s.Turn == 0 then s.Fouls0 else s.Fouls1 }
  lemma SameNineBallJudging(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.NineBall
    ensures Judged(s, shot, PoolRules.JudgeNineBall(s, shot, Left(s, shot)))
  {
    if !PoolRules.IsFoul(s, shot) { NineClean(s, shot); }
    else if FoulsOf(s) == 2 { NineThird(s, shot); }
    else { NineFoul(s, shot); }
  }
  lemma SetFoulsIs(s: RulesState, fouls: int32)
    requires s.Turn in {0, 1}
    ensures AsGame(PoolRules.SetFouls(s, s.Turn, fouls)) == AsGame(s).(fouls := AsGame(s).fouls[s.Turn := fouls])
  { assert AsGame(PoolRules.SetFouls(s, s.Turn, fouls)).fouls == AsGame(s).fouls[s.Turn := fouls]; }
  lemma NineClean(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.NineBall
    requires !PoolRules.IsFoul(s, shot)
    ensures Judged(s, shot, PoolRules.JudgeNineBall(s, shot, Left(s, shot)))
  {
    var left := Left(s, shot);
    var g, h := AsGame(s), AsShot(shot);
    SameFoul(s, shot); SetWithout(s.OnTable, shot.Potted); Named(); SetHas(shot.Potted, 9); SetHas(shot.Potted, 0); SetEmpty(shot.Potted);
    var cleared := PoolRules.SetFouls(left, s.Turn, 0);
    SetFoulsIs(left, 0);
    assert AsGame(left) == g.(table := g.table - h.potted, isBreak := false);
    if !BallSet.Has(shot.Potted, PoolRules.NineBall) {
      var seat := if !BallSet.IsEmpty(shot.Potted) then s.Turn else PoolRules.OtherSeat(s.Turn);
      SameNextShot(cleared, seat, false);
      assert g.table - h.potted + ({} + {}) == g.table - h.potted;
      assert R.Judge(g, h).0 == R.NextShot(AsGame(cleared), seat, false);
    }
  }
  lemma NineThird(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.NineBall
    requires PoolRules.IsFoul(s, shot) && FoulsOf(s) == 2
    ensures Judged(s, shot, PoolRules.JudgeNineBall(s, shot, Left(s, shot)))
  {
    var left := Left(s, shot);
    var g, h := AsGame(s), AsShot(shot);
    SameFoul(s, shot); SetWithout(s.OnTable, shot.Potted); Named(); SetFoulsIs(left, 3);
    assert AsGame(left) == g.(table := g.table - h.potted, isBreak := false);
  }
  function NineRespot(s: RulesState, shot: Shot): bv32
  {
    BallSet.Either(if BallSet.Has(shot.Potted, PoolRules.NineBall) then PoolRules.NineBallSet else BallSet.None,
                   if BallSet.Has(shot.Potted, PoolRules.CueBall) || (s.Break && shot.RackUntouched) then PoolRules.CueBallSet else BallSet.None)
  }
  function NineAfter(s: RulesState, shot: Shot): RulesState requires FoulsOf(s) < 2
  {
    var counted := PoolRules.SetFouls(Left(s, shot), s.Turn, FoulsOf(s) + 1);
    counted.(OnTable := BallSet.Either(counted.OnTable, NineRespot(s, shot)))
  }
  lemma NineRespotIs(s: RulesState, shot: Shot)
    ensures SetOf(NineRespot(s, shot)) == (if R.CUE in SetOf(shot.Potted) || (s.Break && shot.RackUntouched) then {R.CUE} else {}) + (if R.NINE in SetOf(shot.Potted) then {R.NINE} else {})
  {
    Named(); SetHas(shot.Potted, 9); SetHas(shot.Potted, 0);
    SetEither(if BallSet.Has(shot.Potted, PoolRules.NineBall) then PoolRules.NineBallSet else BallSet.None,
              if BallSet.Has(shot.Potted, PoolRules.CueBall) || (s.Break && shot.RackUntouched) then PoolRules.CueBallSet else BallSet.None);
  }
  lemma NineAfterIs(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.NineBall
    requires FoulsOf(s) < 2
    ensures AsGame(NineAfter(s, shot)) == AsGame(s).(table := AsGame(s).table - SetOf(shot.Potted) + SetOf(NineRespot(s, shot)), isBreak := false,
                                                    fouls := AsGame(s).fouls[s.Turn := FoulsOf(s) + 1])
  {
    SetWithout(s.OnTable, shot.Potted); SetFoulsIs(Left(s, shot), FoulsOf(s) + 1);
    SetEither(BallSet.Without(s.OnTable, shot.Potted), NineRespot(s, shot));
  }
  lemma NineFoul(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.NineBall
    requires PoolRules.IsFoul(s, shot) && FoulsOf(s) < 2
    ensures Judged(s, shot, PoolRules.JudgeNineBall(s, shot, Left(s, shot)))
  {
    var g := AsGame(s);
    var after := NineAfter(s, shot);
    NineRespotIs(s, shot); NineAfterIs(s, shot);
    SameNextShot(after, PoolRules.OtherSeat(s.Turn), true);
    NineFoulCode(s, shot); SameFoul(s, shot); NineFoulRules(g, AsShot(shot), AsGame(after), SetOf(NineRespot(s, shot)));
    hide PoolRules.JudgeNineBall; hide R.Judge; hide R.Foul; hide PoolRules.IsFoul; hide R.NextShot; hide PoolRules.NextShot; hide AsGame; hide NineAfter; hide NineRespot;
    assert PoolRules.OtherSeat(s.Turn) == R.Other(g.shooter) by { reveal AsGame; }
  }
  // What the code says, and what the rules say, in the same words.
  lemma NineFoulCode(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.NineBall
    requires PoolRules.IsFoul(s, shot) && FoulsOf(s) < 2
    ensures PoolRules.JudgeNineBall(s, shot, Left(s, shot)) == Judgement(PoolRules.NextShot(NineAfter(s, shot), PoolRules.OtherSeat(s.Turn), true), NineRespot(s, shot))
  { hide PoolRules.IsFoul; hide PoolRules.NextShot; }
  lemma NineFoulRules(g: R.Game, h: R.Shot, after: R.Game, respot: set<int>)
    requires R.Legal(g) && g.stage == R.Moving && R.LegalShot(g, h) && !g.training && g.nineBall && R.Foul(g, h) && g.fouls[g.shooter] < 2
    requires respot == (if R.CUE in h.potted || (g.isBreak && h.rackUntouched) then {R.CUE} else {}) + (if R.NINE in h.potted then {R.NINE} else {})
    requires after == g.(table := g.table - h.potted + respot, isBreak := false, fouls := g.fouls[g.shooter := g.fouls[g.shooter] + 1])
    ensures R.Legal(after.(stage := R.Aiming, shooter := R.Other(g.shooter), ballInHand := true, foulBeforeChoice := false, called := {}))
    ensures R.Judge(g, h) == (R.NextShot(after, R.Other(g.shooter), true), respot)
  { hide R.Foul; }

  // ---- 8-ball ----
  lemma SameEightBallJudging(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.EightBall
    ensures Judged(s, shot, PoolRules.JudgeEightBall(s, shot, Left(s, shot)))
  {
    SetHas(shot.Potted, 6);
    if BallSet.Has(shot.Potted, PoolRules.EightBall) { EightPotted(s, shot); }
    else if s.Group0 != BallGroup.None { WithGroups(s, shot); }
    else { OpenTable(s, shot); }
  }
  lemma EightPotted(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.EightBall
    requires BallSet.Has(shot.Potted, PoolRules.EightBall)
    ensures Judged(s, shot, PoolRules.JudgeEightBall(s, shot, Left(s, shot)))
  {
    SameFoul(s, shot); SameCallsPocket(s); SetWithout(s.OnTable, shot.Potted); Named(); SetHas(shot.Potted, 6); SetHas(shot.Potted, 0);
    var g, h := AsGame(s), AsShot(shot);
    if R.RightBalls(g) == {R.EIGHT} && shot.FirstHit >= 0 {
      assert h.firstHit <= R.RightBalls(g) <==> shot.FirstHit == 6;
      assert h.firstHit == {R.EIGHT} <==> shot.FirstHit == 6 by { assert shot.FirstHit in h.firstHit; }
    }
    assert {h.eightPocket} == g.called <==> shot.EightPocket == s.CalledPocket by {
      if s.CalledPocket < 0 { assert h.eightPocket in {h.eightPocket}; } else { assert h.eightPocket in {h.eightPocket}; assert s.CalledPocket in g.called; }
    }
  }
  function Respot(s: RulesState, shot: Shot): bv32
    requires -1 <= shot.FirstHit < 32
  {
    if PoolRules.IsFoul(s, shot) && (BallSet.Has(shot.Potted, PoolRules.CueBall) || (s.Break && shot.RackUntouched)) then PoolRules.CueBallSet else BallSet.None
  }
  lemma After(s: RulesState, shot: Shot) returns (after: RulesState)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.EightBall
    requires R.EIGHT !in SetOf(shot.Potted)
    ensures after == Left(s, shot).(OnTable := BallSet.Either(Left(s, shot).OnTable, Respot(s, shot)))
    ensures PoolRules.IsFoul(s, shot) == R.Foul(AsGame(s), AsShot(shot))
    ensures SetOf(Respot(s, shot)) == (if R.Foul(AsGame(s), AsShot(shot)) && (R.CUE in SetOf(shot.Potted) || (s.Break && shot.RackUntouched)) then {R.CUE} else {})
    ensures AsGame(after) == AsGame(s).(table := AsGame(s).table - SetOf(shot.Potted) + SetOf(Respot(s, shot)), isBreak := false)
    ensures R.CUE in AsGame(after).table && R.EIGHT in AsGame(after).table
    ensures BallSet.Meet(shot.Potted, PoolRules.SolidsSet) == (SetOf(shot.Potted) * R.SOLIDS != {})
    ensures BallSet.Meet(shot.Potted, PoolRules.StripesSet) == (SetOf(shot.Potted) * R.STRIPES != {})
  {
    SameFoul(s, shot); SetWithout(s.OnTable, shot.Potted); Named(); SetHas(shot.Potted, 0);
    after := Left(s, shot).(OnTable := BallSet.Either(Left(s, shot).OnTable, Respot(s, shot)));
    SetEither(Left(s, shot).OnTable, Respot(s, shot));
    SetMeet(shot.Potted, PoolRules.SolidsSet); SetMeet(shot.Potted, PoolRules.StripesSet);
  }
  // The rules' game before the next shot, on the way through R.Judge.
  function RAfter(g: R.Game, h: R.Shot, respot: set<int>): R.Game { g.(table := g.table - h.potted + respot, isBreak := false) }
  ghost predicate RRespot(g: R.Game, h: R.Shot, respot: set<int>) requires R.Legal(g)
  { respot == if R.Foul(g, h) && (R.CUE in h.potted || (g.isBreak && h.rackUntouched)) then {R.CUE} else {} }

  lemma RespotIs(g: R.Game, h: R.Shot, respot: set<int>)
    requires R.Legal(g) && !g.nineBall && RRespot(g, h, respot)
    ensures R.CUE in h.potted ==> R.Foul(g, h)
    ensures respot == (if R.Foul(g, h) && (R.CUE in h.potted || (g.isBreak && h.rackUntouched)) then {R.CUE} else {})
                    + (if R.Foul(g, h) && g.nineBall && R.NINE in h.potted then {R.NINE} else {})
  {}

  lemma WithGroups(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.EightBall
    requires !BallSet.Has(shot.Potted, PoolRules.EightBall) && s.Group0 != BallGroup.None
    ensures Judged(s, shot, PoolRules.JudgeEightBall(s, shot, Left(s, shot)))
  {
    SetHas(shot.Potted, 6);
    var after := After(s, shot);
    var g, h := AsGame(s), AsShot(shot);
    var group := PoolRules.GroupOf(s, s.Turn);
    SameBallsOf(group); SetMeet(shot.Potted, PoolRules.BallsOf(group));
    assert g.groups[g.shooter] == AsColour(group);
    var own := BallSet.Meet(shot.Potted, PoolRules.BallsOf(group));
    var foul := PoolRules.IsFoul(s, shot);
    var seat := if !foul && own then s.Turn else PoolRules.OtherSeat(s.Turn);
    SameNextShot(after, seat, foul);
    assert !R.Open(g) by { assert 0 in g.groups; }
    WithGroupsRules(g, h, SetOf(Respot(s, shot)));
    assert PoolRules.JudgeEightBall(s, shot, Left(s, shot)) == Judgement(PoolRules.NextShot(after, seat, foul), Respot(s, shot)) by { hide PoolRules.IsFoul; hide PoolRules.NextShot; }
    hide PoolRules.JudgeEightBall; hide R.Judge; hide R.Foul; hide PoolRules.IsFoul; hide R.NextShot; hide PoolRules.NextShot; hide Respot;
  }
  lemma WithGroupsRules(g: R.Game, h: R.Shot, respot: set<int>)
    requires R.Legal(g) && g.stage == R.Moving && R.LegalShot(g, h) && !g.training && !g.nineBall && R.EIGHT !in h.potted && !R.Open(g) && RRespot(g, h, respot)
    ensures var seat := if !R.Foul(g, h) && h.potted * R.BallsOf(g.groups[g.shooter]) != {} then g.shooter else R.Other(g.shooter);
      R.Legal(RAfter(g, h, respot).(stage := R.Aiming, shooter := seat, ballInHand := R.Foul(g, h), foulBeforeChoice := false, called := {})) &&
      R.Judge(g, h) == (R.NextShot(RAfter(g, h, respot), seat, R.Foul(g, h)), respot)
  { RespotIs(g, h, respot); hide R.Foul; }

  lemma OpenTable(s: RulesState, shot: Shot)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.EightBall
    requires !BallSet.Has(shot.Potted, PoolRules.EightBall) && s.Group0 == BallGroup.None
    ensures Judged(s, shot, PoolRules.JudgeEightBall(s, shot, Left(s, shot)))
  {
    SetHas(shot.Potted, 6);
    var after := After(s, shot);
    var solids, stripes := BallSet.Meet(shot.Potted, PoolRules.SolidsSet), BallSet.Meet(shot.Potted, PoolRules.StripesSet);
    if solids && stripes { BothRules(AsGame(s), AsShot(shot), SetOf(Respot(s, shot))); hide R.Judge; hide R.Foul; hide PoolRules.IsFoul; hide R.NextShot; hide PoolRules.NextShot; hide Respot; }
    else { OneKind(s, shot, after, solids, stripes); }
  }
  lemma BothRules(g: R.Game, h: R.Shot, respot: set<int>)
    requires R.Legal(g) && g.stage == R.Moving && R.LegalShot(g, h) && !g.training && !g.nineBall && R.EIGHT !in h.potted && R.Open(g) && RRespot(g, h, respot)
    requires h.potted * R.SOLIDS != {} && h.potted * R.STRIPES != {}
    ensures R.Judge(g, h) == (RAfter(g, h, respot).(stage := R.Choosing, foulBeforeChoice := R.Foul(g, h)), respot)
  { RespotIs(g, h, respot); hide R.Foul; }
  function Given(s: RulesState, shot: Shot, after: RulesState, solids: bool, stripes: bool): RulesState
  {
    if (solids || stripes) && !s.Break && shot.FirstHit != PoolRules.EightBall
    then after.(Group0 := if s.Turn == 0 then (if solids then BallGroup.Solids else BallGroup.Stripes) else PoolRules.OtherGroup(if solids then BallGroup.Solids else BallGroup.Stripes))
    else after
  }
  function RGroups(g: R.Game, h: R.Shot): map<int, R.Colour>
  {
    if (h.potted * R.SOLIDS != {} || h.potted * R.STRIPES != {}) && !g.isBreak && h.firstHit != {R.EIGHT}
    then (var c := if h.potted * R.SOLIDS != {} then R.Solids else R.Stripes; map[g.shooter := c, R.Other(g.shooter) := R.OtherColour(c)]) else map[]
  }
  lemma OneKind(s: RulesState, shot: Shot, after: RulesState, solids: bool, stripes: bool)
    requires Valid(s) && ValidShot(s, shot) && s.Phase == RulesPhase.Moving && !s.Training && s.Kind == GameKind.EightBall
    requires R.EIGHT !in SetOf(shot.Potted) && !BallSet.Has(shot.Potted, PoolRules.EightBall) && s.Group0 == BallGroup.None && !(solids && stripes)
    requires solids == BallSet.Meet(shot.Potted, PoolRules.SolidsSet) && stripes == BallSet.Meet(shot.Potted, PoolRules.StripesSet)
    requires after == Left(s, shot).(OnTable := BallSet.Either(Left(s, shot).OnTable, Respot(s, shot)))
    ensures Judged(s, shot, PoolRules.JudgeEightBall(s, shot, Left(s, shot)))
  {
    var again := After(s, shot);
    var g, h := AsGame(s), AsShot(shot);
    var foul := PoolRules.IsFoul(s, shot);
    var given := Given(s, shot, after, solids, stripes);
    FirstIsEight(shot);
    assert AsGame(given).groups == RGroups(g, h);
    var seat := if !foul && (solids || stripes) then s.Turn else PoolRules.OtherSeat(s.Turn);
    OneKindRules(g, h, SetOf(Respot(s, shot)));
    assert AsGame(given) == RAfter(g, h, SetOf(Respot(s, shot))).(groups := RGroups(g, h));
    SameNextShot(given, seat, foul);
    assert PoolRules.JudgeEightBall(s, shot, Left(s, shot)) == Judgement(PoolRules.NextShot(given, seat, foul), Respot(s, shot)) by { hide PoolRules.IsFoul; hide PoolRules.NextShot; }
    hide PoolRules.JudgeEightBall; hide R.Judge; hide R.Foul; hide PoolRules.IsFoul; hide R.NextShot; hide PoolRules.NextShot; hide Respot;
  }
  lemma OneKindRules(g: R.Game, h: R.Shot, respot: set<int>)
    requires R.Legal(g) && g.stage == R.Moving && R.LegalShot(g, h) && !g.training && !g.nineBall && R.EIGHT !in h.potted && R.Open(g) && RRespot(g, h, respot)
    requires h.potted * R.SOLIDS == {} || h.potted * R.STRIPES == {}
    ensures var seat := if !R.Foul(g, h) && (h.potted * R.SOLIDS != {} || h.potted * R.STRIPES != {}) then g.shooter else R.Other(g.shooter);
      var after := RAfter(g, h, respot).(groups := RGroups(g, h));
      R.Legal(after.(stage := R.Aiming, shooter := seat, ballInHand := R.Foul(g, h), foulBeforeChoice := false, called := {})) &&
      R.Judge(g, h) == (R.NextShot(after, seat, R.Foul(g, h)), respot)
  {
    if !R.Foul(g, h) { SomethingCounted(h.potted); }
    RespotIs(g, h, respot); hide R.Foul;
  }
  lemma FirstIsEight(shot: Shot) ensures shot.FirstHit == 6 <==> AsShot(shot).firstHit == {R.EIGHT}
  { if shot.FirstHit >= 0 { assert shot.FirstHit in AsShot(shot).firstHit; } }
  // On an open table, whatever drops without a foul and without the 8 is a solid or a stripe.
  lemma SomethingCounted(potted: set<int>)
    requires potted <= R.Rack(false) && R.EIGHT !in potted && R.CUE !in potted
    ensures potted != {} <==> potted * R.SOLIDS != {} || potted * R.STRIPES != {}
  {
    if potted != {} { var b :| b in potted; assert b in potted * R.SOLIDS || b in potted * R.STRIPES; }
  }
}
