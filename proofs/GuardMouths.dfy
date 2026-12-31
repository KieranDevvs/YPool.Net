// The shape of the pockets' mouths, for the guard's proof: only lines and numbers, none of the game's code.
// Lengths are in 65,536ths of a pixel, K to the pixel. `s` is the part of the tick gone by.
module Lines {
  const K: real := 65536.0

  // A number that changes evenly.
  datatype Line = Line(first: real, rate: real)
  opaque function At(f: Line, s: real): real { f.first + f.rate * s }
  function Mix(m: real, f: Line, n: real, g: Line, k: real): Line { Line(m * f.first + n * g.first + k, m * f.rate + n * g.rate) }

  lemma AtStart(f: Line) ensures At(f, 0.0) == f.first { reveal At; }
  lemma MixAt(m: real, f: Line, n: real, g: Line, k: real, s: real) ensures At(Mix(m, f, n, g, k), s) == m * At(f, s) + n * At(g, s) + k
  {
    reveal At;
    assert (m * f.rate + n * g.rate) * s == m * (f.rate * s) + n * (g.rate * s);
  }
  lemma Times(rate: real, s: real, t: real) requires s <= t ensures rate >= 0.0 ==> rate * s <= rate * t ensures rate <= 0.0 ==> rate * s >= rate * t
  { assert rate * t - rate * s == rate * (t - s); Sign(rate, t - s); }
  lemma Sign(a: real, b: real) requires b >= 0.0 ensures a >= 0.0 ==> a * b >= 0.0 ensures a <= 0.0 ==> a * b <= 0.0 {}
  lemma Strict(a: real, b: real) requires b > 0.0 ensures a > 0.0 ==> a * b > 0.0 ensures a < 0.0 ==> a * b < 0.0 {}

  // It rises all the way or falls all the way.
  lemma Mid(f: Line, r: real, s: real, t: real) requires r <= s <= t
    ensures At(f, r) <= At(f, s) <= At(f, t) || At(f, r) >= At(f, s) >= At(f, t)
    ensures f.rate >= 0.0 ==> At(f, r) <= At(f, s) <= At(f, t)
    ensures f.rate <= 0.0 ==> At(f, r) >= At(f, s) >= At(f, t)
  { Gains(f, r, s); Gains(f, s, t); Sign(f.rate, s - r); Sign(f.rate, t - s); }
  lemma Falls(f: Line, s: real, t: real) requires s < t ensures f.rate < 0.0 <==> At(f, t) < At(f, s) ensures f.rate > 0.0 <==> At(f, t) > At(f, s)
  { Gains(f, s, t); Strict(f.rate, t - s); }
  lemma Gains(f: Line, s: real, t: real) ensures At(f, t) - At(f, s) == f.rate * (t - s)
  { Apart(f.rate, s, t); assert At(f, t) == f.first + f.rate * t && At(f, s) == f.first + f.rate * s by { reveal At; } }
  lemma Apart(rate: real, s: real, t: real) ensures rate * (t - s) == rate * t - rate * s {}
  lemma NotFar(f: Line, s: real, t: real, most: real) requires 0.0 <= s <= t <= 1.0 && -most <= f.rate <= most ensures -most <= At(f, t) - At(f, s) <= most
  {
    Gains(f, s, t);
    Times2(f.rate, t - s, most);
  }
  lemma Times2(rate: real, part: real, most: real) requires -most <= rate <= most && 0.0 <= part <= 1.0 ensures -most <= rate * part <= most
  { Sign(most - rate, part); Sign(most + rate, part); Sign(most, 1.0 - part); assert (most - rate) * part == most * part - rate * part; assert (most + rate) * part == most * part + rate * part; assert most * (1.0 - part) == most - most * part; }

  // When it is at `level`, on the way from one side of it to the other.
  lemma Finds(f: Line, s: real, t: real, level: real) returns (when: real)
    requires s <= t && (At(f, s) <= level <= At(f, t) || At(f, s) >= level >= At(f, t))
    ensures s <= when <= t && At(f, when) == level
  {
    if At(f, s) == level { return s; }
    if s == t { return s; }
    Falls(f, s, t);
    when := s + (level - At(f, s)) / f.rate;
    reveal At;
    var d := (level - At(f, s)) / f.rate;
    assert f.rate * d == level - At(f, s);
    assert f.rate * when == f.rate * s + f.rate * d;
    assert At(f, when) == level;
    if when < s { Falls(f, when, s); } else if when > t { Falls(f, t, when); }
  }

  // What the kernel says of a cushion's line up to the moment z, `f` being how far in front of the line the ball is (see
  // PastTheEnds.Crossing): `crossed` is that it crossed it, at `when`. It says nothing if the ball starts too far behind.
  ghost predicate Told(f: Line, z: real, known: bool, crossed: bool, when: real)
  {
    if !known then At(f, 0.0) < 0.0
    else if crossed then 0.0 <= when <= z && At(f, z) < 0.0 && At(f, z) < At(f, 0.0) && (At(f, when) == 0.0 || (when == 0.0 && At(f, 0.0) <= 0.0))
    else At(f, z) >= 0.0 || At(f, z) >= At(f, 0.0)
  }

  // The same from the moment w on, when it is in front then.
  lemma From(f: Line, w: real, z: real, known: bool, crossed: bool, when: real)
    requires Told(f, z, known, crossed, when) && 0.0 <= w <= z && (At(f, w) >= 0.0 || (w == 0.0 && known))
    ensures At(f, z) >= 0.0 || At(f, z) >= At(f, w) || (known && crossed && w <= when && f.rate < 0.0 && (At(f, when) == 0.0 || (when == w == 0.0 && At(f, w) <= 0.0)))
  {
    Mid(f, 0.0, w, z);
    if known && crossed {
      if z == 0.0 { assert false; }
      Falls(f, 0.0, z);
      if when < w { Falls(f, when, w); }
    }
  }
}

// A corner's mouth. `a` and `b` are how far the ball is inside the two long cushions' lines that meet there; the pocket is at
// (-12, -12) px, and the jaws are the lines a - b + 8 = 0 and b - a + 8 = 0, each from a + b = -12 to its tip at a + b = 8.
module CornerMouth {
  import opened Lines
  const Hair: real := 1448.0
  const Inside: real := 4832.0

  function Front(a: Line, b: Line): Line { Mix(1.0, a, -1.0, b, 8.0 * K) }
  function Sum(a: Line, b: Line): Line { Mix(1.0, a, 1.0, b, 0.0) }

  // Past an end of the jaw, or passing its tip all but along the long cushion there.
  predicate Past(a: Line, sum: real) { sum < -12.0 * K - Hair || sum > 8.0 * K + Hair || (sum >= 8.0 * K - Hair && -4096.0 <= a.rate <= 4096.0) }

  ghost predicate NotBack(a: Line, b: Line, w: real, z: real) { forall s: real :: w < s <= z ==> At(a, s) < 0.0 || At(b, s) < 0.0 }

  // One jaw: the ball is still in front of it, or no further behind than `l`, or it has slipped by the tip.
  lemma Jaw(a: Line, b: Line, w: real, z: real, l: real, known: bool, crossed: bool, when: real)
    requires 0.0 <= w <= z <= 1.0 && 0.0 <= l <= 8192.0
    requires Told(Front(a, b), z, known, crossed, when) && (known && crossed ==> Past(a, At(Sum(a, b), when)))
    requires At(Sum(a, b), w) >= -6.0 * K && At(Sum(a, b), z) >= -6.0 * K && NotBack(a, b, w, z)
    requires At(Front(a, b), w) > 0.0 || (w == 0.0 && known && At(Front(a, b), 0.0) >= -l && (At(a, 0.0) < -Inside || At(b, 0.0) < -Inside))
    ensures At(Front(a, b), z) >= -l || (At(a, z) >= -4821.0 && At(b, z) >= 0.0)
  {
    var f, u := Front(a, b), Sum(a, b);
    From(f, w, z, known, crossed, when);
    if At(f, z) >= -l { return; }
    Mid(u, w, when, z); Mid(f, w, when, z);
    MixAt(1.0, a, -1.0, b, 8.0 * K, when); MixAt(1.0, a, 1.0, b, 0.0, when); MixAt(1.0, a, -1.0, b, 8.0 * K, z);
    assert At(u, when) >= -6.0 * K;
    assert -l <= At(f, when) <= 0.0;
    if At(u, when) > 8.0 * K + Hair {
      assert when == w;
      assert false;
    }
    if when == w && At(f, w) < 0.0 { assert At(a, 0.0) >= -4820.0 && At(b, 0.0) >= 0.0; assert false; }
    assert At(a, when) >= -724.0;
    NotFar(a, when, z, 4096.0);
  }

  // Both.
  lemma Jaws(a: Line, b: Line, w: real, z: real, l: real, k1: bool, c1: bool, w1: real, k2: bool, c2: bool, w2: real)
    requires 0.0 <= w <= z <= 1.0 && 0.0 <= l <= 8192.0
    requires Told(Front(a, b), z, k1, c1, w1) && (k1 && c1 ==> Past(a, At(Sum(a, b), w1)))
    requires Told(Front(b, a), z, k2, c2, w2) && (k2 && c2 ==> Past(b, At(Sum(a, b), w2)))
    requires At(Sum(a, b), w) >= -6.0 * K && At(Sum(a, b), z) >= -6.0 * K && NotBack(a, b, w, z)
    requires (At(Front(a, b), w) > 0.0 && At(Front(b, a), w) > 0.0) || (w == 0.0 && k1 && k2 && At(Front(a, b), 0.0) >= -l && At(Front(b, a), 0.0) >= -l && (At(a, 0.0) < -Inside || At(b, 0.0) < -Inside))
    ensures (At(Front(a, b), z) >= -l && At(Front(b, a), z) >= -l) || (At(a, z) >= -4821.0 && At(b, z) >= -4821.0)
  {
    Jaw(a, b, w, z, l, k1, c1, w1);
    forall s: real ensures At(Sum(b, a), s) == At(Sum(a, b), s) { MixAt(1.0, a, 1.0, b, 0.0, s); MixAt(1.0, b, 1.0, a, 0.0, s); }
    Jaw(b, a, w, z, l, k2, c2, w2);
  }

  // A place in the pocket's reach (3/65,536 px less than all of it).
  predicate Taken(a: real, b: real) { (a + 12.0 * K) * (a + 12.0 * K) + (b + 12.0 * K) * (b + 12.0 * K) < (14.0 * K - 3.0) * (14.0 * K - 3.0) }
  lemma Reached(a: real, b: real) requires a + b == -6.0 * K && -8.0 * K - 8192.0 <= a - b <= 8.0 * K + 8192.0 ensures Taken(a, b)
  {
    var d := a - b;
    assert a + 12.0 * K == 9.0 * K + d / 2.0 && b + 12.0 * K == 9.0 * K - d / 2.0;
    TwoSquares(9.0 * K, d / 2.0);
    HalfSquare(d / 2.0, 4.0 * K + 4096.0);
  }
  lemma TwoSquares(m: real, d: real) ensures (m + d) * (m + d) + (m - d) * (m - d) == 2.0 * (m * m) + 2.0 * (d * d) {}
  lemma HalfSquare(d: real, most: real) requires -most <= d <= most ensures d * d <= most * most { Sign(most - d, most + d); assert (most - d) * (most + d) == most * most - d * d; }
}

// Half a side pocket's mouth. `e` is how far out of the long cushion's line the ball is; `p` how far in from the join of the funnel's
// jaw and the throat's, at e = 8 px. The funnel's jaw runs from there to its tip at p = -11, e = 0; the throat's to p = 2, e = 21.
module SideMouth {
  import opened Lines
  const Funnel: real := 13928.0
  const Throat: real := 13469.0
  const Inside: real := 4832.0

  function F(p: Line, e: Line): Line { Mix(8.0, p, -11.0, e, 88.0 * K) }
  function T(p: Line, e: Line): Line { Mix(13.0, p, -2.0, e, 16.0 * K) }
  function AlongF(p: Line, e: Line): Line { Mix(-11.0, p, -8.0, e, 64.0 * K) }
  function AlongT(p: Line, e: Line): Line { Mix(2.0, p, 13.0, e, -104.0 * K) }

  predicate PastF(e: Line, along: real) { along < -Funnel || along > 185.0 * K + Funnel || (along >= 185.0 * K - Funnel && -4096.0 <= e.rate <= 4096.0) }
  predicate PastT(along: real) { along < -Throat || along > 173.0 * K + Throat }

  // Where it comes from: the mouth, or the door between the long cushions' ends.
  ghost predicate Starts(p: Line, e: Line, w: real, l: real, k1: bool, k2: bool)
  {
    || (w == 0.0 && At(e, 0.0) > Inside && ((k1 && At(F(p, e), 0.0) >= -8.0 * l) || (k2 && At(T(p, e), 0.0) >= -13.0 * l)))
    || (At(p, w) >= -11.0 * K + 1024.0 && 0.0 <= At(e, w) <= Inside && (if w == 0.0 then k1 && At(F(p, e), 0.0) >= -8.0 * l else At(e, w) == 0.0))
  }

  ghost predicate Facts(p: Line, e: Line, z: real, k1: bool, c1: bool, w1: real, k2: bool, c2: bool, w2: real)
  {
    && Told(F(p, e), z, k1, c1, w1) && (k1 && c1 ==> PastF(e, At(AlongF(p, e), w1)))
    && Told(T(p, e), z, k2, c2, w2) && (k2 && c2 ==> PastT(At(AlongT(p, e), w2)))
    && (!k1 ==> At(F(p, e), 0.0) < -65536.0) && (!k2 ==> At(T(p, e), 0.0) < -106496.0)
  }

  ghost predicate Kept(p: Line, e: Line, z: real, l: real) { At(F(p, e), z) >= -8.0 * l || At(T(p, e), z) >= -13.0 * l || At(e, z) <= 4705.0 }

  lemma Four(p: Line, e: Line, s: real)
    ensures At(F(p, e), s) == 8.0 * At(p, s) - 11.0 * At(e, s) + 88.0 * K && At(T(p, e), s) == 13.0 * At(p, s) - 2.0 * At(e, s) + 16.0 * K
    ensures At(AlongF(p, e), s) == -11.0 * At(p, s) - 8.0 * At(e, s) + 64.0 * K && At(AlongT(p, e), s) == 2.0 * At(p, s) + 13.0 * At(e, s) - 104.0 * K
  { MixAt(8.0, p, -11.0, e, 88.0 * K, s); MixAt(13.0, p, -2.0, e, 16.0 * K, s); MixAt(-11.0, p, -8.0, e, 64.0 * K, s); MixAt(2.0, p, 13.0, e, -104.0 * K, s); }

  // It crosses the funnel's jaw last: past its tip then, all but along the long cushion.
  lemma FunnelLast(p: Line, e: Line, w: real, z: real, l: real, when: real)
    requires 0.0 <= w <= when <= z <= 1.0 && 0.0 <= l <= 6700.0 && 0.0 <= At(e, w) <= 14.5 * K && 0.0 <= At(e, z) <= 14.5 * K
    requires At(F(p, e), when) == 0.0 && At(T(p, e), when) <= 0.0 && PastF(e, At(AlongF(p, e), when))
    ensures At(e, z) <= 4705.0
  { Four(p, e, when); Mid(e, w, when, z); assert At(e, when) <= 8.0 * K; assert At(e, when) <= 603.0; NotFar(e, when, z, 4096.0); }

  // It crosses the throat's last: it can't.
  lemma ThroatLast(p: Line, e: Line, w: real, z: real, when: real)
    requires 0.0 <= w <= when <= z <= 1.0 && 0.0 <= At(e, w) <= 14.5 * K && 0.0 <= At(e, z) <= 14.5 * K
    requires At(T(p, e), when) == 0.0 && At(F(p, e), when) <= 0.0 && PastT(At(AlongT(p, e), when))
    ensures false
  { Four(p, e, when); Mid(e, w, when, z); }

  // It starts behind the funnel's jaw, on its way further.
  lemma FunnelFirst(p: Line, e: Line, z: real, l: real, k2: bool)
    requires 0.0 <= z <= 1.0 && 0.0 <= l <= 6700.0 && 0.0 <= At(e, 0.0) <= 14.5 * K && 0.0 <= At(e, z) <= 14.5 * K && Starts(p, e, 0.0, l, true, k2)
    requires -8.0 * l <= At(F(p, e), 0.0) <= 0.0 && PastF(e, At(AlongF(p, e), 0.0))
    requires At(T(p, e), 0.0) < -13.0 * l || (At(T(p, e), 0.0) <= 0.0 && PastT(At(AlongT(p, e), 0.0)))
    ensures At(e, z) <= 4705.0
  { Four(p, e, 0.0); assert At(e, 0.0) <= 400.0; NotFar(e, 0.0, z, 4096.0); }

  lemma ThroatFirst(p: Line, e: Line, l: real)
    requires 0.0 <= l <= 6700.0 && 0.0 <= At(e, 0.0) <= 14.5 * K
    requires -13.0 * l <= At(T(p, e), 0.0) <= 0.0 && PastT(At(AlongT(p, e), 0.0)) && At(F(p, e), 0.0) < -8.0 * l
    ensures false
  { Four(p, e, 0.0); }

  // One side of the mouth: the ball stays out of the cushion there, but for `l` along the table, or it is by the long cushion's line.
  lemma Side(p: Line, e: Line, w: real, z: real, l: real, k1: bool, c1: bool, w1: real, k2: bool, c2: bool, w2: real)
    requires 0.0 <= w <= z <= 1.0 && 0.0 <= l <= 6700.0 && 0.0 <= At(e, w) <= 14.5 * K && 0.0 <= At(e, z) <= 14.5 * K
    requires Facts(p, e, z, k1, c1, w1, k2, c2, w2) && Starts(p, e, w, l, k1, k2)
    ensures Kept(p, e, z, l)
  {
    if Kept(p, e, z, l) { return; }
    var f, t := F(p, e), T(p, e);
    Four(p, e, w);
    var known1 := At(f, w) >= 0.0 || (w == 0.0 && k1 && At(f, 0.0) >= -8.0 * l);
    var known2 := At(t, w) >= 0.0 || (w == 0.0 && k2 && At(t, 0.0) >= -13.0 * l);
    if known1 { From(f, w, z, k1, c1, w1); Mid(f, w, w1, z); Mid(t, w, w1, z); }
    if known2 { From(t, w, z, k2, c2, w2); Mid(f, w, w2, z); Mid(t, w, w2, z); }
    if known1 && known2 {
      if w1 >= w2 {
        Mid(t, w2, w1, z);
        if At(f, w1) == 0.0 { FunnelLast(p, e, w, z, l, w1); } else { assert k1 && w == 0.0 && w1 == 0.0 && w2 == 0.0; FunnelFirst(p, e, z, l, k2); }
      } else {
        Mid(f, w1, w2, z);
        ThroatLast(p, e, w, z, w2);
      }
    } else if known1 {
      if At(f, w1) == 0.0 { FunnelLast(p, e, w, z, l, w1); } else { assert k1 && w == 0.0 && w1 == 0.0; assert At(t, 0.0) < -13.0 * l; FunnelFirst(p, e, z, l, k2); }
    } else {
      assert known2;
      if At(t, w2) == 0.0 { ThroatLast(p, e, w, z, w2); } else { ThroatFirst(p, e, l); }
    }
  }
}
