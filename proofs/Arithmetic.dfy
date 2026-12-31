// Facts about whole numbers that the kernel's contracts are written with, and that the translated code calls on by name
// ("//@ by" in the C#). Nothing here knows about the kernel.
module Arithmetic {
  const Unit: int := 0x10000

  function Size(value: int): nat { if value < 0 then -value else value }
  predicate Within(value: int, most: int) { -most <= value <= most }

  // Two 16.16 numbers whose product still fits: both under 128, or one no more than 2 and the other under 8192.
  predicate Fits(a: int, b: int)
  {
    (Within(a, 0x80_0000) && Within(b, 0x80_0000)) || (Within(a, 0x2_0000) && Within(b, 0x2000_0000)) || (Within(b, 0x2_0000) && Within(a, 0x2000_0000))
  }

  lemma Mono(a: int, b: int, k: int) requires a <= b && 0 <= k ensures a * k <= b * k {}

  lemma ProductWithin(a: int, b: int, A: int, B: int)
    requires Within(a, A) && Within(b, B)
    ensures Within(a * b, A * B)
  {
    assert Size(a * b) == Size(a) * Size(b);
    Mono(Size(a), A, Size(b)); Mono(Size(b), B, A);
    assert Size(a) * Size(b) <= A * B;
  }

  lemma Capped(a: int, b: int, most: int)
    requires 0 <= most
    ensures Within(a, most) ==> Within(a * b, most * Size(b))
  {
    if Within(a, most) { ProductWithin(a, b, most, Size(b)); }
  }

  lemma FourTimes(p: int) ensures 4 * p / Unit == p / 16384 {}

  lemma SignOfProduct(a: int, b: int)
    ensures (a >= 0 && b >= 0) || (a <= 0 && b <= 0) ==> a * b >= 0
    ensures (a >= 0 && b <= 0) || (a <= 0 && b >= 0) ==> a * b <= 0
    ensures a == 0 || b == 0 ==> a * b == 0
  {}

  lemma DownWithin(p: int, most: int)
    requires Within(p, most * Unit)
    ensures Within(p / Unit, most)
  {}

  // What the product of two 16.16 numbers can be.
  lemma TimesBounds(a: int, b: int)
    requires Fits(a, b)
    ensures Within(a * b, 0x4000_0000_0000)
    ensures Within(a * b / Unit, 0x4000_0000)
    ensures Within(a, Unit) ==> Within(a * b / Unit, Size(b))
    ensures Within(b, Unit) ==> Within(a * b / Unit, Size(a))
    ensures Within(a, 2 * Unit) ==> Within(a * b / Unit, 2 * Size(b))
    ensures Within(b, 2 * Unit) ==> Within(a * b / Unit, 2 * Size(a))
    ensures Within(a, 4 * Unit) ==> Within(a * b / Unit, 4 * Size(b))
    ensures (a >= 0 && b >= 0) || (a <= 0 && b <= 0) ==> a * b / Unit >= 0
    ensures (a >= 0 && b <= 0) || (a <= 0 && b >= 0) ==> a * b / Unit <= 0
    ensures a == 0 || b == 0 ==> a * b / Unit == 0
  {
    SignOfProduct(a, b);
    if Within(a, 4 * Unit) { ProductWithin(a, b, 4 * Unit, Size(b)); assert 4 * Unit * Size(b) == 4 * Size(b) * Unit; DownWithin(a * b, 4 * Size(b)); }
    if Within(a, 0x80_0000) && Within(b, 0x80_0000) { ProductWithin(a, b, 0x80_0000, 0x80_0000); }
    else if Within(a, 0x2_0000) && Within(b, 0x2000_0000) { ProductWithin(a, b, 0x2_0000, 0x2000_0000); }
    else { ProductWithin(a, b, 0x2000_0000, 0x2_0000); }
    if Within(a, Unit) { ProductWithin(a, b, Unit, Size(b)); assert Unit * Size(b) == Size(b) * Unit; DownWithin(a * b, Size(b)); }
    if Within(b, Unit) { ProductWithin(a, b, Size(a), Unit); DownWithin(a * b, Size(a)); }
    if Within(a, 2 * Unit) { ProductWithin(a, b, 2 * Unit, Size(b)); assert 2 * Unit * Size(b) == 2 * Size(b) * Unit; DownWithin(a * b, 2 * Size(b)); }
    if Within(b, 2 * Unit) { ProductWithin(a, b, Size(a), 2 * Unit); assert Size(a) * (2 * Unit) == 2 * Size(a) * Unit; DownWithin(a * b, 2 * Size(a)); }
  }

  // A product of numbers no more than A and B.
  lemma TimesWithin(a: int, b: int, A: int, B: int, most: int)
    requires Within(a, A) && Within(b, B) && A * B <= most * Unit
    ensures Within(a * b / Unit, most)
  {
    ProductWithin(a, b, A, B);
    DownWithin(a * b, most);
  }

  // The product of two numbers of up to 2^31 in 64 bits.
  lemma WideBounds(a: int, b: int)
    requires Within(a, 0x8000_0000) && Within(b, 0x8000_0000)
    ensures Within(a * b, 0x4000_0000_0000_0000)
    ensures Within(a * b / Unit, 0x4000_0000_0000)
    ensures Within(a, 2 * Unit) ==> Within(a * b / Unit, 2 * Size(b))
    ensures Within(b, 2 * Unit) ==> Within(a * b / Unit, 2 * Size(a))
    ensures (a >= 0 && b >= 0) || (a <= 0 && b <= 0) ==> a * b / Unit >= 0
    ensures (a >= 0 && b <= 0) || (a <= 0 && b >= 0) ==> a * b / Unit <= 0
    ensures a == 0 || b == 0 ==> a * b / Unit == 0
  {
    SignOfProduct(a, b);
    ProductWithin(a, b, 0x8000_0000, 0x8000_0000);
    if Within(a, 2 * Unit) { ProductWithin(a, b, 2 * Unit, Size(b)); assert 2 * Unit * Size(b) == 2 * Size(b) * Unit; DownWithin(a * b, 2 * Size(b)); }
    if Within(b, 2 * Unit) { ProductWithin(a, b, Size(a), 2 * Unit); assert Size(a) * (2 * Unit) == 2 * Size(a) * Unit; DownWithin(a * b, 2 * Size(a)); }
  }

  // Division, rounded towards zero, as C# does it.
  function Cut(a: int, b: int): int requires b != 0
  {
    if b > 0 then (if a >= 0 then a / b else -(-a / b)) else (if a >= 0 then -(a / -b) else -a / -b)
  }

  lemma CutBounds(a: int, b: int)
    requires b != 0
    ensures Within(Cut(a, b), Size(a))
    ensures (a >= 0) == (b > 0) || a == 0 ==> Cut(a, b) >= 0
    ensures (a >= 0) != (b > 0) || a == 0 ==> Cut(a, b) <= 0
    ensures Size(Cut(a, b)) * Size(b) <= Size(a) < (Size(Cut(a, b)) + 1) * Size(b)
  {
    var n, d := Size(a), Size(b);
    assert Size(Cut(a, b)) == n / d;
    assert n == (n / d) * d + n % d;
    assert (n / d + 1) * d == (n / d) * d + d;
    if n / d > n { Mono(n + 1, n / d, d); Mono(1, d, n + 1); assert false; }
  }

  // The quotient of two 16.16 numbers.
  lemma OverBounds(a: int, b: int)
    ensures b != 0 ==> Within(Cut(a * Unit, b), Size(a) * Unit)
    ensures b != 0 && Size(a) <= Size(b) ==> Within(Cut(a * Unit, b), Unit)
    ensures b != 0 && Size(a) <= 2 * Size(b) ==> Within(Cut(a * Unit, b), 2 * Unit)
    ensures b != 0 && Size(a) <= 4 * Size(b) ==> Within(Cut(a * Unit, b), 4 * Unit)
    ensures b > 0 && a >= 0 ==> Cut(a * Unit, b) >= 0
    ensures b > 0 && a <= 0 ==> Cut(a * Unit, b) <= 0
  {
    if b != 0 {
      CutBounds(a * Unit, b);
      var q, d := Size(Cut(a * Unit, b)), Size(b);
      if Size(a) <= d && q > Unit { Mono(Unit + 1, q, d); assert (Unit + 1) * d == Unit * d + d; assert false; }
      if Size(a) <= 2 * d && q > 2 * Unit { Mono(2 * Unit + 1, q, d); assert (2 * Unit + 1) * d == 2 * Unit * d + d; assert false; }
      if Size(a) <= 4 * d && q > 4 * Unit { Mono(4 * Unit + 1, q, d); assert (4 * Unit + 1) * d == 4 * Unit * d + d; assert false; }
    }
  }

  // A quotient that must be no more than k.
  lemma CutWithin(a: int, b: int, k: int)
    requires b != 0 && k >= 0 && Size(a) <= k * Size(b)
    ensures Within(Cut(a, b), k)
  {
    CutBounds(a, b);
    var q, d := Size(Cut(a, b)), Size(b);
    if q > k { Mono(k + 1, q, d); assert (k + 1) * d == k * d + d; assert false; }
  }

  // a * m, rounded down to 16.16, over d: no more than `most` when |a| <= A.
  lemma ScaledWithin(a: int, m: int, d: int, A: int, most: int)
    requires m >= 0 && d > 0 && A >= 0 && most >= 0
    requires (A * m / Unit + 1) * Unit <= most * d
    ensures Within(a, A) ==> Within(Cut(a * m / Unit * Unit, d), most)
  {
    if Within(a, A) {
      ProductWithin(a, m, A, m);
      var t := a * m / Unit;
      assert Within(t, A * m / Unit + 1);
      CutWithin(t * Unit, d, most);
    }
  }

  // a over d, then times m: no more than `most` when |a| <= A, by way of a quotient of no more than q.
  lemma CutThenTimesWithin(a: int, d: int, m: int, A: int, q: int, most: int)
    requires m >= 0 && d > 0 && A >= 0 && q >= 0 && most >= 0
    requires A * Unit <= q * d && q * m <= most * Unit
    ensures Within(a, A) ==> Within(Cut(a * Unit, d) * m / Unit, most)
  {
    if Within(a, A) {
      Mono(Size(a), A, Unit);
      CutWithin(a * Unit, d, q);
      ProductWithin(Cut(a * Unit, d), m, q, m);
      DownWithin(Cut(a * Unit, d) * m, most);
    }
  }

  // Rounded up, a quotient is enough, and no more than k when the whole is no more than k * by.
  lemma HairsAreEnough(whole: int, step: int, k: int)
    requires 0 < step && 0 < whole <= k * step && 0 <= k
    ensures 0 < (whole + step - 1) / step <= k
    ensures (whole + step - 1) / step * step >= whole
  {
    var q := (whole + step - 1) / step;
    assert q * step <= whole + step - 1 < q * step + step;
    if q > k { Mono(k + 1, q, step); assert (k + 1) * step == k * step + step; assert false; }
    if q <= 0 { Mono(q, 0, step); assert false; }
  }

  // Taking k off a number, against the sign of w, takes k * |w| off its product with w.
  lemma HeldBack(v: int, w: int, k: int)
    ensures (v - k * (if w > 0 then 1 else if w < 0 then -1 else 0)) * w == v * w - k * Size(w)
  {
    if w > 0 { assert (v - k) * w == v * w - k * w; } else if w < 0 { assert (v + k) * w == v * w + k * w; assert k * (-w) == -(k * w); }
  }

  lemma Difference(a: int, b: int, w: int) ensures (a - b) * w == a * w - b * w && b * (-w) == -(b * w) {}

  lemma Spread(k: int, a: int, b: int) ensures k * (a + b) == k * a + k * b {}

  // The largest root of up to 62 bits.
  predicate IsRoot(root: int, value: int) { root >= 0 && root * root <= value < (root + 1) * (root + 1) }

  lemma SquareMono(a: int, b: int) requires 0 <= a <= b ensures a * a <= b * b { Mono(a, b, a); Mono(a, b, b); }

  lemma RootsBelow(root: int)
    requires 0 <= root <= 0x7fff_ffff
    ensures 0 <= root * root <= 0x7fff_ffff * 0x7fff_ffff < 0x4000_0000_0000_0000
    ensures root < 0x7fff_ffff ==> 0 <= (root + 1) * (root + 1) <= 0x7fff_ffff * 0x7fff_ffff
  {
    SquareMono(root, 0x7fff_ffff);
    if root < 0x7fff_ffff { SquareMono(root + 1, 0x7fff_ffff); }
  }

  lemma RootUnique(a: int, b: int, value: int)
    requires IsRoot(a, value) && IsRoot(b, value)
    ensures a == b
  {
    if a < b { SquareMono(a + 1, b); } else if b < a { SquareMono(b + 1, a); }
  }

  lemma RootUnder(root: int, value: int, most: int)
    requires IsRoot(root, value) && value < most * most && most >= 0
    ensures root < most
  {
    if root >= most { SquareMono(most, root); }
  }

  // A length worked out from the rounded squares is never more than the true one.
  lemma LengthIsUnder(x: int, y: int, length: int)
    requires 0 <= length && length % 256 == 0
    requires x * x / Unit + y * y / Unit < 0x400_0000_0000 ==> IsRoot(length / 256, x * x / Unit + y * y / Unit)
    requires x * x / Unit + y * y / Unit < 0x400_0000_0000
    ensures length * length <= x * x + y * y
  {
    var r := length / 256;
    assert length * length == Unit * (r * r);
  }

  // A length worked out from the rounded squares is no more than 1/256 short of either side.
  lemma LengthReaches(x: int, y: int, length: int)
    requires Within(x, 0x2000_0000) && Within(y, 0x2000_0000)
    requires 0 <= length && length % 256 == 0
    requires x * x / Unit + y * y / Unit < 0x400_0000_0000 ==> IsRoot(length / 256, x * x / Unit + y * y / Unit)
    requires x * x / Unit + y * y / Unit >= 0x3ff_ffc0_0001 ==> length >= 0x1fff_ff00
    ensures Size(x) <= length + 256 && Size(y) <= length + 256
    ensures length <= Size(x) + Size(y) || length > 0x1fff_ff00
  {
    SideReaches(x, y * y / Unit, length); SideReaches(y, x * x / Unit, length);
    var r, s, n := length / 256, Size(x) + Size(y), x * x / Unit + y * y / Unit;
    if length > s && length <= 0x1fff_ff00 {
      assert s * s == x * x + y * y + 2 * (Size(x) * Size(y));
      Mono(0, Size(x), Size(y));
      SquareMono(s + 1, 256 * r);
      assert (256 * r) * (256 * r) == Unit * (r * r);
      assert (s + 1) * (s + 1) == s * s + 2 * s + 1;
      assert n * Unit <= s * s;
      assert n < r * r;
      assert n < 0x400_0000_0000 by { SquareMono(r, 0x1f_ffff); }
      assert false;
    }
  }

  lemma SideReaches(x: int, other: int, length: int)
    requires Within(x, 0x2000_0000) && other >= 0
    requires 0 <= length && length % 256 == 0
    requires x * x / Unit + other < 0x400_0000_0000 ==> IsRoot(length / 256, x * x / Unit + other)
    requires x * x / Unit + other >= 0x3ff_ffc0_0001 ==> length >= 0x1fff_ff00
    ensures Size(x) <= length + 256
  {
    var s, r := Size(x), length / 256;
    assert s * s == x * x;
    if s > length + 256 {
      assert s >= 256 * (r + 1) + 1;
      SquareMono(256 * (r + 1), s);
      assert (256 * (r + 1)) * (256 * (r + 1)) == Unit * ((r + 1) * (r + 1));
      assert s * s / Unit >= (r + 1) * (r + 1);
      assert false;
    }
  }

  // ---- the cue's length, for the controls ----

  lemma SideWithin(x: int, y: int, most: int)
    requires 0 <= most && x * x + y * y <= most * most
    ensures Within(x, most)
  {
    assert y * y >= 0;
    if Size(x) > most { SquareMono(most + 1, Size(x)); assert Size(x) * Size(x) == x * x; assert (most + 1) * (most + 1) == most * most + 2 * most + 1; }
  }

  lemma SquaresOver(X: int, n: int, x: int, L: int)
    requires 0 <= X && 0 < n && 0 <= x && 0 <= L
    ensures X * n <= x * L ==> (X * X) * (n * n) <= (x * x) * (L * L)
    ensures (X + 1) * n >= x * L ==> ((X + 1) * (X + 1)) * (n * n) >= (x * x) * (L * L)
  {
    assert (X * n) * (X * n) == (X * X) * (n * n);
    assert (x * L) * (x * L) == (x * x) * (L * L);
    assert ((X + 1) * n) * ((X + 1) * n) == ((X + 1) * (X + 1)) * (n * n);
    if X * n <= x * L { SquareMono(X * n, x * L); }
    if (X + 1) * n >= x * L { SquareMono(x * L, (X + 1) * n); }
  }

  // One side of it, squared: between its share and a share more.
  lemma OneSide(x: int, n: int, L: int)
    requires 0 < n && 0 <= L
    ensures var X := Size(Cut(x * L, n)); Cut(x * L, n) * Cut(x * L, n) == X * X && (X * X) * (n * n) <= (Size(x) * Size(x)) * (L * L) <= ((X + 1) * (X + 1)) * (n * n)
  {
    CutBounds(x * L, n);
    var c := Cut(x * L, n);
    var X := Size(c);
    assert Size(x * L) == Size(x) * L by { if x >= 0 { SignOfProduct(x, L); } else { SignOfProduct(-x, L); assert (-x) * L == -(x * L); } }
    SquaresOver(X, n, Size(x), L);
    assert c * c == X * X;
    hide Cut;
  }

  // (x, y) brought to 150 px, by its length n rounded down: from 149 to 151 px long.
  lemma BroughtTo150(x: int, y: int, n: int)
    requires 1024 <= n && IsRoot(n, x * x + y * y)
    ensures var L := 150 * Unit; var X, Y := Cut(x * L, n), Cut(y * L, n);
      Within(X, 151 * Unit) && Within(Y, 151 * Unit) && (149 * Unit) * (149 * Unit) <= X * X + Y * Y <= (151 * Unit) * (151 * Unit)
  {
    var L := 150 * Unit;
    var X, Y := Size(Cut(x * L, n)), Size(Cut(y * L, n));
    var a, b := Size(x), Size(y);
    OneSide(x, n, L); OneSide(y, n, L);
    assert a * a == x * x && b * b == y * y;
    assert n * n <= a * a + b * b < (n + 1) * (n + 1);
    hide Cut;
    Under(X, Y, a, b, n, L);
    Over(X, Y, a, b, n, L);
    SideWithin(X, Y, 151 * Unit); SideWithin(Y, X, 151 * Unit);
  }
  lemma Under(X: int, Y: int, a: int, b: int, n: int, L: int)
    requires 1024 <= n && L == 150 * Unit && a * a + b * b < (n + 1) * (n + 1) && (X * X) * (n * n) <= (a * a) * (L * L) && (Y * Y) * (n * n) <= (b * b) * (L * L)
    ensures X * X + Y * Y <= (151 * Unit) * (151 * Unit)
  {
    var s, m := X * X + Y * Y, n * n;
    assert s * m == (X * X) * m + (Y * Y) * m;
    assert (a * a + b * b) * (L * L) == (a * a) * (L * L) + (b * b) * (L * L);
    Mono(a * a + b * b, (n + 1) * (n + 1), L * L);
    assert 1024 * (n + 1) <= 1025 * n;
    SquareMono(1024 * (n + 1), 1025 * n);
    assert (1024 * (n + 1)) * (1024 * (n + 1)) == 1048576 * ((n + 1) * (n + 1)) && (1025 * n) * (1025 * n) == 1050625 * m;
    Mono(1048576 * ((n + 1) * (n + 1)), 1050625 * m, L * L);
    var k := (151 * Unit) * (151 * Unit);
    assert 1048576 * (s * m) <= 1050625 * m * (L * L);
    assert 1050625 * (L * L) <= 1048576 * k;
    Mono(1050625 * (L * L), 1048576 * k, m);
    assert 1050625 * (L * L) * m == 1050625 * m * (L * L);
    assert 1048576 * (s * m) <= 1048576 * k * m;
    assert 1048576 * k * m == 1048576 * (k * m);
    if s > k { Mono(k + 1, s, m); assert (k + 1) * m == k * m + m; assert m >= 1 by { SquareMono(1024, n); } assert false; }
  }
  lemma Over(X: int, Y: int, a: int, b: int, n: int, L: int)
    requires 1024 <= n && L == 150 * Unit && n * n <= a * a + b * b && 0 <= X && 0 <= Y && X * X + Y * Y <= (151 * Unit) * (151 * Unit)
    requires ((X + 1) * (X + 1)) * (n * n) >= (a * a) * (L * L) && ((Y + 1) * (Y + 1)) * (n * n) >= (b * b) * (L * L)
    ensures (149 * Unit) * (149 * Unit) <= X * X + Y * Y
  {
    var s, m := (X + 1) * (X + 1) + (Y + 1) * (Y + 1), n * n;
    assert s * m == ((X + 1) * (X + 1)) * m + ((Y + 1) * (Y + 1)) * m;
    assert (a * a + b * b) * (L * L) == (a * a) * (L * L) + (b * b) * (L * L);
    Mono(m, a * a + b * b, L * L);
    assert s * m >= (L * L) * m;
    if s < L * L { Mono(s + 1, L * L, m); assert (s + 1) * m == s * m + m; assert m >= 1 by { SquareMono(1024, n); } assert false; }
    SideWithin(X, Y, 151 * Unit); SideWithin(Y, X, 151 * Unit);
    assert (X + 1) * (X + 1) == X * X + 2 * X + 1 && (Y + 1) * (Y + 1) == Y * Y + 2 * Y + 1;
  }

  // The tip of the cue: `long` px along it, for a length n rounded down.
  lemma AlongIt(x: int, y: int, n: int, long: int)
    requires 1 <= n && IsRoot(n, x * x + y * y) && 0 <= long
    ensures Within(x, n) && Within(Cut(x * long, n), long)
  {
    assert y * y >= 0;
    if Size(x) > n { SquareMono(n + 1, Size(x)); assert Size(x) * Size(x) == x * x; }
    Mono(Size(x), n, long);
    assert Size(x * long) == Size(x) * long by { SignOfProduct(x, long); if x < 0 { assert (-x) * long == -(x * long); } }
    CutWithin(x * long, n, long);
  }

  // The spin mark on the edge of its reach, each side cut towards the centre.
  lemma WithinReach(X: int, Y: int, x: int, y: int, square: int, reach: int)
    requires 0 < square == x * x + y * y && X * X * square <= reach * x * x && Y * Y * square <= reach * y * y
    ensures X * X + Y * Y <= reach
  {
    var s := X * X + Y * Y;
    assert s * square == X * X * square + Y * Y * square;
    assert reach * square == reach * x * x + reach * y * y;
    if s > reach { Mono(reach + 1, s, square); assert (reach + 1) * square == reach * square + square; assert false; }
  }

  lemma SeriesStep(square: int, part: int, rest: int)
    requires 0 <= square <= 0x2000_0000 && 2 <= part && 0 <= rest <= 0x4000_0000
    ensures 0 <= square * rest <= 0x800_0000_0000_0000 && 0 <= Cut(square * rest / 0x4000_0000, part) <= 0x1000_0000
  {
    ProductWithin(square, rest, 0x2000_0000, 0x4000_0000);
    Mono(0, square, rest);
    CutBounds(square * rest / 0x4000_0000, part);
    Mono(2, part, Cut(square * rest / 0x4000_0000, part));
  }
}
