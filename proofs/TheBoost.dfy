include "Kernel.dfy"
include "Frozen.dfy"
include "SameAsFrozen.dfy"

// T31: the break's extra power acts exactly when it always did, and makes the pull exactly as much longer.
module TheBoost {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Aiming
  import Fix
  import FrozenBoost
  import FrozenVectors
  import SameFix
  import SameVectors
  import Table
  import Vectors
  import WholeShot

  lemma SameStart(ball: Ball, racked: Ball) ensures Aiming.Stands(ball, racked) == FrozenBoost.AtItsStart(ball, racked) {}

  lemma CountStanding(balls: Balls, racked: Balls, struck: int32, count: int32, ball: int32)
    requires 0 <= count <= ball <= Table.Count
    ensures Aiming.Standing_Loop1(balls, racked, struck, count, ball) as int == count as int + |FrozenBoost.StillThere(balls, racked, struck, ball)|
    decreases Table.Count - ball
  {
    var these := FrozenBoost.StillThere(balls, racked, struck, ball);
    if ball < Table.Count {
      var rest := FrozenBoost.StillThere(balls, racked, struck, ball + 1);
      SameStart(balls[ball], racked[ball]);
      if ball != struck && Aiming.Stands(balls[ball], racked[ball]) {
        assert these == rest + {ball as int};
        CountStanding(balls, racked, struck, count + 1, ball + 1);
      } else {
        assert these == rest;
        CountStanding(balls, racked, struck, count, ball + 1);
      }
    } else { assert these == {}; }
  }

  lemma SameNear(balls: Balls, a: int, b: int)
    requires WholeShot.Legal(balls) && 0 <= a < Table.Count && 0 <= b < Table.Count
    ensures var way := Vectors.Less(balls[a].Place, balls[b].Place); Vectors.Bounded(way) && (Vectors.Length(way) <= 26 * Unit <==> FrozenBoost.IsNear(balls[a].Place, balls[b].Place))
  {
    assert Table.SaneBall(balls[a]) && Table.SaneBall(balls[b]);
    var way := Vectors.Less(balls[a].Place, balls[b].Place);
    SameVectors.SameBounded(way);
    SameVectors.SameLength(way);
  }

  lemma CountNear(balls: Balls, racked: Balls, number: int32, near: int32, ball: int32)
    requires WholeShot.Legal(balls) && 0 <= number < Table.Count && Table.IsInPlay(balls[number]) && 0 <= near <= ball && 1 <= ball <= Table.Count
    ensures Aiming.IsInRack_Loop1(balls, racked, number, near, ball) == (near as int + |FrozenBoost.Around(balls, racked, number, ball)| >= 2)
    decreases Table.Count - ball
  {
    var these := FrozenBoost.Around(balls, racked, number, ball);
    if ball < Table.Count {
      var rest := FrozenBoost.Around(balls, racked, number, ball + 1);
      SameStart(balls[ball], racked[ball]);
      SameNear(balls, ball, number);
      hide FrozenBoost.IsNear, Vectors.Length, Vectors.Less;
      if ball != number && Aiming.Stands(balls[ball], racked[ball]) && Vectors.Length(Vectors.Less(balls[ball].Place, balls[number].Place)) <= 26 * Unit {
        assert these == rest + {ball as int};
        CountNear(balls, racked, number, near + 1, ball + 1);
      } else {
        assert these == rest;
        CountNear(balls, racked, number, near, ball + 1);
      }
    } else { assert these == {}; }
  }

  lemma T31_WhenItActs(balls: Balls, racked: Balls, struck: int32, hint: int32)
    requires WholeShot.Legal(balls) && WholeShot.Legal(racked)
    ensures Aiming.IsBoosted(balls, racked, struck, hint) == FrozenBoost.IsOpeningBreakShot(balls, racked, struck, hint)
  {
    CountStanding(balls, racked, struck, 0, 0);
    if 0 < hint < Table.Count {
      SameStart(balls[hint], racked[hint]);
      if Table.IsInPlay(balls[hint]) { CountNear(balls, racked, hint, 0, 1); }
    }
  }

  lemma T31_HowMuchLonger(tip: Vec)
    requires Aiming.IsPulled(tip)
    ensures Fits(tip.X, 91750) && Fits(tip.Y, 91750) && Aiming.Stretched(tip) == FrozenBoost.Pulled(tip)
  {
    SameFix.SameTimes(tip.X, 91750); SameFix.SameTimes(tip.Y, 91750);
  }
}
