include "Kernel.dfy"

// Putting balls on the table: a ball that goes back on its spot always finds a free place (T14).

module AlwaysRoom {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Table
  import Placing
  import WholeShot

  const Row := 5 * Unit
  const Sixteen := 16

  // Straight down a column.
  lemma DownFrom(balls: Balls, number: int32, x: int32, row: nat, rows: nat, steps: nat)
    requires Table.AllSane(balls) && 46 * Unit <= x < 501 * Unit && row + rows <= 34 && rows < steps
    requires Placing.IsFree(balls, number, At(x, row + rows), Placing.Width + 1)
    ensures Placing.HasRoom(balls, number, At(x, row), steps)
    decreases rows
  {
    if rows > 0 { assert Placing.NextPlace(At(x, row)) == At(x, row + 1); DownFrom(balls, number, x, row + 1, rows - 1, steps - 1); }
  }

  // A place in the search: how far down its column, in rows.
  function At(x: int32, row: nat): (result: Vec)
    requires 46 * Unit <= x < 501 * Unit && row <= 34
    ensures Placing.Searched(result)
  { Vec(x, 46 * Unit + Row * row) }

  function Left(x: int32): (result: int32)
    requires 46 * Unit <= x < 501 * Unit
    ensures 46 * Unit <= result < 501 * Unit
  { if x - Row >= 46 * Unit then x - Row else x - Row + 455 * Unit }

  // Down the rest of a column and to the top of the next.
  lemma ToNext(balls: Balls, number: int32, x: int32, row: nat, steps: nat)
    requires Table.AllSane(balls) && 46 * Unit <= x < 501 * Unit && row <= 34 && steps >= 35 - row
    requires Placing.HasRoom(balls, number, At(Left(x), 0), steps - (35 - row))
    ensures Placing.HasRoom(balls, number, At(x, row), steps)
    decreases 35 - row
  {
    if row == 34 { assert Placing.NextPlace(At(x, row)) == At(Left(x), 0); }
    else { assert Placing.NextPlace(At(x, row)) == At(x, row + 1); ToNext(balls, number, x, row + 1, steps - 1); }
  }

  function Lefts(x: int32, columns: nat): (result: int32)
    requires 46 * Unit <= x < 501 * Unit
    ensures 46 * Unit <= result < 501 * Unit
    ensures columns <= 91 ==> result == if x - Row * columns >= 46 * Unit then x - Row * columns else x - Row * columns + 455 * Unit
  { if columns == 0 then x else var before := Lefts(x, columns - 1); Left(before) }

  lemma OneLeft(x: int32, columns: nat)
    requires 46 * Unit <= x < 501 * Unit && 0 < columns <= 91
    ensures Lefts(Left(x), columns - 1) == Lefts(x, columns)
  {
    if columns > 1 { OneLeft(x, columns - 1); }
  }

  lemma ColumnsOn(balls: Balls, number: int32, x: int32, columns: nat, row: nat, steps: nat)
    requires Table.AllSane(balls) && 46 * Unit <= x < 501 * Unit && row <= 34 && columns <= 91 && steps > 35 * columns + row
    requires Placing.IsFree(balls, number, At(Lefts(x, columns), row), Placing.Width + 1)
    ensures Placing.HasRoom(balls, number, At(x, 0), steps)
    decreases columns
  {
    if columns == 0 { DownFrom(balls, number, x, 0, row, steps); }
    else { OneLeft(x, columns); ColumnsOn(balls, number, Left(x), columns - 1, row, steps - 35); ToNext(balls, number, x, 0, steps); }
  }

  // Sixteen places 45 px apart that the search comes to: more than there are other balls, and no ball is near two of them.
  function Place(x: int32, i: nat): (result: Vec)
    requires 46 * Unit <= x < 501 * Unit && i < Sixteen
    ensures Placing.Searched(result)
  { At(Lefts(x, 9 * (i / 4)), 9 * (i % 4)) }

  lemma WellApart(x: int32, i: nat, j: nat)
    requires 46 * Unit <= x < 501 * Unit && i < j < Sixteen
    ensures Size(Place(x, i).X - Place(x, j).X) >= 45 * Unit || Size(Place(x, i).Y - Place(x, j).Y) >= 45 * Unit
  {
    var a, b, c, d := i / 4, j / 4, i % 4, j % 4;
    assert i == 4 * a + c && j == 4 * b + d;
    if a == b { assert c < d; } else { assert a < b <= 3; }
  }

  // The ball that is in the way of a place.
  ghost function InTheWay(balls: Balls, number: int32, place: Vec): (ball: nat)
    requires Table.AllSane(balls) && Placing.Searched(place) && !Placing.IsFree(balls, number, place, Placing.Width + 1)
    ensures ball < Table.Count && ball != number as int && Placing.Near(balls[ball], place, Placing.Width + 1)
  {
    var ball: int :| 0 <= ball < Table.Count && ball != number as int && Placing.Near(balls[ball], place, Placing.Width + 1); ball
  }

  lemma OneOfThemIsFree(balls: Balls, number: int32, x: int32)
    requires Table.AllSane(balls) && 0 <= number < Table.Count && 46 * Unit <= x < 501 * Unit
    ensures exists i: nat :: i < Sixteen && Placing.IsFree(balls, number, Place(x, i), Placing.Width + 1)
  {
    if forall i: nat :: i < Sixteen ==> !Placing.IsFree(balls, number, Place(x, i), Placing.Width + 1) {
      var ways := seq(Sixteen, (i: nat) requires i < Sixteen => InTheWay(balls, number, Place(x, i)));
      forall i, j | 0 <= i < j < Sixteen ensures ways[i] != ways[j] {
        WellApart(x, i, j);
        var a, b := Place(x, i), Place(x, j);
        assert Placing.Near(balls[ways[i]], a, Placing.Width + 1) && Placing.Near(balls[ways[j]], b, Placing.Width + 1);
        assert Table.SaneBall(balls[ways[i]]);
      }
      TooMany(ways, number as int);
    }
  }

  // Sixteen different numbers below sixteen leave none out.
  lemma TooMany(ways: seq<nat>, left: nat)
    requires |ways| == Sixteen && left < Sixteen && (forall i :: 0 <= i < Sixteen ==> ways[i] < Sixteen && ways[i] != left)
    requires forall i, j :: 0 <= i < j < Sixteen ==> ways[i] != ways[j]
    ensures false
  {
    var used := set i: nat | i < Sixteen :: ways[i];
    AllDifferent(ways, Sixteen);
    assert used == set i: nat | i < |ways| :: ways[i];
    var others := Below(Sixteen) - {left};
    Numbers(Sixteen);
    assert used <= others;
    Fewer(used, others);
  }

  lemma AllDifferent(ways: seq<nat>, count: nat)
    requires count <= |ways| && (forall i, j :: 0 <= i < j < |ways| ==> ways[i] != ways[j])
    ensures |set i: nat | i < count :: ways[i]| == count
  {
    if count > 0 {
      AllDifferent(ways, count - 1);
      var before := set i: nat | i < count - 1 :: ways[i];
      assert (set i: nat | i < count :: ways[i]) == before + {ways[count - 1]};
      assert ways[count - 1] !in before;
    }
  }

  ghost function Below(count: nat): set<nat> { if count == 0 then {} else Below(count - 1) + {count - 1} }

  lemma Numbers(count: nat) ensures |Below(count)| == count && (forall n: nat :: n in Below(count) <==> n < count)
  {
    if count > 0 { Numbers(count - 1); }
  }

  lemma Fewer(a: set<nat>, b: set<nat>) requires a <= b ensures |a| <= |b|
  {
    if a != {} { var one :| one in a; Fewer(a - {one}, b - {one}); }
  }

  // The theorem: from either spot, the search finds a free place before it gives up.
  lemma SpotHasRoom(balls: Balls, number: int32, spot: Vec)
    requires Table.AllSane(balls) && 0 <= number < Table.Count
    requires spot == Placing.CueSpot() || spot == Placing.NineSpot()
    ensures Placing.HasRoom(balls, number, spot, Placing.MostPlaces)
  {
    var next := Left(spot.X);
    OneOfThemIsFree(balls, number, next);
    var i: nat :| i < Sixteen && Placing.IsFree(balls, number, Place(next, i), Placing.Width + 1);
    ColumnsOn(balls, number, next, 9 * (i / 4), 9 * (i % 4), Placing.MostPlaces - 14);
    DownSpot(balls, number, spot, 0);
  }

  // The first column starts at the spot itself: fourteen places, then the next column's top.
  lemma DownSpot(balls: Balls, number: int32, spot: Vec, gone: nat)
    requires Table.AllSane(balls) && 46 * Unit <= spot.X < 501 * Unit && (spot.Y == 148 * Unit || spot.Y == 149 * Unit) && gone < 14
    requires Placing.HasRoom(balls, number, At(Left(spot.X), 0), Placing.MostPlaces - 14)
    ensures Placing.HasRoom(balls, number, Vec(spot.X, spot.Y + Row * gone), Placing.MostPlaces - gone)
    decreases 14 - gone
  {
    var here: Vec := Vec(spot.X, spot.Y + Row * gone);
    if gone == 13 { assert Placing.NextPlace(here) == At(Left(spot.X), 0); }
    else { assert Placing.NextPlace(here) == Vec(spot.X, spot.Y + Row * (gone + 1)); DownSpot(balls, number, spot, gone + 1); }
  }

  // So a ball back from a pocket is on the table, at rest, touches nothing, and nothing else has changed.
  lemma RespotIsLegal(balls: Balls, number: int32, spot: Vec)
    requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= number < Table.Count
    requires spot == Placing.CueSpot() || spot == Placing.NineSpot()
    ensures Placing.HasRoom(balls, number, spot, Placing.MostPlaces)
    ensures var after := Placing.Respot(balls, number, spot);
      Table.AllSane(after) && Table.AllApart(after) && Table.IsInPlay(after[number]) && WholeShot.Still(after[number])
      && (forall i :: 0 <= i < Table.Count && i != number as int ==> after[i] == balls[i] && !Placing.Touching(balls[i], after[number].Place))
  {
    SpotHasRoom(balls, number, spot);
  }

  lemma AtOnce(balls: Balls, number: int32, spot: Vec, tried: int32)
    requires Table.AllSane(balls) && Placing.Searched(spot) && 0 <= tried < Placing.MostPlaces && Placing.IsFree(balls, number, spot, Placing.Width + 1)
    ensures Placing.FreePlace_Loop1(balls, number, spot, spot, tried) == spot
  {
    assert Placing.Width + 1 == 1310721 && Placing.MostPlaces == 1024;
    var free := Placing.IsFree(balls, number, spot, 1310721);
    assert free;
    hide *;
    reveal Placing.FreePlace_Loop1, Placing.Searched;
  }

  // And it stays on its spot whenever that is free.
  lemma OnItsSpot(balls: Balls, number: int32, spot: Vec)
    requires Table.AllSane(balls) && 0 <= number < Table.Count && Placing.Searched(spot) && Placing.IsFree(balls, number, spot, Placing.Width + 1)
    ensures Placing.FreePlace(balls, number, spot) == spot
  {
    AtOnce(balls, number, spot, 0);
  }
}
