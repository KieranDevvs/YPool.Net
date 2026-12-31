// The rules of the game, written from docs/physics-verification-plan.md (T18 to T28, T32 and T38), not from the code.
// Scoring.dfy proves that the game's own code does exactly this; the theorems at the end are the plan's rules one by one.
module TheRules {
  datatype Colour = Solids | Stripes
  datatype Stage = Over | Confirming | Aiming | Moving | Choosing

  const CUE := 0
  const EIGHT := 6   // the 8's index: the game numbers its balls by where they are racked
  const NINE := 9
  const SOLIDS: set<int> := {1, 3, 5, 7, 8, 11, 13}
  const STRIPES: set<int> := {2, 4, 9, 10, 12, 14, 15}
  const TOP_MIDDLE := 1
  const POCKETS := 6

  // Seats are 0 and 1.
  datatype Game = Game(
    nineBall: bool,
    training: bool,
    stage: Stage,
    shooter: int,
    groups: map<int, Colour>, // each seat's; empty on an open table
    ballInHand: bool,
    called: set<int>,         // the called pocket, if there is one to call
    fouls: map<int, int>,     // each seat's in a row, in 9-ball
    table: set<int>,          // the balls not potted
    isBreak: bool,            // the shot being played is a break
    foulBeforeChoice: bool,
    winner: set<int>)

  datatype Shot = Shot(firstHit: set<int>, cushion: bool, potted: set<int>, eightPocket: int, rackUntouched: bool)

  function Other(seat: int): int { 1 - seat }
  function OtherColour(c: Colour): Colour { if c == Solids then Stripes else Solids }
  function BallsOf(c: Colour): set<int> { if c == Solids then SOLIDS else STRIPES }
  function Rack(nineBall: bool): set<int>
  {
    if nineBall then {0, 1, 2, 3, 4, 5, 6, 7, 8, 9} else {0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15}
  }
  predicate Open(g: Game) { g.groups == map[] }

  // T26: "The right ball is any but the 8 on an open table, then one of your group, then the 8 once they are gone (or
  // once only the 8 is left, groups or not); in 9-ball, the lowest."
  function RightBalls(g: Game): set<int>
    requires Legal(g)
  {
    if g.nineBall then set b | b in g.table && b != CUE && (forall c | c in g.table && c != CUE :: b <= c)
    else if Open(g) && g.table != g.table * {CUE, EIGHT} then g.table - {CUE, EIGHT}
    else if !Open(g) && g.table * BallsOf(g.groups[g.shooter]) != {} then g.table * BallsOf(g.groups[g.shooter])
    else g.table * {EIGHT}
  }

  // T26: "8-ball: no ball hit, the wrong ball hit first, or the cue ball potted. 9-ball: those, or no cushion hit and
  // nothing potted."
  predicate Foul(g: Game, s: Shot)
    requires Legal(g)
  {
    s.firstHit == {} || !(s.firstHit <= RightBalls(g)) || CUE in s.potted || (g.nineBall && !s.cushion && s.potted == {})
  }

  // T22: "A pocket is called only while aiming, and only when the 8 is the right ball."
  predicate EightIsRight(g: Game) requires Legal(g) { !g.training && !g.nineBall && RightBalls(g) == {EIGHT} }

  // ---- What each move makes of the game. A move that isn't allowed changes nothing (T32). ----

  // T25: "with ball in hand, no groups and no fouls carried over". T38: training starts when they press start.
  function Start(nineBall: bool, training: bool, first: int): Game
  {
    Game(nineBall, training, if training then Aiming else Confirming, if training then 0 else first, map[], true, {},
         map[0 := 0, 1 := 0], Rack(nineBall), false, false, {})
  }

  function NextShot(g: Game, seat: int, ballInHand: bool): Game
    requires Legal(g.(stage := Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {}))
  {
    var next := g.(stage := Aiming, shooter := seat, ballInHand := ballInHand, foulBeforeChoice := false, called := {});
    // T22: "the call holds for that one shot; without one it is the top middle pocket."
    if EightIsRight(next) then next.(called := {TOP_MIDDLE}) else next
  }

  function Ended(g: Game, winner: set<int>): Game
  {
    g.(stage := Over, winner := winner, ballInHand := false, called := {}, foulBeforeChoice := false)
  }

  datatype Move =
    | Ready                                   // both tables have confirmed the start (T35)
    | Strike(seat: int, ball: int, isBreak: bool)
    | Place(seat: int, ball: int)
    | Call(seat: int, pocket: int)
    | Choose(seat: int, colour: Colour)
    | Stopped(shot: Shot)                     // every ball is still: the shot is judged
    | TimeOut
    | Resign(seat: int)                       // or is forfeited
    | Cancel                                  // by whoever T34 allows
    | Rerack

  function Step(g: Game, m: Move): Game
    requires Legal(g) && LegalMove(g, m)
  {
    match m
    case Ready => if g.stage == Confirming then g.(stage := Aiming) else g
    // T19: "The ball struck is the cue ball (in training, any ball still on the table)"
    case Strike(seat, ball, isBreak) =>
      if g.stage == Aiming && seat == g.shooter && ball in g.table && (g.training || ball == CUE)
      then g.(stage := Moving, ballInHand := g.training, isBreak := isBreak) else g
    // T19: "only the cue ball is placed, only with ball in hand"; T38: "move any ball"
    case Place(seat, ball) =>
      if g.stage == Aiming && seat == g.shooter && ball in Rack(g.nineBall) && (g.training || (ball == CUE && g.ballInHand))
      then g.(table := g.table + {ball}) else g
    // T19: "A called pocket is one of the six"
    case Call(seat, pocket) =>
      if g.stage == Aiming && seat == g.shooter && EightIsRight(g) && 0 <= pocket < POCKETS
      then g.(called := {pocket}) else g
    // T20: a foul passes the turn, once the shooter has chosen (T21).
    case Choose(seat, colour) =>
      if g.stage == Choosing && seat == g.shooter
      then NextShot(g.(groups := map[seat := colour, Other(seat) := OtherColour(colour)]), if g.foulBeforeChoice then Other(seat) else seat, g.foulBeforeChoice)
      else g
    case Stopped(shot) => if g.stage == Moving then Judge(g, shot).0 else g
    // T33: "the turn passes, with ball in hand, exactly when that runs out"; T38: no clock in training
    case TimeOut => if !g.training && (g.stage == Aiming || g.stage == Choosing) then NextShot(g, Other(g.shooter), true) else g
    // T24: "Whoever resigns or is forfeited loses; a cancelled game has no winner." T38: training has no winner.
    case Resign(seat) => if g.stage == Over then g else Ended(g, if g.training then {} else {Other(seat)})
    case Cancel => if g.stage == Over then g else Ended(g, {})
    // T38: "re-rack at any time"
    case Rerack => if g.training && g.stage != Over then Start(g.nineBall, true, 0) else g
  }

  // The game after a shot, and the balls that go back to their spots.
  function Judge(g: Game, s: Shot): (Game, set<int>)
    requires Legal(g) && g.stage == Moving && LegalShot(g, s)
  {
    var me, you := g.shooter, Other(g.shooter);
    var foul := Foul(g, s);
    var left := g.(table := g.table - s.potted, isBreak := false);
    if g.training then
      (left.(stage := Aiming), {})
    // T22: "The shooter wins if and only if their group was already cleared (or only the 8 was left, groups or not),
    // the 8 was hit first, it went in the called pocket, and the cue ball stayed up; any other way of potting it loses."
    else if !g.nineBall && EIGHT in s.potted then
      (Ended(left, if RightBalls(g) == {EIGHT} && s.firstHit == {EIGHT} && {s.eightPocket} == g.called && CUE !in s.potted then {me} else {you}), {})
    // T23: "potting the 9 without a foul wins ... their next legal shot clears their count"
    else if g.nineBall && !foul && NINE in s.potted then
      (Ended(left.(fouls := g.fouls[me := 0]), {me}), {})
    // T23: "a player's third foul in a row loses"
    else if g.nineBall && foul && g.fouls[me] == 2 then
      (Ended(left.(fouls := g.fouls[me := 3]), {you}), {})
    else
      // T14: "After a foul that doesn't end the game, the cue ball goes back to its spot if it was potted, or if a break
      // left every other ball where it was racked". T23: "A 9 potted on a foul goes back on the table".
      var respot := (if foul && (CUE in s.potted || (g.isBreak && s.rackUntouched)) then {CUE} else {})
                  + (if foul && g.nineBall && NINE in s.potted then {NINE} else {});
      var after := left.(table := left.table + respot, fouls := if g.nineBall then g.fouls[me := if foul then g.fouls[me] + 1 else 0] else g.fouls);
      var solids, stripes := s.potted * SOLIDS != {}, s.potted * STRIPES != {};
      // T21: "Both kinds potted: the shooter chooses, even on the break."
      if !g.nineBall && Open(g) && solids && stripes then
        (after.(stage := Choosing, foulBeforeChoice := foul), respot)
      else
        // T21: "One kind: the shooter gets it, except on the break or after hitting the 8 first, which leave the table open."
        var groups := if !g.nineBall && Open(g) && (solids || stripes) && !g.isBreak && s.firstHit != {EIGHT}
                      then (var c := if solids then Solids else Stripes; map[me := c, you := OtherColour(c)]) else g.groups;
        // T20: "Without a foul, the shooter goes on if and only if they potted a ball that counts: one of their group, or
        // any ball on an open table or in 9-ball."
        var counts := if g.nineBall || Open(g) then s.potted != {} else s.potted * BallsOf(g.groups[me]) != {};
        (NextShot(after.(groups := groups), if !foul && counts then me else you, foul), respot)
  }

  // ---- Which games there can be, and what a shot can be. ----

  ghost predicate Seats<T>(m: map<int, T>) { m.Keys == {0, 1} }

  ghost predicate Legal(g: Game)
  {
    && g.shooter in {0, 1} && g.table <= Rack(g.nineBall)
    && (Open(g) || (Seats(g.groups) && g.groups[0] == OtherColour(g.groups[1])))
    && Seats(g.fouls) && (forall seat :: seat in {0, 1} ==> 0 <= g.fouls[seat] <= (if g.stage == Over then 3 else 2))
    && g.winner <= {0, 1} && (g.stage != Over ==> g.winner == {})
    && (g.nineBall || g.training ==> Open(g))
    && (!g.nineBall || g.training ==> g.fouls[0] == g.fouls[1] == 0)
    && (g.training ==> g.shooter == 0 && g.stage != Confirming && g.stage != Choosing && g.winner == {})
    && (g.stage == Choosing ==> !g.nineBall && Open(g))
    && (g.stage != Over && !g.training ==> CUE in g.table && (if g.nineBall then NINE else EIGHT) in g.table)
  }

  // What T15's true reports can say: a ball hit is on the table and isn't the one struck; no ball drops untouched.
  ghost predicate LegalShot(g: Game, s: Shot)
  {
    && s.potted <= g.table && s.firstHit <= g.table && |s.firstHit| <= 1
    && (!g.training ==> CUE !in s.firstHit)
    && (s.firstHit == {} && !g.training ==> s.potted <= {CUE})
    && (EIGHT in s.potted ==> 0 <= s.eightPocket < POCKETS)
    && (s.rackUntouched ==> s.potted <= {CUE})
  }

  ghost predicate LegalMove(g: Game, m: Move)
  {
    match m
    case Stopped(shot) => LegalShot(g, shot)
    case Resign(seat) => seat in {0, 1}
    case _ => true
  }
}
