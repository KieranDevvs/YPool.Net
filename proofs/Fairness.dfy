include "RulesOfPlay.dfy"
// T27: both seats are treated alike. T28: every game can still be won.
module Fairness {
  import opened TheRules
  import opened RulesOfPlay

  // ==== T27. Swap the players and the same move gives the same outcome, swapped. ====
  function SwapSeats(w: set<int>): set<int> requires w <= {0, 1} { set seat | seat in w :: Other(seat) }
  ghost predicate HasSeats(g: Game) { (Open(g) || g.groups.Keys == {0, 1}) && g.fouls.Keys == {0, 1} && g.winner <= {0, 1} }
  function Swap(g: Game): Game
    requires HasSeats(g)
  {
    g.(shooter := Other(g.shooter), groups := if Open(g) then g.groups else map[0 := g.groups[1], 1 := g.groups[0]],
       fouls := map[0 := g.fouls[1], 1 := g.fouls[0]], winner := SwapSeats(g.winner))
  }
  function SwapMove(m: Move): Move
  {
    match m
    case Strike(seat, ball, isBreak) => Strike(Other(seat), ball, isBreak)
    case Place(seat, ball) => Place(Other(seat), ball)
    case Call(seat, pocket) => Call(Other(seat), pocket)
    case Choose(seat, colour) => Choose(Other(seat), colour)
    case Resign(seat) => Resign(Other(seat))
    case _ => m
  }
  lemma SwapWinners()
    ensures SwapSeats({}) == {} && SwapSeats({0}) == {1} && SwapSeats({1}) == {0}
  { assert Other(0) == 1 && Other(1) == 0; assert 0 in {0} && 1 in {1}; }
  lemma SwapIsReached(g: Game)
    requires Reached(g) && !g.training
    ensures Reached(Swap(g)) && RightBalls(Swap(g)) == RightBalls(g) && Open(Swap(g)) == Open(g)
  {
    SwapWinners();
    if !Open(g) { assert 0 in Swap(g).groups; }
    assert RightBalls(Swap(g)) == RightBalls(g);
  }
  lemma T27_BothSeatsAlike(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && !g.training
    ensures Reached(Swap(g)) && LegalMove(Swap(g), SwapMove(m)) && Reached(Step(g, m))
    ensures Step(Swap(g), SwapMove(m)) == Swap(Step(g, m))
  {
    SwapIsReached(g); StepIsReached(g, m); SwapWinners();
    match m
    case Stopped(shot) => if g.stage == Moving { SwapJudge(g, shot); }
    case TimeOut => if Step(g, m) != g { SwapNextShot(g, Other(g.shooter), true); }
    case Choose(seat, colour) =>
      if Step(g, m) != g {
        var given := g.(groups := map[seat := colour, Other(seat) := OtherColour(colour)]);
        SwapNextShot(given, if g.foulBeforeChoice then Other(seat) else seat, g.foulBeforeChoice);
        assert Swap(given) == Swap(g).(groups := map[Other(seat) := colour, Other(Other(seat)) := OtherColour(colour)]);
      }
    case _ =>
  }
  lemma SwapNextShot(g: Game, seat: int, ballInHand: bool)
    requires seat in {0, 1} && HasSeats(g) && !g.training
    requires Legal(g.(stage := Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {}))
    ensures Legal(NextShot(g, seat, ballInHand))
    ensures Legal(Swap(g).(stage := Aiming, shooter := Other(seat), ballInHand := ballInHand, foulBeforeChoice := false, called := {}))
    ensures NextShot(Swap(g), Other(seat), ballInHand) == Swap(NextShot(g, seat, ballInHand))
  {
    SwapWinners();
    var next := g.(stage := Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {});
    var swapped := Swap(g).(stage := Aiming, shooter := Other(seat), ballInHand := ballInHand, foulBeforeChoice := false, called := {});
    assert swapped == Swap(next);
    if !Open(g) { assert 0 in swapped.groups; }
    assert RightBalls(swapped) == RightBalls(next);
  }
  lemma SwapJudge(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && Reached(Judge(g, s).0)
    ensures Judge(Swap(g), s).0 == Swap(Judge(g, s).0) && Judge(Swap(g), s).1 == Judge(g, s).1
  {
    SwapIsReached(g); JudgeIsReached(g, s); SwapFoul(g, s);
    SwapStage(g, s); SwapTable(g, s);
    if Judge(g, s).0.stage == Aiming {
      SwapFouls(g, s); SwapGroups(g, s); SwapTurn(g, s);
      var after, seat := NextIs(g, s);
      SwapNextShot(after, seat, Foul(g, s));
      var after', seat' := NextIs(Swap(g), s);
      assert after' == Swap(after);
    } else { SwapWinners(); SwapEnd(g, s); }
  }
  lemma SwapFoul(g: Game, s: Shot)
    requires Reached(g) && LegalShot(g, s) && !g.training
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && Foul(Swap(g), s) == Foul(g, s)
  { SwapIsReached(g); }
  lemma SwapStage(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && Judge(Swap(g), s).0.stage == Judge(g, s).0.stage
  { SwapFoul(g, s); }
  lemma SwapTable(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && Judge(Swap(g), s).0.table == Judge(g, s).0.table && Judge(Swap(g), s).1 == Judge(g, s).1
  { SwapFoul(g, s); }
  lemma SwapFouls(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && Judge(g, s).0.stage == Aiming
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && Judge(g, s).0.fouls.Keys == {0, 1}
    ensures Judge(Swap(g), s).0.fouls == map[0 := Judge(g, s).0.fouls[1], 1 := Judge(g, s).0.fouls[0]]
  { SwapFoul(g, s); T23_Counts(g, s); T23_Counts(Swap(g), s); hide Judge; hide Foul; }
  lemma SwapGroups(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && Judge(g, s).0.stage == Aiming
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s)
    ensures var groups := Judge(g, s).0.groups; if groups == map[] then Judge(Swap(g), s).0.groups == map[]
      else groups.Keys == {0, 1} && Judge(Swap(g), s).0.groups == map[0 := groups[1], 1 := groups[0]]
  {
    SwapFoul(g, s); T21_Groups(g, s); T21_Groups(Swap(g), s); JudgeIsReached(g, s);
    assert Gives(Swap(g), s, Solids) == Gives(g, s, Solids) && Gives(Swap(g), s, Stripes) == Gives(g, s, Stripes);
    hide Judge; hide Gives;
  }
  lemma SwapTurn(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && Judge(g, s).0.stage == Aiming
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && Judge(Swap(g), s).0.shooter == Other(Judge(g, s).0.shooter)
  { SwapFoul(g, s); }
  lemma SwapEnd(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && Judge(g, s).0.stage != Aiming
    ensures Reached(Swap(g)) && LegalShot(Swap(g), s) && HasSeats(Judge(g, s).0) && Judge(Swap(g), s).0 == Swap(Judge(g, s).0)
  { SwapFoul(g, s); SwapWinners(); SwapStage(g, s); SwapTable(g, s); }

  // ==== T28. From every state a game can reach, legal moves lead on to an end the shooter can win. ====
  ghost predicate CanBeWonBy(g: Game, seat: int, moves: nat)
    requires Reached(g)
    decreases moves
  {
    (g.stage == Over && g.winner == {seat}) ||
    (moves > 0 && exists m :: LegalMove(g, m) && !m.Resign? && !m.Cancel? && !m.TimeOut? && StepReached(g, m) && CanBeWonBy(Step(g, m), seat, moves - 1))
  }
  ghost predicate StepReached(g: Game, m: Move) requires Reached(g) && LegalMove(g, m) { Reached(Step(g, m)) }

  lemma Then(g: Game, m: Move, seat: int, moves: nat)
    requires Reached(g) && LegalMove(g, m) && !m.Resign? && !m.Cancel? && !m.TimeOut?
    requires Reached(Step(g, m)) && CanBeWonBy(Step(g, m), seat, moves)
    ensures CanBeWonBy(g, seat, moves + 1)
  { assert StepReached(g, m); }

  // The shooter pots the ball asked for, with a clean shot.
  function Pot(b: int, first: int, pocket: int): Shot { Shot({first}, true, {b}, pocket, false) }

  lemma T28_ShooterCanWin(g: Game) returns (moves: nat)
    requires Reached(g) && !g.training && g.stage == Aiming
    ensures CanBeWonBy(g, g.shooter, moves)
    decreases |g.table|
  {
    var strike := Strike(g.shooter, CUE, false);
    var moving := Step(g, strike);
    StepIsReached(g, strike);
    assert moving.table == g.table && moving.stage == Moving;
    if g.nineBall {
      var low := T26_Lowest(moving);
      var shot := Pot(NINE, low, 0);
      T23_NineWins(moving, shot);
      StepIsReached(moving, Stopped(shot));
      Then(moving, Stopped(shot), g.shooter, 0);
      moves := 2;
    } else if EightIsRight(moving) {
      var pocket :| 0 <= pocket < POCKETS && moving.called == {pocket};
      var shot := Pot(EIGHT, EIGHT, pocket);
      OnlyEight(moving);
      T22_WhoWins(moving, shot);
      StepIsReached(moving, Stopped(shot));
      Then(moving, Stopped(shot), g.shooter, 0);
      moves := 2;
    } else {
      var b := OneToPot(moving);
      var shot := Pot(b, b, 0);
      assert LegalShot(moving, shot);
      StepIsReached(moving, Stopped(shot));
      var next := Step(moving, Stopped(shot));
      PotsOne(moving, b);
      assert next.table == g.table - {b};
      assert b in g.table;
      var rest := T28_ShooterCanWin(next);
      Then(moving, Stopped(shot), g.shooter, rest);
      moves := rest + 2;
    }
    Then(g, strike, g.shooter, moves - 1);
  }
  lemma OneToPot(g: Game) returns (b: int)
    requires Reached(g) && !g.training && g.stage == Moving && !g.nineBall && !EightIsRight(g)
    ensures b in RightBalls(g) && b != EIGHT && b != CUE && b in g.table
  {
    OnlyEight(g);
    if Open(g) { assert exists b :: b in g.table && b !in {CUE, EIGHT}; b :| b in g.table && b !in {CUE, EIGHT}; assert g.table != g.table * {CUE, EIGHT} by { assert b !in g.table * {CUE, EIGHT}; } }
    else { b :| b in g.table && b in BallsOf(g.groups[g.shooter]); assert b in g.table * BallsOf(g.groups[g.shooter]); }
  }
  lemma PotsOne(g: Game, b: int)
    requires Reached(g) && !g.training && g.stage == Moving && !g.nineBall && !EightIsRight(g)
    requires b in RightBalls(g) && b != EIGHT && b != CUE && b in g.table && LegalShot(g, Pot(b, b, 0))
    ensures var next := Step(g, Stopped(Pot(b, b, 0))); next.stage == Aiming && next.shooter == g.shooter && next.table == g.table - {b}
  {
    var shot := Pot(b, b, 0);
    assert !Foul(g, shot);
    assert b in SOLIDS || b in STRIPES;
    if b in SOLIDS { assert shot.potted * STRIPES == {}; } else { assert shot.potted * SOLIDS == {}; }
    if !Open(g) { assert b in g.table * BallsOf(g.groups[g.shooter]); assert b in shot.potted * BallsOf(g.groups[g.shooter]); }
    else { assert b in shot.potted * SOLIDS || b in shot.potted * STRIPES; }
    var after, seat := NextIs(g, shot);
  }
  // From any other stage the game moves on to aiming, whatever happened in the shot.
  lemma T28_MovesOn(g: Game)
    requires Reached(g) && !g.training && g.stage != Over && g.stage != Aiming
    ensures g.stage == Confirming ==> Step(g, Ready).stage == Aiming
    ensures g.stage == Choosing ==> Step(g, Choose(g.shooter, Solids)).stage == Aiming && Step(g, Choose(g.shooter, Stripes)).stage == Aiming
    ensures g.stage == Moving ==> forall s :: LegalShot(g, s) ==> Step(g, Stopped(s)).stage in {Aiming, Choosing, Over}
  {}
}
