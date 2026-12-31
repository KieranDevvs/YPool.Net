include "Kernel.dfy"

// T25 and T39: how the balls stand as a game starts. NextShot.dfy proves that this is a legal table.
module TheRack {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened Racks
  import PoolRules
  import Table
  import WholeShot

  // The spots of today's game, in pixels: the cue ball's first. In 8-ball by ball (ball 6 is the 8, in the middle); in 9-ball the
  // diamond from its front, with its middle last.
  const EIGHT := [(154, 148), (393, 149), (412, 160), (412, 138), (431, 126), (431, 172), (431, 149), (450, 137), (450, 161), (450, 115), (450, 183), (469, 126), (469, 172), (469, 103), (469, 195), (469, 149)]
  const NINE := [(154, 148), (393, 149), (412, 160), (412, 138), (431, 126), (469, 149), (431, 172), (450, 137), (450, 161), (431, 149)]
  predicate At(v: Vec, spot: (int, int)) { v.X == spot.0 * 65536 && v.Y == spot.1 * 65536 }

  lemma T39_EightBallSpots(balls: Balls) ensures forall i :: 0 <= i < 16 ==> At(Racks.EightBall(balls, 0)[i].Place, EIGHT[i]) && WholeShot.Still(Racks.EightBall(balls, 0)[i]) && Table.IsInPlay(Racks.EightBall(balls, 0)[i])
  {
    var rack := Racks.EightBall(balls, 0);
    forall i | 0 <= i < 16 ensures At(rack[i].Place, EIGHT[i]) && WholeShot.Still(rack[i]) && Table.IsInPlay(rack[i]) { assert rack[i] == WholeShot.Resting(EightSpot(i)); EightIs(i); }
  }
  lemma EightIs(i: int32) requires 0 <= i < 16 ensures At(EightSpot(i), EIGHT[i]) {}

  // 9-ball: each ball lies on the spot its shuffle gives it, and as far right of it and below it as its own two draws say: under 0.1 px,
  // and the cue ball not at all.
  lemma T25_EachOnItsSpot(balls: Balls, spots: Numbers, right: Numbers, down: Numbers)
    requires IsOrder(spots) && AreOffSpot(right) && AreOffSpot(down)
    ensures var rack := Racks.NineBall(balls, spots, right, down, 0);
      (forall i :: 0 <= i < 10 ==> At(Vec(rack[i].Place.X - right[i], rack[i].Place.Y - down[i]), NINE[spots[i]]) && WholeShot.Still(rack[i]) && Table.IsInPlay(rack[i]))
      && (forall i :: 0 <= i < 10 ==> 0 <= right[i] < 6554 && 0 <= down[i] < 6554) && At(rack[0].Place, (154, 148))
      && forall i :: 10 <= i < 16 ==> !Table.IsInPlay(rack[i])
  {
    var rack := Racks.NineBall(balls, spots, right, down, 0);
    forall i | 0 <= i < 10 ensures At(Vec(rack[i].Place.X - right[i], rack[i].Place.Y - down[i]), NINE[spots[i]]) && WholeShot.Still(rack[i]) && Table.IsInPlay(rack[i]) { assert rack[i] == NineBallAt(i, spots, right, down); }
    assert rack[0] == NineBallAt(0, spots, right, down);
    forall i | 10 <= i < 16 ensures !Table.IsInPlay(rack[i]) { assert rack[i] == NineBallAt(i, spots, right, down); }
  }

  // The shuffle is even: each order with the 1 in front and the 9 in the middle comes of just one set of draws (ball i's is one of
  // 9 - i numbers, each as likely), so all 5,040 are as likely.
  const AsNumbered: Numbers := [0, 1, 2, 3, 4, 5, 6, 7, 8, 9]
  lemma T25_ShuffledEvenly(order: Numbers) returns (draws: Numbers)
    requires IsOrder(order)
    ensures IsOrder(AsNumbered) && AreDraws(draws) && Shuffled(AsNumbered, draws, 2) == order
    ensures forall others: Numbers :: AreDraws(others) && Shuffled(AsNumbered, others, 2) == order ==> forall i :: 2 <= i < 9 ==> others[i] == draws[i]
  {
    draws := DrawsFor(AsNumbered, order, 2);
    forall others: Numbers | AreDraws(others) && Shuffled(AsNumbered, others, 2) == order ensures forall i :: 2 <= i < 9 ==> others[i] == draws[i] { OnlyThose(AsNumbered, others, draws, 2); }
  }

  lemma KeepsFront(spots: Numbers, draws: Numbers, from: int32)
    requires IsOrder(spots) && AreDraws(draws) && 2 <= from <= 9
    ensures forall i :: 0 <= i < from || i == 9 ==> Shuffled(spots, draws, from)[i] == spots[i]
    decreases 9 - from
  { if from < 9 { KeepsFront(Swapped(spots, from, from + draws[from]), draws, from + 1); } }
  // The draw is told by the order it gives.
  lemma FirstDraw(spots: Numbers, draws: Numbers, from: int32)
    requires IsOrder(spots) && AreDraws(draws) && 2 <= from < 9
    ensures Shuffled(spots, draws, from)[from] == spots[from + draws[from]]
  { KeepsFront(Swapped(spots, from, from + draws[from]), draws, from + 1); }
  lemma OnlyThose(spots: Numbers, a: Numbers, b: Numbers, from: int32)
    requires IsOrder(spots) && AreDraws(a) && AreDraws(b) && 2 <= from <= 9 && Shuffled(spots, a, from) == Shuffled(spots, b, from)
    ensures forall i :: from <= i < 9 ==> a[i] == b[i]
    decreases 9 - from
  {
    if from < 9 {
      FirstDraw(spots, a, from); FirstDraw(spots, b, from);
      assert a[from] == b[from];
      OnlyThose(Swapped(spots, from, from + a[from]), a, b, from + 1);
    }
  }
  lemma DrawsFor(spots: Numbers, order: Numbers, from: int32) returns (draws: Numbers)
    requires IsOrder(spots) && IsOrder(order) && 2 <= from <= 9 && forall i :: 0 <= i < from ==> spots[i] == order[i]
    ensures AreDraws(draws) && Shuffled(spots, draws, from) == order
    decreases 9 - from
  {
    if from == 9 { draws := [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]; assert spots == order; return; }
    var at := WhereIs(spots, order[from]);
    assert at >= from && at != 9 by { if at < from { assert order[at] == order[from]; } if at == 9 { assert order[9] == order[from]; } }
    var later := DrawsFor(Swapped(spots, from, at), order, from + 1);
    draws := later[from := at - from];
    SameFrom(Swapped(spots, from, at), later, draws, from + 1);
  }
  lemma SameFrom(spots: Numbers, a: Numbers, b: Numbers, from: int32)
    requires IsOrder(spots) && AreDraws(a) && AreDraws(b) && 2 <= from <= 9 && forall i :: from <= i < 9 ==> a[i] == b[i]
    ensures Shuffled(spots, a, from) == Shuffled(spots, b, from)
    decreases 9 - from
  { if from < 9 { SameFrom(Swapped(spots, from, from + a[from]), a, b, from + 1); } }
  // Every spot is some ball's.
  lemma WhereIs(spots: Numbers, spot: int32) returns (ball: int32) requires IsOrder(spots) && 0 <= spot <= 9 ensures 0 <= ball < 10 && spots[ball] == spot
  {
    if ball: int32 :| 0 <= ball < 10 && spots[ball] == spot { return ball; }
    var all: set<int> := {0, 1, 2, 3, 4, 5, 6, 7, 8, 9}; var seen := Seen(spots, 10);
    CountSeen(spots, 10); assert |all| == 10;
    assert seen <= all - {spot};
    Fewer(seen, all - {spot});
    assert false;
  }
  function Seen(spots: Numbers, n: int): set<int> requires 0 <= n <= 10 { set i: int | 0 <= i < n :: spots[i] as int }
  lemma CountSeen(spots: Numbers, n: int) requires IsOrder(spots) && 0 <= n <= 10 ensures |Seen(spots, n)| == n
  { if n > 0 { CountSeen(spots, n - 1); assert Seen(spots, n) == Seen(spots, n - 1) + {spots[n - 1] as int}; assert spots[n - 1] as int !in Seen(spots, n - 1); } else { assert Seen(spots, 0) == {}; } }
  lemma Fewer(a: set<int>, b: set<int>) requires a <= b ensures |a| <= |b| { if a != {} { var x :| x in a; Fewer(a - {x}, b - {x}); } }
}
