include "Kernel.dfy"

// T41: a ball that moves along a cushion's line passes the tip of any jaw that ends on that line.
module TheTips {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Contacts
  import Cushions
  import CushionTables
  import Friction

  // Cushions 0 to 5 are the six long ones, 6 to 21 the jaws of the pockets. The end of a jaw, in pixels.
  predicate IsLong(k: int) { 0 <= k < 6 }
  predicate IsJaw(c: int) { 6 <= c < 22 }
  function Steps(c: int): int requires 0 <= c < 22 { CushionTables.AlongX(c) as int * CushionTables.AlongX(c) as int + CushionTables.AlongY(c) as int * CushionTables.AlongY(c) as int }
  function End(c: int, second: bool): (int, int) requires IsJaw(c) && Steps(c) > 0
  { if second then (CushionTables.FromX(c) as int + CushionTables.AlongX(c) as int * CushionTables.Length(c) as int / Steps(c), CushionTables.FromY(c) as int + CushionTables.AlongY(c) as int * CushionTables.Length(c) as int / Steps(c)) else (CushionTables.FromX(c) as int, CushionTables.FromY(c) as int) }
  // The line of a long cushion is upright (0 and 3) or level.
  predicate IsUpright(k: int) { k == 0 || k == 3 }
  predicate OnItsLine(k: int, x: int, y: int) requires IsLong(k) { if IsUpright(k) then x == CushionTables.FromX(k) as int else y == CushionTables.FromY(k) as int }
  predicate EndsOn(c: int, k: int) requires IsJaw(c) && IsLong(k) && Steps(c) > 0 { OnItsLine(k, End(c, false).0, End(c, false).1) || OnItsLine(k, End(c, true).0, End(c, true).1) }
  predicate Along(place: Vec, v: Vec, k: int) requires IsLong(k) { if IsUpright(k) then place.X == CushionTables.FromX(k) as int * 65536 && v.X == 0 else place.Y == CushionTables.FromY(k) as int * 65536 && v.Y == 0 }

  lemma JawsHaveLength() ensures forall c :: 6 <= c < 22 ==> Steps(c) > 0 {}
  // Each jaw ends on the line of a long cushion, but the four that are the back of a side pocket.
  lemma EveryTipIsOne(c: int) requires IsJaw(c) && c !in {10, 11, 16, 17} ensures Steps(c) > 0 && exists k :: 0 <= k < 6 && EndsOn(c, k)
  { JawsHaveLength(); if EndsOn(c, 0) {} else if EndsOn(c, 1) {} else if EndsOn(c, 3) {} else if EndsOn(c, 4) {} else { assert false; } }

  lemma T41_PassesTheTips(place: Vec, v: Vec, k: int, c: int)
    requires Cushions.Placed(place) && Friction.SoundVelocity(v) && IsLong(k) && IsJaw(c) && Steps(c) > 0 && EndsOn(c, k) && Along(place, v, k)
    ensures Cushions.TimeToCushion(place, v, c) == Contacts.Never
  {
    if IsUpright(k) { Upright(place, v, k, c); } else { Level(place, v, k, c); }
  }
  lemma Upright(place: Vec, v: Vec, k: int, c: int)
    requires Cushions.Placed(place) && Friction.SoundVelocity(v) && IsLong(k) && IsJaw(c) && Steps(c) > 0 && EndsOn(c, k) && Along(place, v, k) && IsUpright(k)
    ensures Cushions.TimeToCushion(place, v, c) == Contacts.Never
  { hide Cushions.TimeToCushion; if c == 6 { Jaw6U(place, v); return; } if c == 8 { Jaw8U(place, v); return; } if c == 13 { Jaw13U(place, v); return; } if c == 14 { Jaw14U(place, v); return; } assert false; }
  lemma Jaw6U(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.X == 45 * 65536 && v.X == 0 ensures Cushions.TimeToCushion(place, v, 6) == Contacts.Never { AtTheEnd(place, v, 6); }
  lemma Jaw8U(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.X == 45 * 65536 && v.X == 0 ensures Cushions.TimeToCushion(place, v, 8) == Contacts.Never { AtTheEnd(place, v, 8); }
  lemma Jaw13U(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.X == 503 * 65536 && v.X == 0 ensures Cushions.TimeToCushion(place, v, 13) == Contacts.Never {}
  lemma Jaw14U(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.X == 503 * 65536 && v.X == 0 ensures Cushions.TimeToCushion(place, v, 14) == Contacts.Never {}
  lemma Level(place: Vec, v: Vec, k: int, c: int)
    requires Cushions.Placed(place) && Friction.SoundVelocity(v) && IsLong(k) && IsJaw(c) && Steps(c) > 0 && EndsOn(c, k) && Along(place, v, k) && !IsUpright(k)
    ensures Cushions.TimeToCushion(place, v, c) == Contacts.Never
  { hide Cushions.TimeToCushion; if c == 7 { Jaw7L(place, v); return; } if c == 9 { Jaw9L(place, v); return; } if c == 12 { Jaw12L(place, v); return; } if c == 15 { Jaw15L(place, v); return; } if c == 18 { Jaw18L(place, v); return; } if c == 19 { Jaw19L(place, v); return; } if c == 20 { Jaw20L(place, v); return; } if c == 21 { Jaw21L(place, v); return; } assert false; }
  lemma Jaw7L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 45 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 7) == Contacts.Never 
  {
    AtTheEnd(place, v, 7);
    var closing, front, along := Cushions.Closing(v, 7), Cushions.InFront(place, 7), Cushions.Along(place, 7); var x, w, k: int := place.X - 43 * 65536, v.X, 10 * 65536;
    assert along == x + k && front == k - x && closing == w && Cushions.Going(v, 7) == w;
    if closing > 0 && 0 <= front <= closing { assert (x + k) * w + w * (k - x) == 2 * k * w; assert Cushions.CrossingAt(place, v, 7, closing, front) == Cushions.EndAt(7, closing); }
  }
  lemma Jaw9L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 253 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 9) == Contacts.Never 
  {
    AtTheEnd(place, v, 9);
    var closing, front, along := Cushions.Closing(v, 9), Cushions.InFront(place, 9), Cushions.Along(place, 9); var x, w, k: int := place.X - 43 * 65536, v.X, 10 * 65536;
    assert along == x + k && front == k - x && closing == w && Cushions.Going(v, 9) == w;
    if closing > 0 && 0 <= front <= closing { assert (x + k) * w + w * (k - x) == 2 * k * w; assert Cushions.CrossingAt(place, v, 9, closing, front) == Cushions.EndAt(9, closing); }
  }
  lemma Jaw12L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 253 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 12) == Contacts.Never {}
  lemma Jaw15L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 45 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 15) == Contacts.Never {}
  lemma Jaw18L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 253 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 18) == Contacts.Never { AtTheEnd(place, v, 18); }
  lemma Jaw19L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 253 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 19) == Contacts.Never { AtTheEnd(place, v, 19); }
  lemma Jaw20L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 45 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 20) == Contacts.Never { AtTheEnd(place, v, 20); }
  lemma Jaw21L(place: Vec, v: Vec) requires Cushions.Placed(place) && Friction.SoundVelocity(v) && place.Y == 45 * 65536 && v.Y == 0 ensures Cushions.TimeToCushion(place, v, 21) == Contacts.Never { AtTheEnd(place, v, 21); }
  // A ball that is a hair past the jaw's line is past its end by then; or else it crosses that line just there.
  lemma AtTheEnd(place: Vec, v: Vec, c: int)
    requires Cushions.Placed(place) && Friction.SoundVelocity(v) && IsJaw(c)
    ensures var closing, front, along := Cushions.Closing(v, c), Cushions.InFront(place, c), Cushions.Along(place, c);
      closing > 0 && front < 0 && along >= CushionTables.Length(c) * 65536 ==> along * closing >= CushionTables.Length(c) * 65536 * closing
  { var closing, along := Cushions.Closing(v, c), Cushions.Along(place, c); if closing > 0 && along >= CushionTables.Length(c) * 65536 { Mono(CushionTables.Length(c) * 65536, along, closing); } }
}
