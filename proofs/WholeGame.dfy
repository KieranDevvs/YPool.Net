include "SameJudge.dfy"
include "Fairness.dfy"
// Any game at all, played move by move through the game's own code, is the game the rules describe.
module WholeGame {
  import opened CSharp
  import opened KernelTypes
  import opened Scoring
  import opened SameRules
  import opened SameJudge
  import PoolRules
  import R = TheRules
  import P = RulesOfPlay

  datatype Move =
    | Confirm | Strike(seat: int32, ball: int32, isBreak: bool) | Place(seat: int32, ball: int32) | Call(seat: int32, pocket: int32)
    | Choose(seat: int32, group: BallGroup) | Judge(shot: Shot) | TimeOut | Resign(seat: int32) | Cancel | Rerack

  // What the shell around the kernel must make sure of before it calls it.
  ghost predicate MayAsk(s: RulesState, m: Move)
  {
    match m
    case Strike(_, ball, _) => 0 <= ball < 32
    case Place(_, ball) => 0 <= ball < 32
    case Judge(shot) => ValidShot(s, shot)
    case Resign(seat) => seat in {0, 1}
    case _ => true
  }
  // The code's answer.
  function Play(s: RulesState, m: Move): RulesState
    requires Valid(s) && MayAsk(s, m)
  {
    match m
    case Confirm => PoolRules.Confirm(s)
    case Strike(seat, ball, isBreak) => PoolRules.Strike(s, seat, ball, isBreak)
    case Place(seat, ball) => PoolRules.Place(s, seat, ball)
    case Call(seat, pocket) => PoolRules.CallPocket(s, seat, pocket)
    case Choose(seat, group) => PoolRules.ChooseGroup(s, seat, group)
    case Judge(shot) => PoolRules.Judge(s, shot).State
    case TimeOut => PoolRules.TimeOut(s)
    case Resign(seat) => PoolRules.Resign(s, seat)
    case Cancel => PoolRules.Cancel(s)
    case Rerack => PoolRules.Rerack(s)
  }
  // The rules' answer.
  function AsMove(m: Move): R.Move
    requires m.Choose? ==> m.group != BallGroup.None
  {
    match m
    case Confirm => R.Ready
    case Strike(seat, ball, isBreak) => R.Strike(seat, ball, isBreak)
    case Place(seat, ball) => R.Place(seat, ball)
    case Call(seat, pocket) => R.Call(seat, pocket)
    case Choose(seat, group) => R.Choose(seat, AsColour(group))
    case Judge(shot) => R.Stopped(AsShot(shot))
    case TimeOut => R.TimeOut
    case Resign(seat) => R.Resign(seat)
    case Cancel => R.Cancel
    case Rerack => R.Rerack
  }

  lemma SameMove(s: RulesState, m: Move)
    requires Valid(s) && MayAsk(s, m) && P.Reached(AsGame(s))
    ensures Valid(Play(s, m)) && P.Reached(AsGame(Play(s, m)))
    ensures m.Choose? && m.group == BallGroup.None ==> Play(s, m) == s
    ensures !(m.Choose? && m.group == BallGroup.None) ==> R.LegalMove(AsGame(s), AsMove(m)) && AsGame(Play(s, m)) == R.Step(AsGame(s), AsMove(m))
  {
    if m.Choose? && m.group == BallGroup.None { SameChooseNone(s, m.seat); return; }
    match m {
      case Confirm => SameReady(s);
      case Strike(seat, ball, isBreak) => SameStrike(s, seat, ball, isBreak);
      case Place(seat, ball) => SamePlace(s, seat, ball);
      case Call(seat, pocket) => SameCall(s, seat, pocket);
      case Choose(seat, group) => SameChoose(s, seat, group);
      case Judge(shot) => if s.Phase == RulesPhase.Moving { SameJudging(s, shot); } else { JudgedOnlyWhenMoving(s, shot); }
      case TimeOut => SameTimeOut(s);
      case Resign(seat) => SameResign(s, seat);
      case Cancel => SameCancel(s);
      case Rerack => SameRerack(s);
    }
    P.StepIsReached(AsGame(s), AsMove(m));
  }

  // A whole game: any moves, in any order, as long as the shell keeps its side.
  ghost predicate Follows(first: RulesState, moves: seq<Move>, last: RulesState)
    requires Valid(first)
    decreases |moves|
  {
    if moves == [] then last == first
    else MayAsk(first, moves[0]) && Valid(Play(first, moves[0])) && Follows(Play(first, moves[0]), moves[1..], last)
  }
  lemma AnyGame(kind: GameKind, training: bool, first: int32, moves: seq<Move>, last: RulesState)
    requires first in {0, 1} && Valid(PoolRules.Start(kind, training, first)) && Follows(PoolRules.Start(kind, training, first), moves, last)
    ensures Valid(last) && P.Reached(AsGame(last))
  {
    SameStart(kind, training, first); P.StartIsReached(kind == GameKind.NineBall, training, first);
    AnyGameFrom(PoolRules.Start(kind, training, first), moves, last);
  }
  lemma AnyGameFrom(first: RulesState, moves: seq<Move>, last: RulesState)
    requires Valid(first) && P.Reached(AsGame(first)) && Follows(first, moves, last)
    ensures Valid(last) && P.Reached(AsGame(last))
    decreases |moves|
  { if moves != [] { SameMove(first, moves[0]); AnyGameFrom(Play(first, moves[0]), moves[1..], last); } }
}
