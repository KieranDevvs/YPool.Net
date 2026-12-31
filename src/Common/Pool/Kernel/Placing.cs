namespace YPool.Common.Pool.Kernel;

/// <summary>Putting a ball on the table: by hand, or back on its spot.</summary>
public static class Placing
{
    /// <summary>A ball's width.</summary>
    private const int Width = 20 << 16;

    /// <summary>How far apart the places are that the search for a free one tries.</summary>
    private const int Step = 5 << 16;

    /// <summary>Where each column of the search starts, just clear of the cushion, and where it ends.</summary>
    private const int First = 46 << 16;

    private const int End = 217 << 16;

    /// <summary>From one side of the table to the other: 91 columns.</summary>
    private const int Across = 455 << 16;

    /// <summary>More places than the search ever needs: a free one always comes before.</summary>
    private const int MostPlaces = 1024;

    /// <summary>For a break the cue ball is put to the left of this.</summary>
    private const int BreakLine = 154 << 16;

    //@ ghost predicate Searched(place: Vec) { First <= place.X < 501 * Unit && First <= place.Y < End }
    //@ ghost predicate HasRoom(balls: Balls, number: int32, place: Vec, steps: nat) requires Table.AllSane(balls) && Searched(place) decreases steps { steps > 0 && (IsFree(balls, number, place, Width + 1) || HasRoom(balls, number, NextPlace(place), steps - 1)) }
    //@ ghost predicate Overlap(a: Vec, b: Vec) { (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) < Width * Width }
    //@ ghost predicate Touching(ball: Ball, place: Vec) { Table.IsInPlay(ball) && Overlap(ball.Place, place) }
    //@ lemma FarIsClear(a: Vec, b: Vec) requires Cushions.Placed(a) && Cushions.Placed(b) && Vectors.Length(Vectors.Less(b, a)) >= Width ensures !Overlap(a, b) { var x: int, y: int, length: int := b.X - a.X, b.Y - a.Y, Vectors.Length(Vectors.Less(b, a)); reveal Fix.Times64(); NormIsSmall(x, y); LengthIsUnder(x, y, length); SquareMono(Width, length); SameSquares(a.X, b.X); SameSquares(a.Y, b.Y); }
    //@ lemma NormIsSmall(x: int, y: int) requires Within(x, 1024 * Unit) && Within(y, 1024 * Unit) ensures x * x / Unit + y * y / Unit < 0x400_0000_0000 { ProductWithin(x, x, 1024 * Unit, 1024 * Unit); ProductWithin(y, y, 1024 * Unit, 1024 * Unit); }
    //@ lemma SameSquares(a: int, b: int) ensures (a - b) * (a - b) == (b - a) * (b - a) {}
    //@ lemma ClearIsApart(a: Vec, b: Vec) requires Cushions.Placed(a) && Cushions.Placed(b) && !Overlap(a, b) ensures Table.Apart(a, b) && Table.Apart(b, a) { SameSquares(a.X, b.X); SameSquares(a.Y, b.Y); }
    //@ lemma PutIsApart(before: Balls, after: Balls, number: int, place: Vec) requires Table.AllSane(before) && Table.AllApart(before) && 0 <= number < Table.Count && Cushions.Placed(place) && after[number].Place == place && (forall i :: 0 <= i < Table.Count && i != number ==> after[i] == before[i] && !Touching(before[i], place)) ensures Table.AllApart(after) { forall i, j | 0 <= i < j < Table.Count ensures Table.PairApart(after[i], after[j]) { assert Table.SaneBall(before[i]) && Table.SaneBall(before[j]); assert Table.PairApart(before[i], before[j]); if i == number && Table.IsInPlay(before[j]) { ClearIsApart(before[j].Place, place); } if j == number && Table.IsInPlay(before[i]) { ClearIsApart(before[i].Place, place); } } }
    //@ lemma OnlyNear(ball: Ball, place: Vec, closest: int) requires Table.SaneBall(ball) && Cushions.Placed(place) && Width <= closest ensures Table.IsInPlay(ball) && Vectors.Length(Vectors.Less(place, ball.Place)) >= closest ==> !Overlap(ball.Place, place) { if Vectors.Length(Vectors.Less(place, ball.Place)) >= closest { FarIsClear(ball.Place, place); } }
    //@ lemma SearchedLies(place: Vec) requires Searched(place) ensures TableArea.Lies(place) { CornerClear(place.X - 33 * Unit, place.Y - 33 * Unit); SameSquares(33 * Unit, place.X); SameSquares(33 * Unit, place.Y); SideClear(272, 20, place); SideClear(515, 33, place); SideClear(515, 265, place); SideClear(272, 278, place); SideClear(33, 265, place); }
    //@ lemma CornerClear(x: int, y: int) requires x >= 13 * Unit && y >= 13 * Unit ensures x * x + y * y >= 14 * Unit * (14 * Unit) { SquareMono(13 * Unit, x); SquareMono(13 * Unit, y); }
    //@ lemma SideClear(x: int, y: int, place: Vec) requires Cushions.Placed(place) && 0 <= x <= 515 && 0 <= y <= 278 && (Size(x * Unit - place.X) >= 14 * Unit || Size(y * Unit - place.Y) >= 14 * Unit) ensures (x * Unit - place.X) * (x * Unit - place.X) + (y * Unit - place.Y) * (y * Unit - place.Y) >= 14 * Unit * (14 * Unit) { var a, b := x * Unit - place.X, y * Unit - place.Y; assert a * a == Size(a) * Size(a) && b * b == Size(b) * Size(b); if Size(a) >= 14 * Unit { SquareMono(14 * Unit, Size(a)); } else { SquareMono(14 * Unit, Size(b)); } }
    /// <summary>Where the cue ball goes at the start, and after it was potted.</summary>
    //@ ensures Searched(result)
    public static Vec CueSpot() => new(154 << 16, 148 << 16);

    /// <summary>Where the 9 goes back to.</summary>
    //@ ensures Searched(result)
    public static Vec NineSpot() => new(431 << 16, 149 << 16);

    /// <summary>No other ball on the table is within <paramref name="closest"/> of <paramref name="place"/>, centre to centre.</summary>
    //@ requires Table.AllSane(balls) && Cushions.Placed(place) && Width <= closest <= Width + 1
    //@ ensures result ==> forall i :: 0 <= i < Table.Count && i != number ==> !Touching(balls[i], place)
    //@ ensures !result ==> exists i :: 0 <= i < Table.Count && i != number && Near(balls[i], place, closest)
    public static bool IsFree(in Balls balls, int number, Vec place, int closest)
    {
        //@ invariant Table.AllSane(balls) && Cushions.Placed(place) && Width <= closest <= Width + 1 && 0 <= ball <= Table.Count
        //@ ensures result ==> forall i :: ball <= i < Table.Count && i != number ==> !Touching(balls[i], place)
        //@ ensures !result ==> exists i :: ball <= i < Table.Count && i != number && Near(balls[i], place, closest)
        //@ decreases Table.Count - ball
        for (var ball = 0; ball < Table.Count; ball++)
        {
            if (ball != number && Near(balls[ball], place, closest))
            {
                return false;
            }
        }

        return true;
    }

    //@ requires Table.SaneBall(ball) && Cushions.Placed(place) && Width <= closest <= Width + 1
    //@ ensures !result ==> !Touching(ball, place)
    //@ ensures result ==> Within(ball.Place.X - place.X, 21 * Unit) && Within(ball.Place.Y - place.Y, 21 * Unit)
    //@ by OnlyNear(ball, place, closest)
    private static bool Near(Ball ball, Vec place, int closest) => Table.IsInPlay(ball) && Vectors.Length(Vectors.Less(place, ball.Place)) < closest;

    /// <summary>
    /// Whether a ball may be put at <paramref name="place"/> by hand: inside the cushions, on no other ball, and for a break
    /// behind the line.
    /// </summary>
    //@ requires Table.AllSane(balls)
    //@ ensures result ==> TableArea.Lies(place) && IsFree(balls, number, place, Width) && (behindLine ==> place.X < BreakLine)
    public static bool IsAllowed(in Balls balls, int number, Vec place, bool behindLine) =>
        TableArea.Inside(place, 0) && place.X < TableArea.Right && place.Y < TableArea.Bottom && (!behindLine || place.X < BreakLine) && TableArea.Lies(place)
        && IsFree(balls, number, place, Width);

    /// <summary>Puts a ball on the table, at rest; nothing else changes.</summary>
    //@ requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= number < Table.Count && TableArea.Lies(place) && (forall i :: 0 <= i < Table.Count && i != number ==> !Touching(balls[i], place))
    //@ ensures Table.AllSane(result) && Table.AllApart(result)
    //@ ensures result[number] == WholeShot.Resting(place)
    //@ ensures forall i :: 0 <= i < Table.Count && i != number ==> result[i] == balls[i]
    //@ by PutIsApart(balls, balls[number := WholeShot.Resting(place)], number, place)
    public static void Put(ref Balls balls, int number, Vec place)
    {
        balls[number] = WholeShot.Resting(place);
    }

    /// <summary>Puts a ball back on its spot, or on the next free place: down the table in steps of 5 px, then the next column to the left.</summary>
    //@ requires Table.AllSane(balls) && Table.AllApart(balls) && 0 <= number < Table.Count && Searched(spot) && HasRoom(balls, number, spot, MostPlaces)
    //@ ensures Table.AllSane(result) && Table.AllApart(result)
    //@ ensures result[number] == WholeShot.Resting(FreePlace(balls, number, spot))
    //@ ensures forall i :: 0 <= i < Table.Count && i != number ==> result[i] == balls[i]
    public static void Respot(ref Balls balls, int number, Vec spot)
    {
        var place = FreePlace(balls, number, spot);
        Put(ref balls, number, place);
    }

    //@ requires Table.AllSane(balls) && Searched(spot)
    //@ ensures Searched(result) && TableArea.Lies(result)
    //@ ensures HasRoom(balls, number, spot, MostPlaces) ==> IsFree(balls, number, result, Width + 1)
    //@ by SearchedLies(FreePlace_Loop1(balls, number, spot, spot, 0))
    public static Vec FreePlace(in Balls balls, int number, Vec spot)
    {
        var place = spot;

        //@ invariant Table.AllSane(balls) && Searched(place) && 0 <= tried <= MostPlaces
        //@ ensures Searched(result)
        //@ ensures HasRoom(balls, number, place, MostPlaces - tried) ==> IsFree(balls, number, result, Width + 1)
        //@ decreases MostPlaces - tried
        for (var tried = 0; tried < MostPlaces; tried++)
        {
            if (IsFree(balls, number, place, Width + 1))
            {
                return place;
            }

            place = NextPlace(place);
        }

        return place;
    }

    /// <summary>The place to try after this one.</summary>
    //@ requires Searched(place)
    //@ ensures Searched(result)
    private static Vec NextPlace(Vec place) =>
        place.Y + Step < End ? place with { Y = place.Y + Step } : new Vec(place.X - Step >= First ? place.X - Step : place.X - Step + Across, First);
}
