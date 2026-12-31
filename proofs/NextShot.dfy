include "Placing.dfy"

// T14, legal in, legal out: the racks, and from the end of one shot to the start of the next.
module LegalRacks {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Cushions
  import Placing
  import Pockets
  import Racks
  import Table
  import TableArea
  import Vectors
  import WholeShot

  // A ball at rest inside the cushions, in whole pixels and a bit.
  lemma Stands(place: Vec) requires 46 * Unit <= place.X <= 500 * Unit && 46 * Unit <= place.Y <= 216 * Unit
    ensures Table.SaneBall(WholeShot.Resting(place)) && Table.IsInPlay(WholeShot.Resting(place)) && WholeShot.Still(WholeShot.Resting(place))
  { assert Placing.Searched(place); Placing.SearchedLies(place); }

  // Two places no nearer than two balls are wide.
  lemma Clear(a: Vec, b: Vec, far: int, high: int) requires Cushions.Placed(a) && Cushions.Placed(b) && 0 <= far && 0 <= high && Size(a.X - b.X) >= far && Size(a.Y - b.Y) >= high && far * far + high * high >= 20 * Unit * (20 * Unit)
    ensures !Placing.Overlap(a, b) && Table.Apart(a, b)
  {
    var x, y := a.X as int - b.X as int, a.Y as int - b.Y as int;
    SquareMono(far, Size(x)); SquareMono(high, Size(y));
    assert Size(x) * Size(x) == x * x && Size(y) * Size(y) == y * y;
    Placing.ClearIsApart(a, b);
  }

  // ---- 8-ball
  ghost predicate SpotsClear(i: int, j: int) requires 0 <= i < 16 && 0 <= j < 16
  { var x, y := Racks.EightX(i) as int - Racks.EightX(j) as int, Racks.EightY(i) as int - Racks.EightY(j) as int; x * x + y * y >= 400 }
  lemma EightSpotsClear(i: int, j: int) requires 0 <= i < j < 16 ensures SpotsClear(i, j) {}

  lemma EightBallIsLegal(balls: Balls)
    ensures var rack := Racks.EightBall(balls, 0); (Table.AllSane(rack) && Table.AllApart(rack) && WholeShot.AllStill(rack)
      && (forall i :: 0 <= i < 16 ==> Table.IsInPlay(rack[i])) && rack[0].Place == Placing.CueSpot() && rack[6].Place == Placing.NineSpot())
  {
    var rack := Racks.EightBall(balls, 0);
    forall i | 0 <= i < 16 ensures rack[i] == WholeShot.Resting(Racks.EightSpot(i)) && Table.SaneBall(rack[i]) && Table.IsInPlay(rack[i]) && WholeShot.Still(rack[i])
    { Stands(Racks.EightSpot(i)); }
    forall i, j | 0 <= i < j < 16 ensures Table.PairApart(rack[i], rack[j])
    { TwoOfEight(i, j); }
  }
  lemma TwoOfEight(i: int32, j: int32) requires 0 <= i < j < 16
    ensures Cushions.Placed(Racks.EightSpot(i)) && Cushions.Placed(Racks.EightSpot(j)) && Table.Apart(Racks.EightSpot(i), Racks.EightSpot(j))
  {
    var a, b := Racks.EightSpot(i), Racks.EightSpot(j);
    Stands(a); Stands(b);
    EightSpotsClear(i, j);
    var x, y := Racks.EightX(i) as int - Racks.EightX(j) as int, Racks.EightY(i) as int - Racks.EightY(j) as int;
    Scaled(x, y);
    assert a.X as int - b.X as int == x * Unit && a.Y as int - b.Y as int == y * Unit;
    Placing.ClearIsApart(a, b);
  }
  lemma Scaled(x: int, y: int) requires x * x + y * y >= 400 ensures x * Unit * (x * Unit) + y * Unit * (y * Unit) >= 20 * Unit * (20 * Unit)
  { assert x * Unit * (x * Unit) == Unit * Unit * (x * x) && y * Unit * (y * Unit) == Unit * Unit * (y * y); }

  // ---- 9-ball, however it is shuffled and however far each ball is off its spot
  lemma NineSpotsClear(i: int, j: int) requires 0 <= i < 10 && 0 <= j < 10 && i != j
    ensures var x, y := Size(Racks.NineX(i) as int - Racks.NineX(j) as int), Size(Racks.NineY(i) as int - Racks.NineY(j) as int); x >= 38 || y >= 22 || (x >= 19 && y >= 11)
  {}

  lemma NineBallIsLegal(balls: Balls, spots: Numbers, right: Numbers, down: Numbers)
    requires Racks.IsOrder(spots) && Racks.AreOffSpot(right) && Racks.AreOffSpot(down)
    ensures var rack := Racks.NineBall(balls, spots, right, down, 0); (Table.AllSane(rack) && Table.AllApart(rack) && WholeShot.AllStill(rack)
      && (forall i :: 0 <= i < 16 ==> (Table.IsInPlay(rack[i]) <==> i < 10)) && rack[0].Place == Placing.CueSpot()
      && Within(rack[9].Place.X - Placing.NineSpot().X, 6553) && Within(rack[9].Place.Y - Placing.NineSpot().Y, 6553))
  {
    var rack := Racks.NineBall(balls, spots, right, down, 0);
    forall i | 0 <= i < 16 ensures rack[i] == Racks.NineBallAt(i, spots, right, down) && Table.SaneBall(rack[i]) && WholeShot.Still(rack[i]) && (Table.IsInPlay(rack[i]) <==> i < 10)
    { if i < 10 { Stands(rack[i].Place); } }
    forall i, j | 0 <= i < j < 16 ensures Table.PairApart(rack[i], rack[j])
    {
      if j < 10 {
        var a, b := rack[i].Place, rack[j].Place;
        NineSpotsClear(spots[i], spots[j]);
        var x, y := Size(Racks.NineX(spots[i]) as int - Racks.NineX(spots[j]) as int), Size(Racks.NineY(spots[i]) as int - Racks.NineY(spots[j]) as int);
        assert Size(a.X - b.X) >= x * Unit - 6553 && Size(a.Y - b.Y) >= y * Unit - 6553;
        if x >= 38 { Clear(a, b, 38 * Unit - 6553, 0); } else if y >= 22 { Clear(a, b, 0, 22 * Unit - 6553); } else { Clear(a, b, 19 * Unit - 6553, 11 * Unit - 6553); }
      }
    }
  }

  // ---- The shuffle is even: each of its 5,040 ways to draw gives an order of its own, and every order there is comes up.
  lemma Settled(spots: Numbers, draws: Numbers, from: int32, i: int) requires Racks.IsOrder(spots) && Racks.AreDraws(draws) && 2 <= from <= 9 && 0 <= i < from
    ensures Racks.Shuffled(spots, draws, from)[i] == spots[i]
    decreases 9 - from
  { if from < 9 { Settled(Racks.Swapped(spots, from, from + draws[from]), draws, from + 1, i); } }

  lemma EachDrawItsOwnOrder(spots: Numbers, draws: Numbers, others: Numbers, from: int32)
    requires Racks.IsOrder(spots) && Racks.AreDraws(draws) && Racks.AreDraws(others) && 2 <= from <= 9 && Racks.Shuffled(spots, draws, from) == Racks.Shuffled(spots, others, from)
    ensures forall i :: from <= i < 9 ==> draws[i] == others[i]
    decreases 9 - from
  {
    if from < 9 {
      var a, b := Racks.Swapped(spots, from, from + draws[from]), Racks.Swapped(spots, from, from + others[from]);
      Settled(a, draws, from + 1, from); Settled(b, others, from + 1, from);
      assert spots[from + draws[from]] == spots[from + others[from]];
      assert draws[from] == others[from];
      EachDrawItsOwnOrder(a, draws, others, from + 1);
    }
  }

  // What to draw for an order.
  ghost predicate SameSoFar(a: Numbers, b: Numbers, from: int) requires 0 <= from <= 10 { forall i :: 0 <= i < from ==> a[i] == b[i] }
  lemma EveryOrderComesUp(spots: Numbers, order: Numbers, from: int32) returns (draws: Numbers)
    requires Racks.IsOrder(spots) && Racks.IsOrder(order) && 2 <= from <= 9 && SameSoFar(spots, order, from)
    ensures Racks.AreDraws(draws) && Racks.Shuffled(spots, draws, from) == order
    decreases 9 - from
  {
    if from == 9 {
      draws := [0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
      assert forall i :: 0 <= i < 10 ==> spots[i] == order[i];
      assert spots == order;
    } else {
      var at := Find(spots, order, from);
      var next := Racks.Swapped(spots, from, at);
      var rest := EveryOrderComesUp(next, order, from + 1);
      draws := rest[from as int := at - from];
      SameRest(next, rest, draws, from + 1);
    }
  }
  lemma SameRest(spots: Numbers, a: Numbers, b: Numbers, from: int32) requires Racks.IsOrder(spots) && Racks.AreDraws(a) && Racks.AreDraws(b) && 2 <= from <= 9 && (forall i :: from <= i < 9 ==> a[i] == b[i])
    ensures Racks.Shuffled(spots, a, from) == Racks.Shuffled(spots, b, from)
    decreases 9 - from
  { if from < 9 { SameRest(Racks.Swapped(spots, from, from + a[from]), a, b, from + 1); } }
  // The ball the order has next is somewhere in what is left: ten different numbers under ten are all of them.
  lemma Find(spots: Numbers, order: Numbers, from: int32) returns (at: int32) requires Racks.IsOrder(spots) && Racks.IsOrder(order) && 2 <= from < 9 && SameSoFar(spots, order, from) ensures from <= at <= 8 && spots[at] == order[from]
  {
    AllThere(spots, order[from]);
    var i :| 0 <= i < 10 && spots[i] == order[from];
    assert i >= from by { if i < from { assert order[i] == order[from]; } }
    assert i != 9 by { if i == 9 { assert order[9] == 9 && order[from] == 9; } }
    at := i;
  }
  lemma AllThere(spots: Numbers, value: int) requires Racks.IsOrder(spots) && 0 <= value < 10 ensures exists i :: 0 <= i < 10 && spots[i] == value
  {
    if forall i :: 0 <= i < 10 ==> spots[i] != value {
      Distinct(spots, 10);
      var room: set<int> := {0, 1, 2, 3, 4, 5, 6, 7, 8, 9} - {value};
      assert |room| == 9;
      forall v | v in Values(spots, 10) ensures v in room { }
      Smaller(Values(spots, 10), room);
      assert false;
    }
  }
  ghost function Values(spots: Numbers, count: nat): set<int> requires count <= 10 { set i | 0 <= i < count :: spots[i] as int }
  lemma Distinct(spots: Numbers, count: nat) requires Racks.IsOrder(spots) && count <= 10 ensures |Values(spots, count)| == count
  { if count > 0 { Distinct(spots, count - 1); assert Values(spots, count) == Values(spots, count - 1) + {spots[count - 1] as int}; assert spots[count - 1] as int !in Values(spots, count - 1); } }
  lemma Smaller(a: set<int>, b: set<int>) requires a <= b ensures |a| <= |b| { if a != {} { var x :| x in a; Smaller(a - {x}, b - {x}); } }
}

// Between two shots: the balls the rules send back find a place, and no other ball is touched.
module BackOnTheTable {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import BallSet
  import BetweenShots
  import Placing
  import PoolRules
  import AlwaysRoom
  import Table
  import WholeShot

  // There is always room for both, so PutBack can always be called.
  lemma BothHaveRoom(balls: Balls, back: bv32) requires BetweenShots.Legal(balls)
    ensures Placing.HasRoom(balls, 9, Placing.NineSpot(), Placing.MostPlaces)
    ensures Placing.HasRoom(BetweenShots.NineBack(balls, back), 0, Placing.CueSpot(), Placing.MostPlaces)
  {
    AlwaysRoom.RespotIsLegal(balls, 9, Placing.NineSpot());
    AlwaysRoom.RespotIsLegal(BetweenShots.NineBack(balls, back), 0, Placing.CueSpot());
  }

  // THE THEOREM (T14): from a legal table at rest to a legal table at rest; just the balls sent back have moved, and they lie
  // on the table, on their spots if those are free.
  lemma PutBackIsLegal(balls: Balls, back: bv32) requires BetweenShots.Legal(balls) && WholeShot.AllStill(balls)
    ensures Placing.HasRoom(balls, 9, Placing.NineSpot(), Placing.MostPlaces) && Placing.HasRoom(BetweenShots.NineBack(balls, back), 0, Placing.CueSpot(), Placing.MostPlaces)
    ensures var after := BetweenShots.PutBack(balls, back); (BetweenShots.Legal(after) && WholeShot.AllStill(after)
      && (forall i :: 0 <= i < 16 && !((i == 0 || i == 9) && BallSet.Has(back, i as int32)) ==> after[i] == balls[i])
      && (BallSet.Has(back, 9) ==> Table.IsInPlay(after[9]) && (Placing.IsFree(balls, 9, Placing.NineSpot(), Placing.Width + 1) ==> after[9].Place == Placing.NineSpot()))
      && (BallSet.Has(back, 0) ==> Table.IsInPlay(after[0]) && (Placing.IsFree(BetweenShots.NineBack(balls, back), 0, Placing.CueSpot(), Placing.Width + 1) ==> after[0].Place == Placing.CueSpot())))
  {
    BothHaveRoom(balls, back);
    var middle := BetweenShots.NineBack(balls, back);
    var after := BetweenShots.PutBack(balls, back);
    if BallSet.Has(back, 9) {
      AlwaysRoom.RespotIsLegal(balls, 9, Placing.NineSpot());
      if Placing.IsFree(balls, 9, Placing.NineSpot(), Placing.Width + 1) { AlwaysRoom.OnItsSpot(balls, 9, Placing.NineSpot()); }
    }
    if BallSet.Has(back, 0) {
      AlwaysRoom.RespotIsLegal(middle, 0, Placing.CueSpot());
      if Placing.IsFree(middle, 0, Placing.CueSpot(), Placing.Width + 1) { AlwaysRoom.OnItsSpot(middle, 0, Placing.CueSpot()); }
    }
    forall i | 0 <= i < 16 ensures WholeShot.Still(after[i]) { if i != 0 && i != 9 { assert after[i] == balls[i]; } }
  }

  // After a break that left the rack as it was, the way is clear: the cue ball goes right on its spot.
  lemma AfterAnEmptyBreak(balls: Balls) requires BetweenShots.Legal(balls) && (forall i :: 1 <= i < 16 && Table.IsInPlay(balls[i]) ==> balls[i].Place.X >= 393 * Unit)
    ensures Placing.IsFree(balls, 0, Placing.CueSpot(), Placing.Width + 1)
  { }
}
