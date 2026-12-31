include "TheRules.dfy"
// The plan's rules about turns, fouls and scoring, one theorem each, for every game that can be reached.
module RulesOfPlay {
  import opened TheRules

  // A game that can be reached: legal, and with a pocket called exactly when there is one to call (T22).
  ghost predicate Reached(g: Game)
  {
    && Legal(g)
    && (g.called == {} || exists p :: 0 <= p < POCKETS && g.called == {p})
    && (g.stage == Confirming ==> g == Start(g.nineBall, false, g.shooter))
    && (g.stage in {Aiming, Moving} ==> (g.called != {} <==> EightIsRight(g)))
    && (g.stage in {Over, Choosing} ==> g.called == {})
  }

  lemma StartIsReached(nineBall: bool, training: bool, first: int)
    requires first in {0, 1}
    ensures Reached(Start(nineBall, training, first))
  { var g := Start(nineBall, training, first); assert 1 in g.table && 3 in g.table; }

  lemma NextShotIsReached(g: Game, seat: int, ballInHand: bool)
    requires Legal(g.(stage := Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {}))
    ensures Reached(NextShot(g, seat, ballInHand))
    ensures NextShot(g, seat, ballInHand).table == g.table && NextShot(g, seat, ballInHand).groups == g.groups
    ensures NextShot(g, seat, ballInHand).fouls == g.fouls && NextShot(g, seat, ballInHand).winner == g.winner
    ensures NextShot(g, seat, ballInHand).stage == Aiming && NextShot(g, seat, ballInHand).shooter == seat && NextShot(g, seat, ballInHand).ballInHand == ballInHand
  {
    var next := g.(stage := Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {});
    assert RightBalls(NextShot(g, seat, ballInHand)) == RightBalls(next);
  }

  // Whatever is played, the game stays one that can be reached.
  lemma StepIsReached(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m)
    ensures Reached(Step(g, m))
  {
    match m
    case Ready => if g.stage == Confirming { StartIsReached(g.nineBall, false, g.shooter); assert !EightIsRight(Step(g, m)) by { assert 1 in g.table; } }
    case Strike(seat, ball, isBreak) => assert RightBalls(Step(g, m)) == RightBalls(g);
    case Place(seat, ball) => PlaceKeepsRight(g, m);
    case Call(seat, pocket) => if Step(g, m) != g { assert RightBalls(Step(g, m)) == RightBalls(g); assert Step(g, m).called == {pocket}; }
    case Choose(seat, colour) => if Step(g, m) != g { NextShotIsReached(g.(groups := map[seat := colour, Other(seat) := OtherColour(colour)]), if g.foulBeforeChoice then Other(seat) else seat, g.foulBeforeChoice); }
    case Stopped(shot) => if g.stage == Moving { JudgeIsReached(g, shot); }
    case TimeOut => if Step(g, m) != g { NextShotIsReached(g, Other(g.shooter), true); }
    case Resign(seat) =>
    case Cancel =>
    case Rerack => if g.training && g.stage != Over { StartIsReached(g.nineBall, true, 0); }
  }
  lemma PlaceKeepsRight(g: Game, m: Move)
    requires Reached(g) && m.Place? && LegalMove(g, m)
    ensures Reached(Step(g, m))
  {
    if Step(g, m) != g && !g.training { assert Step(g, m).table == g.table; }
  }
  lemma JudgeIsReached(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s)
    ensures Reached(Judge(g, s).0)
  {
    var next, respot := Judge(g, s).0, Judge(g, s).1;
    if g.training { assert !EightIsRight(next); }
    else if next.stage == Aiming { var _, _ := NextIs(g, s); }
    else if next.stage == Choosing { BothPotted(g, s); }
  }
  lemma NextIs(g: Game, s: Shot) returns (after: Game, seat: int)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && Judge(g, s).0.stage == Aiming
    ensures Legal(after.(stage := Aiming, shooter := seat, ballInHand := Foul(g, s), foulBeforeChoice := false, called := {}))
    ensures seat == Judge(g, s).0.shooter
    ensures after == g.(table := Judge(g, s).0.table, isBreak := false, fouls := Judge(g, s).0.fouls, groups := Judge(g, s).0.groups)
    ensures Judge(g, s).0 == NextShot(after, seat, Foul(g, s)) && Reached(Judge(g, s).0)
  {
    var next, respot := Judge(g, s).0, Judge(g, s).1;
    seat := next.shooter;
    after := g.(table := next.table, isBreak := false, fouls := next.fouls, groups := next.groups);
    NextShotIsReached(after, seat, Foul(g, s));
  }
  lemma BothPotted(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.nineBall && Open(g) && s.potted * SOLIDS != {}
    ensures !EightIsRight(g)
  { var b :| b in s.potted * SOLIDS; assert b in g.table - {CUE, EIGHT}; assert b !in g.table * {CUE, EIGHT}; }

  // ==== T18. One shot at a time. ====
  lemma T18_Stages(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && Step(g, m).stage != g.stage
    ensures g.stage != Over
    ensures Step(g, m).stage == Moving ==> m.Strike? && g.stage == Aiming
    ensures Step(g, m).stage == Choosing ==> m.Stopped? && g.stage == Moving
    ensures Step(g, m).stage == Confirming ==> false
    ensures Step(g, m).stage == Aiming ==> (m.Ready? && g.stage == Confirming) || (m.Stopped? && g.stage == Moving) || ((m.Choose? || m.TimeOut?) && g.stage == Choosing) || (m.Rerack? && g.training)
  {}
  lemma T18_TakenOnlyInTime(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && Step(g, m) != g
    ensures m.Strike? || m.Place? || m.Call? ==> g.stage == Aiming
    ensures m.Choose? ==> g.stage == Choosing
    ensures m.Stopped? ==> g.stage == Moving
    ensures g.stage != Over
  {}
  // "Until then no command changes the balls, the turn or the score except ..."
  lemma T18_NothingWhileMoving(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && g.stage == Moving && !m.Stopped?
    ensures Step(g, m) != g ==> (m.Rerack? && g.training) || m.Resign? || m.Cancel?
    ensures m.Resign? || m.Cancel? ==> Step(g, m).table == g.table && Step(g, m).shooter == g.shooter && Step(g, m).groups == g.groups && Step(g, m).fouls == g.fouls
  {}
  // A shot is judged once: judging it ends the moving, and only another strike starts it again.
  lemma T18_JudgedOnce(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s)
    ensures Step(g, Stopped(s)).stage in {Aiming, Choosing, Over}
  {}

  // ==== T19. Only the shooter acts, and only legally. ====
  lemma T19_OnlyTheShooter(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && Step(g, m) != g
    ensures m.Strike? ==> m.seat == g.shooter && m.ball in g.table && (g.training || m.ball == CUE)
    ensures m.Place? ==> m.seat == g.shooter && (g.training || (m.ball == CUE && g.ballInHand))
    ensures m.Call? ==> m.seat == g.shooter && 0 <= m.pocket < POCKETS
    ensures m.Choose? ==> m.seat == g.shooter
  {}

  // ==== T20. A foul always passes the turn, with ball in hand, unless it ends the game. ====
  // Whose shot it is once the shooter has chosen, if they have to.
  ghost predicate PassesTo(g: Game, next: Game, seat: int, ballInHand: bool)
  {
    (next.stage == Aiming && next.shooter == seat && next.ballInHand == ballInHand) ||
    (next.stage == Choosing && next.shooter == g.shooter && next.foulBeforeChoice == ballInHand && ballInHand == (seat != g.shooter))
  }
  lemma T20_FoulPassesTheTurn(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && Foul(g, s)
    ensures var next := Step(g, Stopped(s)); next.stage == Over || PassesTo(g, next, Other(g.shooter), true)
  {}
  lemma T20_ChoosingAfterAFoul(g: Game, c: Colour)
    requires Reached(g) && g.stage == Choosing
    ensures var next := Step(g, Choose(g.shooter, c));
      next.stage == Aiming && next.ballInHand == g.foulBeforeChoice && next.shooter == (if g.foulBeforeChoice then Other(g.shooter) else g.shooter)
  {}
  // "Without a foul, the shooter goes on if and only if they potted a ball that counts".
  ghost predicate PottedOneThatCounts(g: Game, s: Shot) requires Legal(g)
  {
    if g.nineBall || Open(g) then s.potted != {} else exists b :: b in s.potted && b in BallsOf(g.groups[g.shooter])
  }
  lemma T20_GoesOn(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && !Foul(g, s)
    ensures Step(g, Stopped(s)).stage in {Aiming, Choosing, Over}
    ensures Step(g, Stopped(s)).stage == Aiming ==> !Step(g, Stopped(s)).ballInHand && (Step(g, Stopped(s)).shooter == g.shooter <==> PottedOneThatCounts(g, s))
    ensures Step(g, Stopped(s)).stage == Choosing ==> PottedOneThatCounts(g, s) && Step(g, Stopped(s)).shooter == g.shooter && !Step(g, Stopped(s)).foulBeforeChoice
  {
    if !g.nineBall && !Open(g) {
      var own := BallsOf(g.groups[g.shooter]);
      if PottedOneThatCounts(g, s) { var b :| b in s.potted && b in own; assert b in s.potted * own; }
      if s.potted * own != {} { var b :| b in s.potted * own; assert b in s.potted && b in own; }
    }
  }
  // "The start of a game and a time-out are the only other ways to get it, and it lasts one shot."
  lemma T20_BallInHandComesFrom(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && !g.training && !g.ballInHand && Step(g, m).ballInHand
    ensures (m.Stopped? && Foul(g, m.shot)) || (m.Choose? && g.foulBeforeChoice) || m.TimeOut?
  {}
  lemma T20_LastsOneShot(g: Game, seat: int, ball: int, isBreak: bool)
    requires Reached(g) && !g.training && Step(g, Strike(seat, ball, isBreak)) != g
    ensures !Step(g, Strike(seat, ball, isBreak)).ballInHand
  {}

  // ==== T21. Groups are fixed. ====
  lemma T21_OnlyAPotSetsThem(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && Step(g, m).groups != g.groups
    ensures Open(g) && !g.nineBall && !g.training
    ensures (m.Stopped? && (m.shot.potted * SOLIDS != {} || m.shot.potted * STRIPES != {})) || (m.Choose? && g.stage == Choosing)
  {}
  lemma T21_Opposite(g: Game)
    requires Reached(g) && !Open(g)
    ensures g.groups.Keys == {0, 1} && g.groups[0] == OtherColour(g.groups[1])
  {}
  lemma T21_BothKinds(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && !g.nineBall && Open(g) && EIGHT !in s.potted
    requires s.potted * SOLIDS != {} && s.potted * STRIPES != {}
    ensures Step(g, Stopped(s)).stage == Choosing && Step(g, Stopped(s)).shooter == g.shooter && Open(Step(g, Stopped(s)))
  {}
  lemma T21_OneKind(g: Game, s: Shot, c: Colour)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && !g.nineBall && Open(g) && EIGHT !in s.potted
    requires s.potted * BallsOf(c) != {} && s.potted * BallsOf(OtherColour(c)) == {}
    ensures var next := Step(g, Stopped(s));
      if g.isBreak || s.firstHit == {EIGHT} then Open(next) else next.groups == map[g.shooter := c, Other(g.shooter) := OtherColour(c)]
  {
    var next := Step(g, Stopped(s));
    assert next.stage == Aiming;
    var after, seat := NextIs(g, s);
  }
  lemma T21_ChosenIsGiven(g: Game, c: Colour)
    requires Reached(g) && g.stage == Choosing
    ensures Step(g, Choose(g.shooter, c)).groups == map[g.shooter := c, Other(g.shooter) := OtherColour(c)]
  {}

  // The groups after any shot.
  ghost predicate Gives(g: Game, s: Shot, c: Colour)
  {
    !g.nineBall && Open(g) && !g.isBreak && s.firstHit != {EIGHT} && EIGHT !in s.potted && s.potted * BallsOf(c) != {} && s.potted * BallsOf(OtherColour(c)) == {}
  }
  lemma T21_Groups(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training
    ensures Gives(g, s, Solids) ==> Judge(g, s).0.groups == map[g.shooter := Solids, Other(g.shooter) := Stripes]
    ensures Gives(g, s, Stripes) ==> Judge(g, s).0.groups == map[g.shooter := Stripes, Other(g.shooter) := Solids]
    ensures !Gives(g, s, Solids) && !Gives(g, s, Stripes) ==> Judge(g, s).0.groups == g.groups
  {}

  // ==== T22. 8-ball ends correctly. ====
  lemma T22_OnlyTheEightEndsIt(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && !g.nineBall && !g.training && g.stage != Over && Step(g, m).stage == Over
    ensures (m.Stopped? && EIGHT in m.shot.potted) || m.Resign? || m.Cancel?
  {}
  lemma T22_WhoWins(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && !g.nineBall && EIGHT in s.potted
    ensures Step(g, Stopped(s)).stage == Over
    ensures Step(g, Stopped(s)).winner == (if OnlyEightLeft(g) && s.firstHit == {EIGHT} && g.called == {s.eightPocket} && CUE !in s.potted then {g.shooter} else {Other(g.shooter)})
  { OnlyEight(g); }
  // "their group was already cleared (or only the 8 was left, groups or not)"
  ghost predicate OnlyEightLeft(g: Game) requires Legal(g)
  {
    if Open(g) then g.table <= {CUE, EIGHT} else forall b :: b in g.table && b in BallsOf(g.groups[g.shooter]) ==> false
  }
  lemma OnlyEight(g: Game)
    requires Legal(g) && !g.nineBall && EIGHT in g.table
    ensures RightBalls(g) == {EIGHT} <==> OnlyEightLeft(g)
  {
    if Open(g) {
      if g.table <= {CUE, EIGHT} { assert g.table == g.table * {CUE, EIGHT}; assert g.table * {EIGHT} == {EIGHT}; }
      else { assert EIGHT !in g.table - {CUE, EIGHT}; }
    } else {
      var own := BallsOf(g.groups[g.shooter]);
      if OnlyEightLeft(g) { assert g.table * own == {}; assert g.table * {EIGHT} == {EIGHT}; }
      else { var b :| b in g.table && b in own; assert b in g.table * own; assert EIGHT !in g.table * own; }
    }
  }
  lemma T22_Calling(g: Game, seat: int, pocket: int)
    requires Reached(g) && Step(g, Call(seat, pocket)) != g
    ensures g.stage == Aiming && seat == g.shooter && RightBalls(g) == {EIGHT} && 0 <= pocket < POCKETS
    ensures Step(g, Call(seat, pocket)) == g.(called := {pocket})
  {}
  // "the call holds for that one shot; without one it is the top middle pocket."
  lemma {:isolate_assertions} T22_TopMiddle(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && Step(g, m).stage == Aiming && EightIsRight(Step(g, m)) && StepIsLegal(g, m)
    ensures if g.stage != Aiming || m.TimeOut? then Step(g, m).called == {TOP_MIDDLE}
            else Step(g, m).called == g.called || (m.Call? && Step(g, m).called == {m.pocket})
  {
    match m
    case Stopped(s) => if g.stage == Moving { var after, seat := NextIs(g, s); }
    case Ready => if g.stage == Confirming { assert 1 in g.table; }
    case _ =>
  }
  ghost predicate StepIsLegal(g: Game, m: Move) requires Reached(g) && LegalMove(g, m) { Legal(Step(g, m)) }

  // ==== T23. 9-ball ends correctly. ====
  lemma T23_OnlyTheseEndIt(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && g.nineBall && !g.training && g.stage != Over && Step(g, m).stage == Over
    ensures (m.Stopped? && NINE in m.shot.potted && !Foul(g, m.shot)) || (m.Stopped? && Foul(g, m.shot) && g.fouls[g.shooter] == 2) || m.Resign? || m.Cancel?
  {}
  lemma T23_NineWins(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && g.nineBall && NINE in s.potted && !Foul(g, s)
    ensures Step(g, Stopped(s)).stage == Over && Step(g, Stopped(s)).winner == {g.shooter}
  {}
  lemma T23_ThirdFoulLoses(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && g.nineBall && Foul(g, s)
    ensures var next := Step(g, Stopped(s));
      if g.fouls[g.shooter] == 2 then next.stage == Over && next.winner == {Other(g.shooter)}
      else next.stage == Aiming && next.fouls == g.fouls[g.shooter := g.fouls[g.shooter] + 1]
  { if g.fouls[g.shooter] != 2 { var after, seat := NextIs(g, s); } }
  lemma T23_LegalShotClears(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && g.nineBall && !Foul(g, s)
    ensures Step(g, Stopped(s)).fouls == g.fouls[g.shooter := 0]
  { if NINE !in s.potted { var after, seat := NextIs(g, s); } }
  // The counts after any shot.
  lemma T23_Counts(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training
    ensures Judge(g, s).0.fouls == (if !g.nineBall then g.fouls else g.fouls[g.shooter := if Foul(g, s) then g.fouls[g.shooter] + 1 else 0])
  { if g.nineBall { if Foul(g, s) { T23_ThirdFoulLoses(g, s); } else { T23_LegalShotClears(g, s); } } }
  // Nothing but a shot changes the counts.
  lemma T23_CountsStand(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && !m.Stopped?
    ensures Step(g, m).fouls == g.fouls
  {}
  lemma T23_NineComesBack(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s) && !g.training && g.nineBall && NINE in s.potted && Foul(g, s) && g.fouls[g.shooter] != 2
    ensures NINE in Step(g, Stopped(s)).table && NINE in Judge(g, s).1
  { var after, seat := NextIs(g, s); }

  // ==== T14, the scoring part: which balls go back, and that no others move. ====
  lemma T14_OnlyTheseMove(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s)
    ensures Judge(g, s).0.table == g.table - s.potted + Judge(g, s).1 && Judge(g, s).1 <= {CUE, NINE}
  {}
  lemma T14_WhatGoesBack(g: Game, s: Shot)
    requires Reached(g) && g.stage == Moving && LegalShot(g, s)
    ensures CUE in Judge(g, s).1 <==> !g.training && Judge(g, s).0.stage != Over && Foul(g, s) && (CUE in s.potted || (g.isBreak && s.rackUntouched))
    ensures NINE in Judge(g, s).1 <==> !g.training && Judge(g, s).0.stage != Over && Foul(g, s) && g.nineBall && NINE in s.potted
  {}

  // ==== T24. One winner. ====
  lemma T24_OneWinner(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && g.stage != Over && Step(g, m).stage == Over
    ensures m.Cancel? || g.training ==> Step(g, m).winner == {}
    ensures !m.Cancel? && !g.training ==> Step(g, m).winner == {0} || Step(g, m).winner == {1}
    ensures m.Resign? && !g.training ==> Step(g, m).winner == {Other(m.seat)}
  {}
  lemma T24_Final(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && g.stage == Over
    ensures Step(g, m) == g
  {}

  // ==== T25, the scoring part. ====
  lemma T25_FreshStart(nineBall: bool, first: int)
    requires first in {0, 1}
    ensures var g := Start(nineBall, false, first);
      g.table == Rack(nineBall) && g.ballInHand && Open(g) && g.fouls == map[0 := 0, 1 := 0] && g.shooter == first && g.stage == Confirming
  {}

  // ==== T26. Fouls are exact. ====
  lemma T26_EightBall(g: Game, s: Shot)
    requires Reached(g) && LegalShot(g, s) && !g.nineBall
    ensures Foul(g, s) <==> s.firstHit == {} || (exists b :: b in s.firstHit && b !in RightBalls(g)) || CUE in s.potted
  {}
  lemma T26_NineBall(g: Game, s: Shot)
    requires Reached(g) && LegalShot(g, s) && g.nineBall
    ensures Foul(g, s) <==> s.firstHit == {} || (exists b :: b in s.firstHit && b !in RightBalls(g)) || CUE in s.potted || (!s.cushion && s.potted == {})
  {}
  lemma T26_RightBall(g: Game, b: int)
    requires Reached(g) && !g.nineBall && !g.training && g.stage != Over
    ensures b in RightBalls(g) <==> (b in g.table && b != CUE && (if OnlyEightLeft(g) then b == EIGHT else if Open(g) then b != EIGHT else b in BallsOf(g.groups[g.shooter])))
  { OnlyEight(g); }
  // In 9-ball there is always exactly one: the lowest.
  lemma T26_Lowest(g: Game) returns (low: int)
    requires Reached(g) && g.nineBall && !g.training && g.stage != Over
    ensures RightBalls(g) == {low} && low in g.table && low != CUE && forall b :: b in g.table && b != CUE ==> low <= b
  {
    low := 1;
    while low !in g.table
      invariant 1 <= low <= NINE && forall b :: b in g.table && b != CUE ==> low <= b
      decreases NINE - low
    { low := low + 1; }
  }

  // ==== T32. A move does exactly what it says; a refused one changes nothing. ====
  ghost predicate Accepted(g: Game, m: Move) requires Legal(g)
  {
    match m
    case Strike(seat, ball, _) => g.stage == Aiming && seat == g.shooter && ball in g.table && (g.training || ball == CUE)
    case Place(seat, ball) => g.stage == Aiming && seat == g.shooter && ball in Rack(g.nineBall) && (g.training || (ball == CUE && g.ballInHand))
    case Call(seat, pocket) => g.stage == Aiming && seat == g.shooter && EightIsRight(g) && 0 <= pocket < POCKETS
    case Choose(seat, _) => g.stage == Choosing && seat == g.shooter
    case _ => true
  }
  lemma T32_RefusedChangesNothing(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && !Accepted(g, m)
    ensures Step(g, m) == g
  {}
  lemma T32_NothingElseChanges(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && Accepted(g, m)
    ensures m.Strike? ==> Step(g, m) == g.(stage := Moving, ballInHand := g.training, isBreak := m.isBreak)
    ensures m.Place? ==> Step(g, m) == g.(table := g.table + {m.ball}) && (!g.training ==> Step(g, m) == g)
    ensures m.Call? ==> Step(g, m) == g.(called := {m.pocket})
    ensures m.Choose? ==> Step(g, m).table == g.table && Step(g, m).fouls == g.fouls && Step(g, m).stage == Aiming
  {}

  // ==== T33, the scoring part: what a time-out does. ====
  lemma T33_TimeOut(g: Game)
    requires Reached(g) && !g.training && g.stage in {Aiming, Choosing}
    ensures Step(g, TimeOut).stage == Aiming && Step(g, TimeOut).shooter == Other(g.shooter) && Step(g, TimeOut).ballInHand
    ensures Step(g, TimeOut).table == g.table && Step(g, TimeOut).groups == g.groups && Step(g, TimeOut).fouls == g.fouls
  {}

  // ==== T38. Training stays simple. ====
  lemma T38_Training(g: Game, m: Move)
    requires Reached(g) && LegalMove(g, m) && g.training
    ensures Step(g, m).training && Step(g, m).shooter == 0 && Open(Step(g, m)) && Step(g, m).fouls == map[0 := 0, 1 := 0] && Step(g, m).winner == {}
    ensures Step(g, m).stage != Choosing && Step(g, m).stage != Confirming
    ensures Step(g, m).stage == Over && g.stage != Over ==> m.Resign? || m.Cancel?
    ensures m.TimeOut? ==> Step(g, m) == g
    ensures m.Rerack? && g.stage != Over ==> Step(g, m) == Start(g.nineBall, true, 0)
    ensures m.Stopped? && g.stage == Moving ==> Step(g, m) == g.(stage := Aiming, table := g.table - m.shot.potted, isBreak := false)
  {}
}
