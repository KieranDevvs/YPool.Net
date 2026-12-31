include "Kernel.dfy"
include "BallSets.dfy"
include "TheRules.dfy"
// The game's code (Kernel.dfy, made from the C#) does exactly what the rules (TheRules.dfy) say, move by move.
module Scoring {
  import opened CSharp
  import opened KernelTypes
  import opened BallSets
  import BallSet
  import PoolRules
  import R = TheRules

  function AsColour(g: BallGroup): R.Colour requires g != BallGroup.None { if g == BallGroup.Solids then R.Solids else R.Stripes }
  function AsStage(p: RulesPhase): R.Stage
  {
    match p case Over => R.Over case Confirming => R.Confirming case Aiming => R.Aiming case Moving => R.Moving case ChoosingGroup => R.Choosing
  }
  function AsGroups(g: BallGroup): map<int, R.Colour>
  {
    if g == BallGroup.None then map[] else map[0 := AsColour(g), 1 := AsColour(PoolRules.OtherGroup(g))]
  }
  function AsOne(x: int): set<int> { if x < 0 then {} else {x} }
  function AsGame(s: RulesState): R.Game
  {
    R.Game(s.Kind == GameKind.NineBall, s.Training, AsStage(s.Phase), s.Turn, AsGroups(s.Group0), s.BallInHand, AsOne(s.CalledPocket),
           map[0 := s.Fouls0, 1 := s.Fouls1], SetOf(s.OnTable), s.Break, s.FoulBeforeChoice, AsOne(s.Winner))
  }
  function AsShot(s: Shot): R.Shot { R.Shot(AsOne(s.FirstHit), s.Cushion, SetOf(s.Potted), s.EightPocket, s.RackUntouched) }

  ghost predicate Valid(s: RulesState) { R.Legal(AsGame(s)) && s.CalledPocket >= -1 && s.Winner >= -1 }
  ghost predicate ValidShot(s: RulesState, shot: Shot) { -1 <= shot.FirstHit < 32 && R.LegalShot(AsGame(s), AsShot(shot)) }

  // ---- the sets the kernel names ----
  lemma Named()
    ensures SetOf(PoolRules.CueBallSet) == {R.CUE} && SetOf(PoolRules.EightBallSet) == {R.EIGHT} && SetOf(PoolRules.NineBallSet) == {R.NINE}
    ensures SetOf(PoolRules.SolidsSet) == R.SOLIDS && SetOf(PoolRules.StripesSet) == R.STRIPES && SetOf(PoolRules.ColouredSet) == R.SOLIDS + R.STRIPES
    ensures SetOf(PoolRules.EightBallRack) == R.Rack(false) && SetOf(PoolRules.NineBallRack) == R.Rack(true)
    ensures SetOf(BallSet.None) == {}
  {
    reveal SetOf(); SetNone();
    forall b | 0 <= b < 32 ensures b in SetOf(0x1) <==> b == 0 { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0x40) <==> b == 6 { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0x200) <==> b == 9 { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0x29AA) <==> b in R.SOLIDS { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0xD614) <==> b in R.STRIPES { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0xFFBE) <==> b in R.SOLIDS + R.STRIPES { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0xFFFF) <==> b in R.Rack(false) { ConstantBits(b); }
    forall b | 0 <= b < 32 ensures b in SetOf(0x3FF) <==> b in R.Rack(true) { ConstantBits(b); }
  }
  lemma ConstantBits(b: int)
    requires 0 <= b < 32
    ensures BallSet.Has(0x1, b) == (b == 0) && BallSet.Has(0x40, b) == (b == 6) && BallSet.Has(0x200, b) == (b == 9)
    ensures BallSet.Has(0x29AA, b) == (b in {1, 3, 5, 7, 8, 11, 13})
    ensures BallSet.Has(0xD614, b) == (b in {2, 4, 9, 10, 12, 14, 15})
    ensures BallSet.Has(0xFFBE, b) == (1 <= b < 16 && b != 6)
    ensures BallSet.Has(0xFFFF, b) == (b < 16)
    ensures BallSet.Has(0x3FF, b) == (b < 10)
  {
    reveal BallSet.Has();
    if b == 0 { assert (0x1 as bv32) >> 0 == 1; assert (0x40 as bv32) >> 0 == 64; assert (0x200 as bv32) >> 0 == 512; assert (0x29aa as bv32) >> 0 == 10666; assert (0xd614 as bv32) >> 0 == 54804; assert (0xffbe as bv32) >> 0 == 65470; assert (0xffff as bv32) >> 0 == 65535; assert (0x3ff as bv32) >> 0 == 1023; }
    else if b == 1 { assert (0x1 as bv32) >> 1 == 0; assert (0x40 as bv32) >> 1 == 32; assert (0x200 as bv32) >> 1 == 256; assert (0x29aa as bv32) >> 1 == 5333; assert (0xd614 as bv32) >> 1 == 27402; assert (0xffbe as bv32) >> 1 == 32735; assert (0xffff as bv32) >> 1 == 32767; assert (0x3ff as bv32) >> 1 == 511; }
    else if b == 2 { assert (0x1 as bv32) >> 2 == 0; assert (0x40 as bv32) >> 2 == 16; assert (0x200 as bv32) >> 2 == 128; assert (0x29aa as bv32) >> 2 == 2666; assert (0xd614 as bv32) >> 2 == 13701; assert (0xffbe as bv32) >> 2 == 16367; assert (0xffff as bv32) >> 2 == 16383; assert (0x3ff as bv32) >> 2 == 255; }
    else if b == 3 { assert (0x1 as bv32) >> 3 == 0; assert (0x40 as bv32) >> 3 == 8; assert (0x200 as bv32) >> 3 == 64; assert (0x29aa as bv32) >> 3 == 1333; assert (0xd614 as bv32) >> 3 == 6850; assert (0xffbe as bv32) >> 3 == 8183; assert (0xffff as bv32) >> 3 == 8191; assert (0x3ff as bv32) >> 3 == 127; }
    else if b == 4 { assert (0x1 as bv32) >> 4 == 0; assert (0x40 as bv32) >> 4 == 4; assert (0x200 as bv32) >> 4 == 32; assert (0x29aa as bv32) >> 4 == 666; assert (0xd614 as bv32) >> 4 == 3425; assert (0xffbe as bv32) >> 4 == 4091; assert (0xffff as bv32) >> 4 == 4095; assert (0x3ff as bv32) >> 4 == 63; }
    else if b == 5 { assert (0x1 as bv32) >> 5 == 0; assert (0x40 as bv32) >> 5 == 2; assert (0x200 as bv32) >> 5 == 16; assert (0x29aa as bv32) >> 5 == 333; assert (0xd614 as bv32) >> 5 == 1712; assert (0xffbe as bv32) >> 5 == 2045; assert (0xffff as bv32) >> 5 == 2047; assert (0x3ff as bv32) >> 5 == 31; }
    else if b == 6 { assert (0x1 as bv32) >> 6 == 0; assert (0x40 as bv32) >> 6 == 1; assert (0x200 as bv32) >> 6 == 8; assert (0x29aa as bv32) >> 6 == 166; assert (0xd614 as bv32) >> 6 == 856; assert (0xffbe as bv32) >> 6 == 1022; assert (0xffff as bv32) >> 6 == 1023; assert (0x3ff as bv32) >> 6 == 15; }
    else if b == 7 { assert (0x1 as bv32) >> 7 == 0; assert (0x40 as bv32) >> 7 == 0; assert (0x200 as bv32) >> 7 == 4; assert (0x29aa as bv32) >> 7 == 83; assert (0xd614 as bv32) >> 7 == 428; assert (0xffbe as bv32) >> 7 == 511; assert (0xffff as bv32) >> 7 == 511; assert (0x3ff as bv32) >> 7 == 7; }
    else if b == 8 { assert (0x1 as bv32) >> 8 == 0; assert (0x40 as bv32) >> 8 == 0; assert (0x200 as bv32) >> 8 == 2; assert (0x29aa as bv32) >> 8 == 41; assert (0xd614 as bv32) >> 8 == 214; assert (0xffbe as bv32) >> 8 == 255; assert (0xffff as bv32) >> 8 == 255; assert (0x3ff as bv32) >> 8 == 3; }
    else if b == 9 { assert (0x1 as bv32) >> 9 == 0; assert (0x40 as bv32) >> 9 == 0; assert (0x200 as bv32) >> 9 == 1; assert (0x29aa as bv32) >> 9 == 20; assert (0xd614 as bv32) >> 9 == 107; assert (0xffbe as bv32) >> 9 == 127; assert (0xffff as bv32) >> 9 == 127; assert (0x3ff as bv32) >> 9 == 1; }
    else if b == 10 { assert (0x1 as bv32) >> 10 == 0; assert (0x40 as bv32) >> 10 == 0; assert (0x200 as bv32) >> 10 == 0; assert (0x29aa as bv32) >> 10 == 10; assert (0xd614 as bv32) >> 10 == 53; assert (0xffbe as bv32) >> 10 == 63; assert (0xffff as bv32) >> 10 == 63; assert (0x3ff as bv32) >> 10 == 0; }
    else if b == 11 { assert (0x1 as bv32) >> 11 == 0; assert (0x40 as bv32) >> 11 == 0; assert (0x200 as bv32) >> 11 == 0; assert (0x29aa as bv32) >> 11 == 5; assert (0xd614 as bv32) >> 11 == 26; assert (0xffbe as bv32) >> 11 == 31; assert (0xffff as bv32) >> 11 == 31; assert (0x3ff as bv32) >> 11 == 0; }
    else if b == 12 { assert (0x1 as bv32) >> 12 == 0; assert (0x40 as bv32) >> 12 == 0; assert (0x200 as bv32) >> 12 == 0; assert (0x29aa as bv32) >> 12 == 2; assert (0xd614 as bv32) >> 12 == 13; assert (0xffbe as bv32) >> 12 == 15; assert (0xffff as bv32) >> 12 == 15; assert (0x3ff as bv32) >> 12 == 0; }
    else if b == 13 { assert (0x1 as bv32) >> 13 == 0; assert (0x40 as bv32) >> 13 == 0; assert (0x200 as bv32) >> 13 == 0; assert (0x29aa as bv32) >> 13 == 1; assert (0xd614 as bv32) >> 13 == 6; assert (0xffbe as bv32) >> 13 == 7; assert (0xffff as bv32) >> 13 == 7; assert (0x3ff as bv32) >> 13 == 0; }
    else if b == 14 { assert (0x1 as bv32) >> 14 == 0; assert (0x40 as bv32) >> 14 == 0; assert (0x200 as bv32) >> 14 == 0; assert (0x29aa as bv32) >> 14 == 0; assert (0xd614 as bv32) >> 14 == 3; assert (0xffbe as bv32) >> 14 == 3; assert (0xffff as bv32) >> 14 == 3; assert (0x3ff as bv32) >> 14 == 0; }
    else if b == 15 { assert (0x1 as bv32) >> 15 == 0; assert (0x40 as bv32) >> 15 == 0; assert (0x200 as bv32) >> 15 == 0; assert (0x29aa as bv32) >> 15 == 0; assert (0xd614 as bv32) >> 15 == 1; assert (0xffbe as bv32) >> 15 == 1; assert (0xffff as bv32) >> 15 == 1; assert (0x3ff as bv32) >> 15 == 0; }
    else if b == 16 { assert (0x1 as bv32) >> 16 == 0; assert (0x40 as bv32) >> 16 == 0; assert (0x200 as bv32) >> 16 == 0; assert (0x29aa as bv32) >> 16 == 0; assert (0xd614 as bv32) >> 16 == 0; assert (0xffbe as bv32) >> 16 == 0; assert (0xffff as bv32) >> 16 == 0; assert (0x3ff as bv32) >> 16 == 0; }
    else if b == 17 { assert (0x1 as bv32) >> 17 == 0; assert (0x40 as bv32) >> 17 == 0; assert (0x200 as bv32) >> 17 == 0; assert (0x29aa as bv32) >> 17 == 0; assert (0xd614 as bv32) >> 17 == 0; assert (0xffbe as bv32) >> 17 == 0; assert (0xffff as bv32) >> 17 == 0; assert (0x3ff as bv32) >> 17 == 0; }
    else if b == 18 { assert (0x1 as bv32) >> 18 == 0; assert (0x40 as bv32) >> 18 == 0; assert (0x200 as bv32) >> 18 == 0; assert (0x29aa as bv32) >> 18 == 0; assert (0xd614 as bv32) >> 18 == 0; assert (0xffbe as bv32) >> 18 == 0; assert (0xffff as bv32) >> 18 == 0; assert (0x3ff as bv32) >> 18 == 0; }
    else if b == 19 { assert (0x1 as bv32) >> 19 == 0; assert (0x40 as bv32) >> 19 == 0; assert (0x200 as bv32) >> 19 == 0; assert (0x29aa as bv32) >> 19 == 0; assert (0xd614 as bv32) >> 19 == 0; assert (0xffbe as bv32) >> 19 == 0; assert (0xffff as bv32) >> 19 == 0; assert (0x3ff as bv32) >> 19 == 0; }
    else if b == 20 { assert (0x1 as bv32) >> 20 == 0; assert (0x40 as bv32) >> 20 == 0; assert (0x200 as bv32) >> 20 == 0; assert (0x29aa as bv32) >> 20 == 0; assert (0xd614 as bv32) >> 20 == 0; assert (0xffbe as bv32) >> 20 == 0; assert (0xffff as bv32) >> 20 == 0; assert (0x3ff as bv32) >> 20 == 0; }
    else if b == 21 { assert (0x1 as bv32) >> 21 == 0; assert (0x40 as bv32) >> 21 == 0; assert (0x200 as bv32) >> 21 == 0; assert (0x29aa as bv32) >> 21 == 0; assert (0xd614 as bv32) >> 21 == 0; assert (0xffbe as bv32) >> 21 == 0; assert (0xffff as bv32) >> 21 == 0; assert (0x3ff as bv32) >> 21 == 0; }
    else if b == 22 { assert (0x1 as bv32) >> 22 == 0; assert (0x40 as bv32) >> 22 == 0; assert (0x200 as bv32) >> 22 == 0; assert (0x29aa as bv32) >> 22 == 0; assert (0xd614 as bv32) >> 22 == 0; assert (0xffbe as bv32) >> 22 == 0; assert (0xffff as bv32) >> 22 == 0; assert (0x3ff as bv32) >> 22 == 0; }
    else if b == 23 { assert (0x1 as bv32) >> 23 == 0; assert (0x40 as bv32) >> 23 == 0; assert (0x200 as bv32) >> 23 == 0; assert (0x29aa as bv32) >> 23 == 0; assert (0xd614 as bv32) >> 23 == 0; assert (0xffbe as bv32) >> 23 == 0; assert (0xffff as bv32) >> 23 == 0; assert (0x3ff as bv32) >> 23 == 0; }
    else if b == 24 { assert (0x1 as bv32) >> 24 == 0; assert (0x40 as bv32) >> 24 == 0; assert (0x200 as bv32) >> 24 == 0; assert (0x29aa as bv32) >> 24 == 0; assert (0xd614 as bv32) >> 24 == 0; assert (0xffbe as bv32) >> 24 == 0; assert (0xffff as bv32) >> 24 == 0; assert (0x3ff as bv32) >> 24 == 0; }
    else if b == 25 { assert (0x1 as bv32) >> 25 == 0; assert (0x40 as bv32) >> 25 == 0; assert (0x200 as bv32) >> 25 == 0; assert (0x29aa as bv32) >> 25 == 0; assert (0xd614 as bv32) >> 25 == 0; assert (0xffbe as bv32) >> 25 == 0; assert (0xffff as bv32) >> 25 == 0; assert (0x3ff as bv32) >> 25 == 0; }
    else if b == 26 { assert (0x1 as bv32) >> 26 == 0; assert (0x40 as bv32) >> 26 == 0; assert (0x200 as bv32) >> 26 == 0; assert (0x29aa as bv32) >> 26 == 0; assert (0xd614 as bv32) >> 26 == 0; assert (0xffbe as bv32) >> 26 == 0; assert (0xffff as bv32) >> 26 == 0; assert (0x3ff as bv32) >> 26 == 0; }
    else if b == 27 { assert (0x1 as bv32) >> 27 == 0; assert (0x40 as bv32) >> 27 == 0; assert (0x200 as bv32) >> 27 == 0; assert (0x29aa as bv32) >> 27 == 0; assert (0xd614 as bv32) >> 27 == 0; assert (0xffbe as bv32) >> 27 == 0; assert (0xffff as bv32) >> 27 == 0; assert (0x3ff as bv32) >> 27 == 0; }
    else if b == 28 { assert (0x1 as bv32) >> 28 == 0; assert (0x40 as bv32) >> 28 == 0; assert (0x200 as bv32) >> 28 == 0; assert (0x29aa as bv32) >> 28 == 0; assert (0xd614 as bv32) >> 28 == 0; assert (0xffbe as bv32) >> 28 == 0; assert (0xffff as bv32) >> 28 == 0; assert (0x3ff as bv32) >> 28 == 0; }
    else if b == 29 { assert (0x1 as bv32) >> 29 == 0; assert (0x40 as bv32) >> 29 == 0; assert (0x200 as bv32) >> 29 == 0; assert (0x29aa as bv32) >> 29 == 0; assert (0xd614 as bv32) >> 29 == 0; assert (0xffbe as bv32) >> 29 == 0; assert (0xffff as bv32) >> 29 == 0; assert (0x3ff as bv32) >> 29 == 0; }
    else if b == 30 { assert (0x1 as bv32) >> 30 == 0; assert (0x40 as bv32) >> 30 == 0; assert (0x200 as bv32) >> 30 == 0; assert (0x29aa as bv32) >> 30 == 0; assert (0xd614 as bv32) >> 30 == 0; assert (0xffbe as bv32) >> 30 == 0; assert (0xffff as bv32) >> 30 == 0; assert (0x3ff as bv32) >> 30 == 0; }
    else if b == 31 { assert (0x1 as bv32) >> 31 == 0; assert (0x40 as bv32) >> 31 == 0; assert (0x200 as bv32) >> 31 == 0; assert (0x29aa as bv32) >> 31 == 0; assert (0xd614 as bv32) >> 31 == 0; assert (0xffbe as bv32) >> 31 == 0; assert (0xffff as bv32) >> 31 == 0; assert (0x3ff as bv32) >> 31 == 0; }
  }
}
