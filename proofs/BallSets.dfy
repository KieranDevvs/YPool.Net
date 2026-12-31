include "Kernel.dfy"
// Sets of balls as the kernel keeps them, a bit each, are sets.
module BallSets {
  import opened CSharp
  import opened KernelTypes
  import BallSet

  opaque function SetOf(x: bv32): (balls: set<int>)
    ensures forall b | b in balls :: 0 <= b < 32
  {
    set b: int | 0 <= b < 32 && BallSet.Has(x, b)
  }

  lemma HasAnd(x: bv32, y: bv32, b: int)
    requires 0 <= b < 32
    ensures BallSet.Has(x & y, b) == (BallSet.Has(x, b) && BallSet.Has(y, b))
  { reveal BallSet.Has();
    if b == 0 { assert ((x & y) >> 0) & 1 == ((x >> 0) & 1) & ((y >> 0) & 1); BitCases((x >> 0) & 1); BitCases((y >> 0) & 1); }
    else if b == 1 { assert ((x & y) >> 1) & 1 == ((x >> 1) & 1) & ((y >> 1) & 1); BitCases((x >> 1) & 1); BitCases((y >> 1) & 1); }
    else if b == 2 { assert ((x & y) >> 2) & 1 == ((x >> 2) & 1) & ((y >> 2) & 1); BitCases((x >> 2) & 1); BitCases((y >> 2) & 1); }
    else if b == 3 { assert ((x & y) >> 3) & 1 == ((x >> 3) & 1) & ((y >> 3) & 1); BitCases((x >> 3) & 1); BitCases((y >> 3) & 1); }
    else if b == 4 { assert ((x & y) >> 4) & 1 == ((x >> 4) & 1) & ((y >> 4) & 1); BitCases((x >> 4) & 1); BitCases((y >> 4) & 1); }
    else if b == 5 { assert ((x & y) >> 5) & 1 == ((x >> 5) & 1) & ((y >> 5) & 1); BitCases((x >> 5) & 1); BitCases((y >> 5) & 1); }
    else if b == 6 { assert ((x & y) >> 6) & 1 == ((x >> 6) & 1) & ((y >> 6) & 1); BitCases((x >> 6) & 1); BitCases((y >> 6) & 1); }
    else if b == 7 { assert ((x & y) >> 7) & 1 == ((x >> 7) & 1) & ((y >> 7) & 1); BitCases((x >> 7) & 1); BitCases((y >> 7) & 1); }
    else if b == 8 { assert ((x & y) >> 8) & 1 == ((x >> 8) & 1) & ((y >> 8) & 1); BitCases((x >> 8) & 1); BitCases((y >> 8) & 1); }
    else if b == 9 { assert ((x & y) >> 9) & 1 == ((x >> 9) & 1) & ((y >> 9) & 1); BitCases((x >> 9) & 1); BitCases((y >> 9) & 1); }
    else if b == 10 { assert ((x & y) >> 10) & 1 == ((x >> 10) & 1) & ((y >> 10) & 1); BitCases((x >> 10) & 1); BitCases((y >> 10) & 1); }
    else if b == 11 { assert ((x & y) >> 11) & 1 == ((x >> 11) & 1) & ((y >> 11) & 1); BitCases((x >> 11) & 1); BitCases((y >> 11) & 1); }
    else if b == 12 { assert ((x & y) >> 12) & 1 == ((x >> 12) & 1) & ((y >> 12) & 1); BitCases((x >> 12) & 1); BitCases((y >> 12) & 1); }
    else if b == 13 { assert ((x & y) >> 13) & 1 == ((x >> 13) & 1) & ((y >> 13) & 1); BitCases((x >> 13) & 1); BitCases((y >> 13) & 1); }
    else if b == 14 { assert ((x & y) >> 14) & 1 == ((x >> 14) & 1) & ((y >> 14) & 1); BitCases((x >> 14) & 1); BitCases((y >> 14) & 1); }
    else if b == 15 { assert ((x & y) >> 15) & 1 == ((x >> 15) & 1) & ((y >> 15) & 1); BitCases((x >> 15) & 1); BitCases((y >> 15) & 1); }
    else if b == 16 { assert ((x & y) >> 16) & 1 == ((x >> 16) & 1) & ((y >> 16) & 1); BitCases((x >> 16) & 1); BitCases((y >> 16) & 1); }
    else if b == 17 { assert ((x & y) >> 17) & 1 == ((x >> 17) & 1) & ((y >> 17) & 1); BitCases((x >> 17) & 1); BitCases((y >> 17) & 1); }
    else if b == 18 { assert ((x & y) >> 18) & 1 == ((x >> 18) & 1) & ((y >> 18) & 1); BitCases((x >> 18) & 1); BitCases((y >> 18) & 1); }
    else if b == 19 { assert ((x & y) >> 19) & 1 == ((x >> 19) & 1) & ((y >> 19) & 1); BitCases((x >> 19) & 1); BitCases((y >> 19) & 1); }
    else if b == 20 { assert ((x & y) >> 20) & 1 == ((x >> 20) & 1) & ((y >> 20) & 1); BitCases((x >> 20) & 1); BitCases((y >> 20) & 1); }
    else if b == 21 { assert ((x & y) >> 21) & 1 == ((x >> 21) & 1) & ((y >> 21) & 1); BitCases((x >> 21) & 1); BitCases((y >> 21) & 1); }
    else if b == 22 { assert ((x & y) >> 22) & 1 == ((x >> 22) & 1) & ((y >> 22) & 1); BitCases((x >> 22) & 1); BitCases((y >> 22) & 1); }
    else if b == 23 { assert ((x & y) >> 23) & 1 == ((x >> 23) & 1) & ((y >> 23) & 1); BitCases((x >> 23) & 1); BitCases((y >> 23) & 1); }
    else if b == 24 { assert ((x & y) >> 24) & 1 == ((x >> 24) & 1) & ((y >> 24) & 1); BitCases((x >> 24) & 1); BitCases((y >> 24) & 1); }
    else if b == 25 { assert ((x & y) >> 25) & 1 == ((x >> 25) & 1) & ((y >> 25) & 1); BitCases((x >> 25) & 1); BitCases((y >> 25) & 1); }
    else if b == 26 { assert ((x & y) >> 26) & 1 == ((x >> 26) & 1) & ((y >> 26) & 1); BitCases((x >> 26) & 1); BitCases((y >> 26) & 1); }
    else if b == 27 { assert ((x & y) >> 27) & 1 == ((x >> 27) & 1) & ((y >> 27) & 1); BitCases((x >> 27) & 1); BitCases((y >> 27) & 1); }
    else if b == 28 { assert ((x & y) >> 28) & 1 == ((x >> 28) & 1) & ((y >> 28) & 1); BitCases((x >> 28) & 1); BitCases((y >> 28) & 1); }
    else if b == 29 { assert ((x & y) >> 29) & 1 == ((x >> 29) & 1) & ((y >> 29) & 1); BitCases((x >> 29) & 1); BitCases((y >> 29) & 1); }
    else if b == 30 { assert ((x & y) >> 30) & 1 == ((x >> 30) & 1) & ((y >> 30) & 1); BitCases((x >> 30) & 1); BitCases((y >> 30) & 1); }
    else if b == 31 { assert ((x & y) >> 31) & 1 == ((x >> 31) & 1) & ((y >> 31) & 1); BitCases((x >> 31) & 1); BitCases((y >> 31) & 1); }
  }
  lemma HasOr(x: bv32, y: bv32, b: int)
    requires 0 <= b < 32
    ensures BallSet.Has(x | y, b) == (BallSet.Has(x, b) || BallSet.Has(y, b))
  { reveal BallSet.Has();
    if b == 0 { assert ((x | y) >> 0) & 1 == ((x >> 0) & 1) | ((y >> 0) & 1); BitCases((x >> 0) & 1); BitCases((y >> 0) & 1); }
    else if b == 1 { assert ((x | y) >> 1) & 1 == ((x >> 1) & 1) | ((y >> 1) & 1); BitCases((x >> 1) & 1); BitCases((y >> 1) & 1); }
    else if b == 2 { assert ((x | y) >> 2) & 1 == ((x >> 2) & 1) | ((y >> 2) & 1); BitCases((x >> 2) & 1); BitCases((y >> 2) & 1); }
    else if b == 3 { assert ((x | y) >> 3) & 1 == ((x >> 3) & 1) | ((y >> 3) & 1); BitCases((x >> 3) & 1); BitCases((y >> 3) & 1); }
    else if b == 4 { assert ((x | y) >> 4) & 1 == ((x >> 4) & 1) | ((y >> 4) & 1); BitCases((x >> 4) & 1); BitCases((y >> 4) & 1); }
    else if b == 5 { assert ((x | y) >> 5) & 1 == ((x >> 5) & 1) | ((y >> 5) & 1); BitCases((x >> 5) & 1); BitCases((y >> 5) & 1); }
    else if b == 6 { assert ((x | y) >> 6) & 1 == ((x >> 6) & 1) | ((y >> 6) & 1); BitCases((x >> 6) & 1); BitCases((y >> 6) & 1); }
    else if b == 7 { assert ((x | y) >> 7) & 1 == ((x >> 7) & 1) | ((y >> 7) & 1); BitCases((x >> 7) & 1); BitCases((y >> 7) & 1); }
    else if b == 8 { assert ((x | y) >> 8) & 1 == ((x >> 8) & 1) | ((y >> 8) & 1); BitCases((x >> 8) & 1); BitCases((y >> 8) & 1); }
    else if b == 9 { assert ((x | y) >> 9) & 1 == ((x >> 9) & 1) | ((y >> 9) & 1); BitCases((x >> 9) & 1); BitCases((y >> 9) & 1); }
    else if b == 10 { assert ((x | y) >> 10) & 1 == ((x >> 10) & 1) | ((y >> 10) & 1); BitCases((x >> 10) & 1); BitCases((y >> 10) & 1); }
    else if b == 11 { assert ((x | y) >> 11) & 1 == ((x >> 11) & 1) | ((y >> 11) & 1); BitCases((x >> 11) & 1); BitCases((y >> 11) & 1); }
    else if b == 12 { assert ((x | y) >> 12) & 1 == ((x >> 12) & 1) | ((y >> 12) & 1); BitCases((x >> 12) & 1); BitCases((y >> 12) & 1); }
    else if b == 13 { assert ((x | y) >> 13) & 1 == ((x >> 13) & 1) | ((y >> 13) & 1); BitCases((x >> 13) & 1); BitCases((y >> 13) & 1); }
    else if b == 14 { assert ((x | y) >> 14) & 1 == ((x >> 14) & 1) | ((y >> 14) & 1); BitCases((x >> 14) & 1); BitCases((y >> 14) & 1); }
    else if b == 15 { assert ((x | y) >> 15) & 1 == ((x >> 15) & 1) | ((y >> 15) & 1); BitCases((x >> 15) & 1); BitCases((y >> 15) & 1); }
    else if b == 16 { assert ((x | y) >> 16) & 1 == ((x >> 16) & 1) | ((y >> 16) & 1); BitCases((x >> 16) & 1); BitCases((y >> 16) & 1); }
    else if b == 17 { assert ((x | y) >> 17) & 1 == ((x >> 17) & 1) | ((y >> 17) & 1); BitCases((x >> 17) & 1); BitCases((y >> 17) & 1); }
    else if b == 18 { assert ((x | y) >> 18) & 1 == ((x >> 18) & 1) | ((y >> 18) & 1); BitCases((x >> 18) & 1); BitCases((y >> 18) & 1); }
    else if b == 19 { assert ((x | y) >> 19) & 1 == ((x >> 19) & 1) | ((y >> 19) & 1); BitCases((x >> 19) & 1); BitCases((y >> 19) & 1); }
    else if b == 20 { assert ((x | y) >> 20) & 1 == ((x >> 20) & 1) | ((y >> 20) & 1); BitCases((x >> 20) & 1); BitCases((y >> 20) & 1); }
    else if b == 21 { assert ((x | y) >> 21) & 1 == ((x >> 21) & 1) | ((y >> 21) & 1); BitCases((x >> 21) & 1); BitCases((y >> 21) & 1); }
    else if b == 22 { assert ((x | y) >> 22) & 1 == ((x >> 22) & 1) | ((y >> 22) & 1); BitCases((x >> 22) & 1); BitCases((y >> 22) & 1); }
    else if b == 23 { assert ((x | y) >> 23) & 1 == ((x >> 23) & 1) | ((y >> 23) & 1); BitCases((x >> 23) & 1); BitCases((y >> 23) & 1); }
    else if b == 24 { assert ((x | y) >> 24) & 1 == ((x >> 24) & 1) | ((y >> 24) & 1); BitCases((x >> 24) & 1); BitCases((y >> 24) & 1); }
    else if b == 25 { assert ((x | y) >> 25) & 1 == ((x >> 25) & 1) | ((y >> 25) & 1); BitCases((x >> 25) & 1); BitCases((y >> 25) & 1); }
    else if b == 26 { assert ((x | y) >> 26) & 1 == ((x >> 26) & 1) | ((y >> 26) & 1); BitCases((x >> 26) & 1); BitCases((y >> 26) & 1); }
    else if b == 27 { assert ((x | y) >> 27) & 1 == ((x >> 27) & 1) | ((y >> 27) & 1); BitCases((x >> 27) & 1); BitCases((y >> 27) & 1); }
    else if b == 28 { assert ((x | y) >> 28) & 1 == ((x >> 28) & 1) | ((y >> 28) & 1); BitCases((x >> 28) & 1); BitCases((y >> 28) & 1); }
    else if b == 29 { assert ((x | y) >> 29) & 1 == ((x >> 29) & 1) | ((y >> 29) & 1); BitCases((x >> 29) & 1); BitCases((y >> 29) & 1); }
    else if b == 30 { assert ((x | y) >> 30) & 1 == ((x >> 30) & 1) | ((y >> 30) & 1); BitCases((x >> 30) & 1); BitCases((y >> 30) & 1); }
    else if b == 31 { assert ((x | y) >> 31) & 1 == ((x >> 31) & 1) | ((y >> 31) & 1); BitCases((x >> 31) & 1); BitCases((y >> 31) & 1); }
  }
  lemma HasNot(x: bv32, b: int)
    requires 0 <= b < 32
    ensures BallSet.Has(!x, b) == !BallSet.Has(x, b)
  { reveal BallSet.Has();
    if b == 0 { assert ((!x) >> 0) & 1 == 1 - ((x >> 0) & 1); BitCases((x >> 0) & 1); }
    else if b == 1 { assert ((!x) >> 1) & 1 == 1 - ((x >> 1) & 1); BitCases((x >> 1) & 1); }
    else if b == 2 { assert ((!x) >> 2) & 1 == 1 - ((x >> 2) & 1); BitCases((x >> 2) & 1); }
    else if b == 3 { assert ((!x) >> 3) & 1 == 1 - ((x >> 3) & 1); BitCases((x >> 3) & 1); }
    else if b == 4 { assert ((!x) >> 4) & 1 == 1 - ((x >> 4) & 1); BitCases((x >> 4) & 1); }
    else if b == 5 { assert ((!x) >> 5) & 1 == 1 - ((x >> 5) & 1); BitCases((x >> 5) & 1); }
    else if b == 6 { assert ((!x) >> 6) & 1 == 1 - ((x >> 6) & 1); BitCases((x >> 6) & 1); }
    else if b == 7 { assert ((!x) >> 7) & 1 == 1 - ((x >> 7) & 1); BitCases((x >> 7) & 1); }
    else if b == 8 { assert ((!x) >> 8) & 1 == 1 - ((x >> 8) & 1); BitCases((x >> 8) & 1); }
    else if b == 9 { assert ((!x) >> 9) & 1 == 1 - ((x >> 9) & 1); BitCases((x >> 9) & 1); }
    else if b == 10 { assert ((!x) >> 10) & 1 == 1 - ((x >> 10) & 1); BitCases((x >> 10) & 1); }
    else if b == 11 { assert ((!x) >> 11) & 1 == 1 - ((x >> 11) & 1); BitCases((x >> 11) & 1); }
    else if b == 12 { assert ((!x) >> 12) & 1 == 1 - ((x >> 12) & 1); BitCases((x >> 12) & 1); }
    else if b == 13 { assert ((!x) >> 13) & 1 == 1 - ((x >> 13) & 1); BitCases((x >> 13) & 1); }
    else if b == 14 { assert ((!x) >> 14) & 1 == 1 - ((x >> 14) & 1); BitCases((x >> 14) & 1); }
    else if b == 15 { assert ((!x) >> 15) & 1 == 1 - ((x >> 15) & 1); BitCases((x >> 15) & 1); }
    else if b == 16 { assert ((!x) >> 16) & 1 == 1 - ((x >> 16) & 1); BitCases((x >> 16) & 1); }
    else if b == 17 { assert ((!x) >> 17) & 1 == 1 - ((x >> 17) & 1); BitCases((x >> 17) & 1); }
    else if b == 18 { assert ((!x) >> 18) & 1 == 1 - ((x >> 18) & 1); BitCases((x >> 18) & 1); }
    else if b == 19 { assert ((!x) >> 19) & 1 == 1 - ((x >> 19) & 1); BitCases((x >> 19) & 1); }
    else if b == 20 { assert ((!x) >> 20) & 1 == 1 - ((x >> 20) & 1); BitCases((x >> 20) & 1); }
    else if b == 21 { assert ((!x) >> 21) & 1 == 1 - ((x >> 21) & 1); BitCases((x >> 21) & 1); }
    else if b == 22 { assert ((!x) >> 22) & 1 == 1 - ((x >> 22) & 1); BitCases((x >> 22) & 1); }
    else if b == 23 { assert ((!x) >> 23) & 1 == 1 - ((x >> 23) & 1); BitCases((x >> 23) & 1); }
    else if b == 24 { assert ((!x) >> 24) & 1 == 1 - ((x >> 24) & 1); BitCases((x >> 24) & 1); }
    else if b == 25 { assert ((!x) >> 25) & 1 == 1 - ((x >> 25) & 1); BitCases((x >> 25) & 1); }
    else if b == 26 { assert ((!x) >> 26) & 1 == 1 - ((x >> 26) & 1); BitCases((x >> 26) & 1); }
    else if b == 27 { assert ((!x) >> 27) & 1 == 1 - ((x >> 27) & 1); BitCases((x >> 27) & 1); }
    else if b == 28 { assert ((!x) >> 28) & 1 == 1 - ((x >> 28) & 1); BitCases((x >> 28) & 1); }
    else if b == 29 { assert ((!x) >> 29) & 1 == 1 - ((x >> 29) & 1); BitCases((x >> 29) & 1); }
    else if b == 30 { assert ((!x) >> 30) & 1 == 1 - ((x >> 30) & 1); BitCases((x >> 30) & 1); }
    else if b == 31 { assert ((!x) >> 31) & 1 == 1 - ((x >> 31) & 1); BitCases((x >> 31) & 1); }
  }
  lemma BitCases(x: bv32) requires x & 0xFFFF_FFFE == 0 ensures x == 0 || x == 1 {}
  lemma HasNone(b: int) requires 0 <= b < 32 ensures !BallSet.Has(0, b)
  { reveal BallSet.Has();
    if b == 0 { assert (0 as bv32) >> 0 == 0; }
    else if b == 1 { assert (0 as bv32) >> 1 == 0; }
    else if b == 2 { assert (0 as bv32) >> 2 == 0; }
    else if b == 3 { assert (0 as bv32) >> 3 == 0; }
    else if b == 4 { assert (0 as bv32) >> 4 == 0; }
    else if b == 5 { assert (0 as bv32) >> 5 == 0; }
    else if b == 6 { assert (0 as bv32) >> 6 == 0; }
    else if b == 7 { assert (0 as bv32) >> 7 == 0; }
    else if b == 8 { assert (0 as bv32) >> 8 == 0; }
    else if b == 9 { assert (0 as bv32) >> 9 == 0; }
    else if b == 10 { assert (0 as bv32) >> 10 == 0; }
    else if b == 11 { assert (0 as bv32) >> 11 == 0; }
    else if b == 12 { assert (0 as bv32) >> 12 == 0; }
    else if b == 13 { assert (0 as bv32) >> 13 == 0; }
    else if b == 14 { assert (0 as bv32) >> 14 == 0; }
    else if b == 15 { assert (0 as bv32) >> 15 == 0; }
    else if b == 16 { assert (0 as bv32) >> 16 == 0; }
    else if b == 17 { assert (0 as bv32) >> 17 == 0; }
    else if b == 18 { assert (0 as bv32) >> 18 == 0; }
    else if b == 19 { assert (0 as bv32) >> 19 == 0; }
    else if b == 20 { assert (0 as bv32) >> 20 == 0; }
    else if b == 21 { assert (0 as bv32) >> 21 == 0; }
    else if b == 22 { assert (0 as bv32) >> 22 == 0; }
    else if b == 23 { assert (0 as bv32) >> 23 == 0; }
    else if b == 24 { assert (0 as bv32) >> 24 == 0; }
    else if b == 25 { assert (0 as bv32) >> 25 == 0; }
    else if b == 26 { assert (0 as bv32) >> 26 == 0; }
    else if b == 27 { assert (0 as bv32) >> 27 == 0; }
    else if b == 28 { assert (0 as bv32) >> 28 == 0; }
    else if b == 29 { assert (0 as bv32) >> 29 == 0; }
    else if b == 30 { assert (0 as bv32) >> 30 == 0; }
    else if b == 31 { assert (0 as bv32) >> 31 == 0; }
  }
  lemma NoBits(x: bv32)
    requires forall b | 0 <= b < 32 :: !BallSet.Has(x, b)
    ensures x == 0
  { reveal BallSet.Has();
    assert !BallSet.Has(x, 0); assert (x >> 0) & 1 == 0;
    assert !BallSet.Has(x, 1); assert (x >> 1) & 1 == 0;
    assert !BallSet.Has(x, 2); assert (x >> 2) & 1 == 0;
    assert !BallSet.Has(x, 3); assert (x >> 3) & 1 == 0;
    assert !BallSet.Has(x, 4); assert (x >> 4) & 1 == 0;
    assert !BallSet.Has(x, 5); assert (x >> 5) & 1 == 0;
    assert !BallSet.Has(x, 6); assert (x >> 6) & 1 == 0;
    assert !BallSet.Has(x, 7); assert (x >> 7) & 1 == 0;
    assert !BallSet.Has(x, 8); assert (x >> 8) & 1 == 0;
    assert !BallSet.Has(x, 9); assert (x >> 9) & 1 == 0;
    assert !BallSet.Has(x, 10); assert (x >> 10) & 1 == 0;
    assert !BallSet.Has(x, 11); assert (x >> 11) & 1 == 0;
    assert !BallSet.Has(x, 12); assert (x >> 12) & 1 == 0;
    assert !BallSet.Has(x, 13); assert (x >> 13) & 1 == 0;
    assert !BallSet.Has(x, 14); assert (x >> 14) & 1 == 0;
    assert !BallSet.Has(x, 15); assert (x >> 15) & 1 == 0;
    assert !BallSet.Has(x, 16); assert (x >> 16) & 1 == 0;
    assert !BallSet.Has(x, 17); assert (x >> 17) & 1 == 0;
    assert !BallSet.Has(x, 18); assert (x >> 18) & 1 == 0;
    assert !BallSet.Has(x, 19); assert (x >> 19) & 1 == 0;
    assert !BallSet.Has(x, 20); assert (x >> 20) & 1 == 0;
    assert !BallSet.Has(x, 21); assert (x >> 21) & 1 == 0;
    assert !BallSet.Has(x, 22); assert (x >> 22) & 1 == 0;
    assert !BallSet.Has(x, 23); assert (x >> 23) & 1 == 0;
    assert !BallSet.Has(x, 24); assert (x >> 24) & 1 == 0;
    assert !BallSet.Has(x, 25); assert (x >> 25) & 1 == 0;
    assert !BallSet.Has(x, 26); assert (x >> 26) & 1 == 0;
    assert !BallSet.Has(x, 27); assert (x >> 27) & 1 == 0;
    assert !BallSet.Has(x, 28); assert (x >> 28) & 1 == 0;
    assert !BallSet.Has(x, 29); assert (x >> 29) & 1 == 0;
    assert !BallSet.Has(x, 30); assert (x >> 30) & 1 == 0;
    assert !BallSet.Has(x, 31); assert (x >> 31) & 1 == 0;
  }
  // One ball alone.
  lemma One(k: int, b: int)
    requires 0 <= k < 32 && 0 <= b < 32
    ensures BallSet.Has((1 as bv32) << k, b) == (b == k)
  { reveal BallSet.Has();
    OneBits(k as bv32, b as bv32);
  }
  lemma OneBits(k: bv32, b: bv32)
    requires k < 32 && b < 32
    ensures (((1 as bv32) << k) >> b) & 1 == (if k == b then 1 else 0)
  {}

  lemma HasXor(x: bv32, y: bv32, b: int)
    requires 0 <= b < 32
    ensures BallSet.Has(x ^ y, b) == (BallSet.Has(x, b) != BallSet.Has(y, b))
  { reveal BallSet.Has();
    if b == 0 { assert ((x ^ y) >> 0) & 1 == ((x >> 0) & 1) ^ ((y >> 0) & 1); BitCases((x >> 0) & 1); BitCases((y >> 0) & 1); }
    else if b == 1 { assert ((x ^ y) >> 1) & 1 == ((x >> 1) & 1) ^ ((y >> 1) & 1); BitCases((x >> 1) & 1); BitCases((y >> 1) & 1); }
    else if b == 2 { assert ((x ^ y) >> 2) & 1 == ((x >> 2) & 1) ^ ((y >> 2) & 1); BitCases((x >> 2) & 1); BitCases((y >> 2) & 1); }
    else if b == 3 { assert ((x ^ y) >> 3) & 1 == ((x >> 3) & 1) ^ ((y >> 3) & 1); BitCases((x >> 3) & 1); BitCases((y >> 3) & 1); }
    else if b == 4 { assert ((x ^ y) >> 4) & 1 == ((x >> 4) & 1) ^ ((y >> 4) & 1); BitCases((x >> 4) & 1); BitCases((y >> 4) & 1); }
    else if b == 5 { assert ((x ^ y) >> 5) & 1 == ((x >> 5) & 1) ^ ((y >> 5) & 1); BitCases((x >> 5) & 1); BitCases((y >> 5) & 1); }
    else if b == 6 { assert ((x ^ y) >> 6) & 1 == ((x >> 6) & 1) ^ ((y >> 6) & 1); BitCases((x >> 6) & 1); BitCases((y >> 6) & 1); }
    else if b == 7 { assert ((x ^ y) >> 7) & 1 == ((x >> 7) & 1) ^ ((y >> 7) & 1); BitCases((x >> 7) & 1); BitCases((y >> 7) & 1); }
    else if b == 8 { assert ((x ^ y) >> 8) & 1 == ((x >> 8) & 1) ^ ((y >> 8) & 1); BitCases((x >> 8) & 1); BitCases((y >> 8) & 1); }
    else if b == 9 { assert ((x ^ y) >> 9) & 1 == ((x >> 9) & 1) ^ ((y >> 9) & 1); BitCases((x >> 9) & 1); BitCases((y >> 9) & 1); }
    else if b == 10 { assert ((x ^ y) >> 10) & 1 == ((x >> 10) & 1) ^ ((y >> 10) & 1); BitCases((x >> 10) & 1); BitCases((y >> 10) & 1); }
    else if b == 11 { assert ((x ^ y) >> 11) & 1 == ((x >> 11) & 1) ^ ((y >> 11) & 1); BitCases((x >> 11) & 1); BitCases((y >> 11) & 1); }
    else if b == 12 { assert ((x ^ y) >> 12) & 1 == ((x >> 12) & 1) ^ ((y >> 12) & 1); BitCases((x >> 12) & 1); BitCases((y >> 12) & 1); }
    else if b == 13 { assert ((x ^ y) >> 13) & 1 == ((x >> 13) & 1) ^ ((y >> 13) & 1); BitCases((x >> 13) & 1); BitCases((y >> 13) & 1); }
    else if b == 14 { assert ((x ^ y) >> 14) & 1 == ((x >> 14) & 1) ^ ((y >> 14) & 1); BitCases((x >> 14) & 1); BitCases((y >> 14) & 1); }
    else if b == 15 { assert ((x ^ y) >> 15) & 1 == ((x >> 15) & 1) ^ ((y >> 15) & 1); BitCases((x >> 15) & 1); BitCases((y >> 15) & 1); }
    else if b == 16 { assert ((x ^ y) >> 16) & 1 == ((x >> 16) & 1) ^ ((y >> 16) & 1); BitCases((x >> 16) & 1); BitCases((y >> 16) & 1); }
    else if b == 17 { assert ((x ^ y) >> 17) & 1 == ((x >> 17) & 1) ^ ((y >> 17) & 1); BitCases((x >> 17) & 1); BitCases((y >> 17) & 1); }
    else if b == 18 { assert ((x ^ y) >> 18) & 1 == ((x >> 18) & 1) ^ ((y >> 18) & 1); BitCases((x >> 18) & 1); BitCases((y >> 18) & 1); }
    else if b == 19 { assert ((x ^ y) >> 19) & 1 == ((x >> 19) & 1) ^ ((y >> 19) & 1); BitCases((x >> 19) & 1); BitCases((y >> 19) & 1); }
    else if b == 20 { assert ((x ^ y) >> 20) & 1 == ((x >> 20) & 1) ^ ((y >> 20) & 1); BitCases((x >> 20) & 1); BitCases((y >> 20) & 1); }
    else if b == 21 { assert ((x ^ y) >> 21) & 1 == ((x >> 21) & 1) ^ ((y >> 21) & 1); BitCases((x >> 21) & 1); BitCases((y >> 21) & 1); }
    else if b == 22 { assert ((x ^ y) >> 22) & 1 == ((x >> 22) & 1) ^ ((y >> 22) & 1); BitCases((x >> 22) & 1); BitCases((y >> 22) & 1); }
    else if b == 23 { assert ((x ^ y) >> 23) & 1 == ((x >> 23) & 1) ^ ((y >> 23) & 1); BitCases((x >> 23) & 1); BitCases((y >> 23) & 1); }
    else if b == 24 { assert ((x ^ y) >> 24) & 1 == ((x >> 24) & 1) ^ ((y >> 24) & 1); BitCases((x >> 24) & 1); BitCases((y >> 24) & 1); }
    else if b == 25 { assert ((x ^ y) >> 25) & 1 == ((x >> 25) & 1) ^ ((y >> 25) & 1); BitCases((x >> 25) & 1); BitCases((y >> 25) & 1); }
    else if b == 26 { assert ((x ^ y) >> 26) & 1 == ((x >> 26) & 1) ^ ((y >> 26) & 1); BitCases((x >> 26) & 1); BitCases((y >> 26) & 1); }
    else if b == 27 { assert ((x ^ y) >> 27) & 1 == ((x >> 27) & 1) ^ ((y >> 27) & 1); BitCases((x >> 27) & 1); BitCases((y >> 27) & 1); }
    else if b == 28 { assert ((x ^ y) >> 28) & 1 == ((x >> 28) & 1) ^ ((y >> 28) & 1); BitCases((x >> 28) & 1); BitCases((y >> 28) & 1); }
    else if b == 29 { assert ((x ^ y) >> 29) & 1 == ((x >> 29) & 1) ^ ((y >> 29) & 1); BitCases((x >> 29) & 1); BitCases((y >> 29) & 1); }
    else if b == 30 { assert ((x ^ y) >> 30) & 1 == ((x >> 30) & 1) ^ ((y >> 30) & 1); BitCases((x >> 30) & 1); BitCases((y >> 30) & 1); }
    else if b == 31 { assert ((x ^ y) >> 31) & 1 == ((x >> 31) & 1) ^ ((y >> 31) & 1); BitCases((x >> 31) & 1); BitCases((y >> 31) & 1); }
  }

  // The same balls, the same bits.
  lemma SameBits(x: bv32, y: bv32)
    requires forall b | 0 <= b < 32 :: BallSet.Has(x, b) == BallSet.Has(y, b)
    ensures x == y
  {
    var z := x ^ y;
    forall b | 0 <= b < 32 ensures !BallSet.Has(z, b) { HasXor(x, y, b); }
    NoBits(z);
  }

  // ---- What the kernel's set operations do ----
  lemma SetBoth(x: bv32, y: bv32) ensures SetOf(BallSet.Both(x, y)) == SetOf(x) * SetOf(y)
  { reveal SetOf(); forall b | 0 <= b < 32 ensures b in SetOf(BallSet.Both(x, y)) <==> b in SetOf(x) && b in SetOf(y) { HasBoth(x, y, b); } }
  lemma HasBoth(x: bv32, y: bv32, b: int) requires 0 <= b < 32 ensures BallSet.Has(BallSet.Both(x, y), b) == (BallSet.Has(x, b) && BallSet.Has(y, b))
  { reveal BallSet.Both(); HasAnd(x, y, b); }
  lemma SetEither(x: bv32, y: bv32) ensures SetOf(BallSet.Either(x, y)) == SetOf(x) + SetOf(y)
  { reveal SetOf(); forall b | 0 <= b < 32 ensures b in SetOf(BallSet.Either(x, y)) <==> b in SetOf(x) || b in SetOf(y) { HasEither(x, y, b); } }
  lemma HasEither(x: bv32, y: bv32, b: int) requires 0 <= b < 32 ensures BallSet.Has(BallSet.Either(x, y), b) == (BallSet.Has(x, b) || BallSet.Has(y, b))
  { reveal BallSet.Either(); HasOr(x, y, b); }
  lemma SetWithout(x: bv32, y: bv32) ensures SetOf(BallSet.Without(x, y)) == SetOf(x) - SetOf(y)
  { reveal SetOf(); forall b | 0 <= b < 32 ensures b in SetOf(BallSet.Without(x, y)) <==> b in SetOf(x) && b !in SetOf(y) { HasWithout(x, y, b); } }
  lemma HasWithout(x: bv32, y: bv32, b: int) requires 0 <= b < 32 ensures BallSet.Has(BallSet.Without(x, y), b) == (BallSet.Has(x, b) && !BallSet.Has(y, b))
  {
    reveal BallSet.Without(); reveal BallSet.Has();
    BitCases((BallSet.Without(x, y) >> b) & 1); BitCases((x >> b) & 1); BitCases((y >> b) & 1);
    WithoutBits(x, y, b as bv32);
  }
  lemma WithoutBits(x: bv32, y: bv32, b: bv32)
    requires b < 32
    ensures ((x & !y) >> b) & 1 == 1 <==> (x >> b) & 1 == 1 && (y >> b) & 1 == 0
  {}
  lemma SetNone() ensures SetOf(BallSet.None) == {}
  { reveal SetOf(); forall b | 0 <= b < 32 ensures b !in SetOf(BallSet.None) { HasNone(b); } }
  lemma SetEmpty(x: bv32) ensures BallSet.IsEmpty(x) <==> SetOf(x) == {}
  {
    reveal SetOf(); reveal BallSet.IsEmpty(); SetNone();
    if SetOf(x) == {} { forall b | 0 <= b < 32 ensures !BallSet.Has(x, b) { assert b !in SetOf(x); } NoBits(x); }
  }
  lemma SetSame(x: bv32, y: bv32) ensures BallSet.Same(x, y) <==> SetOf(x) == SetOf(y)
  {
    reveal SetOf(); reveal BallSet.Same();
    if SetOf(x) == SetOf(y) {
      forall b | 0 <= b < 32 ensures BallSet.Has(x, b) == BallSet.Has(y, b) { assert b in SetOf(x) <==> b in SetOf(y); }
      SameBits(x, y);
    }
  }
  lemma SetMeet(x: bv32, y: bv32) ensures BallSet.Meet(x, y) <==> SetOf(x) * SetOf(y) != {}
  { SetBoth(x, y); SetEmpty(BallSet.Both(x, y)); }
  lemma SetOnly(k: int) requires 0 <= k < 32 ensures SetOf(BallSet.Only(k)) == {k}
  { reveal SetOf(); forall b | 0 <= b < 32 ensures b in SetOf(BallSet.Only(k)) <==> b == k { reveal BallSet.Only(); One(k, b); } }
  lemma SetHas(x: bv32, b: int) requires 0 <= b < 32 ensures BallSet.Has(x, b) <==> b in SetOf(x)
  { reveal SetOf(); }

  // The lowest of a set.
  lemma LowestBits(x: bv32, b: bv32, c: bv32)
    requires b < 32 && c < 32
    ensures ((x & (!x + 1)) >> b) & 1 == 1 && c < b ==> (x >> c) & 1 == 0
    ensures ((x & (!x + 1)) >> b) & 1 == 1 ==> (x >> b) & 1 == 1
  {}
  lemma LowestIs(x: bv32, b: bv32)
    requires b < 32 && (x >> b) & 1 == 1 && x & (((1 as bv32) << b) - 1) == 0
    ensures ((x & (!x + 1)) >> b) & 1 == 1
  {}
  lemma NoneBelow(x: bv32, b: int)
    requires 0 <= b < 32 && forall c | 0 <= c < b :: !BallSet.Has(x, c)
    ensures x & (((1 as bv32) << b) - 1) == 0
  {
    var y := x & (((1 as bv32) << b) - 1);
    forall c | 0 <= c < 32 ensures !BallSet.Has(y, c)
    {
      reveal BallSet.Has();
      Below(x, b as bv32, c as bv32);
      if c < b { assert !BallSet.Has(x, c); }
    }
    NoBits(y);
  }
  lemma Below(x: bv32, b: bv32, c: bv32)
    requires b < 32 && c < 32
    ensures c >= b ==> ((x & (((1 as bv32) << b) - 1)) >> c) & 1 == 0
    ensures ((x & (((1 as bv32) << b) - 1)) >> c) & 1 != 0 ==> (x >> c) & 1 != 0
  {}
  lemma HasLowest(x: bv32, b: int)
    requires 0 <= b < 32
    ensures BallSet.Has(BallSet.Lowest(x), b) <==> BallSet.Has(x, b) && (forall c | 0 <= c < b :: !BallSet.Has(x, c))
  {
    if BallSet.Has(BallSet.Lowest(x), b) {
      LowestInIt(x, b);
      forall c | 0 <= c < b ensures !BallSet.Has(x, c) { NoneLower(x, b, c); }
    }
    if BallSet.Has(x, b) && (forall c | 0 <= c < b :: !BallSet.Has(x, c)) { NoneBelow(x, b); FirstIsLowest(x, b); }
  }
  lemma LowestInIt(x: bv32, b: int)
    requires 0 <= b < 32 && BallSet.Has(BallSet.Lowest(x), b)
    ensures BallSet.Has(x, b)
  { reveal BallSet.Lowest(); reveal BallSet.Has(); BitCases((BallSet.Lowest(x) >> b) & 1); LowestBits(x, b as bv32, b as bv32); }
  lemma NoneLower(x: bv32, b: int, c: int)
    requires 0 <= c < b < 32 && BallSet.Has(BallSet.Lowest(x), b)
    ensures !BallSet.Has(x, c)
  { reveal BallSet.Lowest(); reveal BallSet.Has(); BitCases((BallSet.Lowest(x) >> b) & 1); LowestBits(x, b as bv32, c as bv32); }
  lemma FirstIsLowest(x: bv32, b: int)
    requires 0 <= b < 32 && BallSet.Has(x, b) && x & (((1 as bv32) << b) - 1) == 0
    ensures BallSet.Has(BallSet.Lowest(x), b)
  { reveal BallSet.Lowest(); reveal BallSet.Has(); BitCases((x >> b) & 1); LowestIs(x, b as bv32); }
  lemma SetLowest(x: bv32)
    ensures SetOf(BallSet.Lowest(x)) == set b | b in SetOf(x) && (forall c | c in SetOf(x) :: b <= c)
  {
    reveal SetOf();
    var all, low := SetOf(x), SetOf(BallSet.Lowest(x));
    forall b | 0 <= b < 32 ensures b in low <==> b in all && (forall c | c in all :: b <= c) {
      HasLowest(x, b);
      if b in all && (forall c | c in all :: b <= c) { forall c | 0 <= c < b ensures !BallSet.Has(x, c) { assert c !in all; } }
      if b in low { forall c | c in all ensures b <= c { if c < b { assert !BallSet.Has(x, c); } } }
    }
  }
}
