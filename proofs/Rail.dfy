include "Kernel.dfy"

// The rail (T17). Its order, and that no two balls on it overlap, are in the contracts of Rail itself (Orderly).
// Here: every potted ball lies in its place within a fixed time.

module OnTheRail {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import Rail

  // What a ball takes from one end of the rail to the other, and what lies between two balls.
  const Roll := 82
  const Between := 41

  // Everything lies in its place, and nothing waits, once `ticks` more ticks have gone by.
  ghost predicate DoneIn(rail: RailState, ticks: int) {
    Rail.Orderly(rail) && ticks >= 0
    && (rail.Waiting > 0 ==> Between * rail.Waiting - rail.Ticks + Roll <= ticks)
    && (forall i :: 0 <= i < rail.Out ==> Rests(rail.Line[i], i, ticks))
  }

  predicate Rests(ball: RailBall, i: int, ticks: int) { 470 - 20 * i - ball.X <= 5 * ticks }

  ghost predicate AllLie(rail: RailState) { rail.Waiting == 0 && 0 <= rail.Out <= Rail.Room && forall i :: 0 <= i < rail.Out ==> rail.Line[i].X as int == 470 - 20 * i }

  function Ticked(rail: RailState, ticks: nat): (result: RailState)
    requires Rail.Orderly(rail)
    ensures Rail.Orderly(result)
    decreases ticks
  { if ticks == 0 then rail else Ticked(Rail.Tick(rail), ticks - 1) }

  lemma OneTick(rail: RailState, ticks: int)
    requires DoneIn(rail, ticks) && ticks > 0
    ensures DoneIn(Rail.Tick(rail), ticks - 1)
  {
    var after := Rail.Tick(rail);
    assert Rail.Orderly(after);
    forall i | 0 <= i < after.Out ensures Rests(after.Line[i], i, ticks - 1) {
      if i < rail.Out { assert Rests(rail.Line[i], i, ticks) && Rail.InPlace(rail.Line[i], i); }
      else { assert after.Line[i].X == Rail.Start; }
    }
  }

  lemma InTime(rail: RailState, ticks: nat)
    requires DoneIn(rail, ticks)
    ensures AllLie(Ticked(rail, ticks))
    decreases ticks
  {
    if ticks > 0 { OneTick(rail, ticks); InTime(Rail.Tick(rail), ticks - 1); }
    else {
      forall i | 0 <= i < rail.Out ensures rail.Line[i].X as int == 470 - 20 * i { assert Rests(rail.Line[i], i, 0) && Rail.InPlace(rail.Line[i], i); }
    }
  }

  // The theorem: at most 41 ticks for each ball that waits, and 82 to roll. That is 738 ticks, eleven seconds, for all sixteen.
  lemma EveryBallArrives(rail: RailState)
    requires Rail.Orderly(rail)
    ensures AllLie(Ticked(rail, Between * rail.Waiting + Roll))
  {
    forall i | 0 <= i < rail.Out ensures Rests(rail.Line[i], i, Between * rail.Waiting + Roll) { assert Rail.InPlace(rail.Line[i], i); }
    InTime(rail, Between * rail.Waiting + Roll);
  }

  // Where they lie they stay, and no two are closer than a ball's width.
  lemma ThereTheyStay(rail: RailState)
    requires Rail.Orderly(rail) && AllLie(rail)
    ensures AllLie(Rail.Tick(rail)) && Rail.Tick(rail).Line == rail.Line && Rail.Tick(rail).Out == rail.Out
  {
    var after := Rail.Tick(rail);
    forall i | 0 <= i < Rail.Room ensures after.Line[i] == rail.Line[i] {
      if i < rail.Out { assert Rail.InPlace(rail.Line[i], i); }
    }
    assert after.Line == rail.Line;
  }

  // A ball taken off leaves the others lying in their places, closed up.
  lemma ClosedUpAtOnce(rail: RailState, number: int32)
    requires Rail.Orderly(rail) && AllLie(rail) && 0 <= number < rail.Out
    ensures AllLie(Rail.Without(rail, number))
  {
    var after := Rail.Without(rail, number);
    forall i | 0 <= i < after.Out ensures after.Line[i].X as int == 470 - 20 * i {
      assert after.Line[i] == Rail.Closed(rail.Line, number as int, rail.Out as int, i);
      assert rail.Line[i].X as int == 470 - 20 * i && rail.Line[i + 1].X as int == 470 - 20 * (i + 1);
    }
  }
}

// Which balls are on the rail, and in which order: just those that have dropped, each once, the one that dropped last going first
// of those that wait; and the same on every table that saw the same, or was told how it stood when it joined.
module WhoIsOnTheRail {
  import opened Arithmetic
  import opened CSharp
  import opened KernelTypes
  import opened OnTheRail
  import Rail
  import Table

  // The balls on the rail, first to last, then those that wait, the next to go first.
  ghost function Rolling(rail: RailState): seq<int> requires 0 <= rail.Out <= Rail.Room { seq(rail.Out, i requires 0 <= i < rail.Out => rail.Line[i].Ball as int) }
  ghost function Waiting(rail: RailState): seq<int> requires 0 <= rail.Waiting <= Rail.Room { seq(rail.Waiting, i requires 0 <= i < rail.Waiting => rail.Queue[rail.Waiting - 1 - i] as int) }
  ghost function Order(rail: RailState): seq<int> requires Rail.Orderly(rail) { Rolling(rail) + Waiting(rail) }

  ghost predicate Once(balls: seq<int>) { forall i, j :: 0 <= i < j < |balls| ==> balls[i] != balls[j] }
  ghost predicate InGame(balls: seq<int>) { forall b :: b in balls ==> 0 <= b < Rail.Room }
  // The rail has just the balls that have dropped, each once.
  ghost predicate Holds(rail: RailState, balls: Balls) requires Rail.Orderly(rail) { Once(Order(rail)) && InGame(Order(rail)) && forall b :: 0 <= b < Rail.Room ==> (b in Order(rail) <==> Rail.HasDropped(balls[b])) }

  function Without(balls: seq<int>, b: int): seq<int> { if balls == [] then [] else if balls[0] == b then balls[1..] else [balls[0]] + Without(balls[1..], b) }

  // ---- time and strikes change nothing in it ----

  lemma TickKeepsOrder(rail: RailState) requires Rail.Orderly(rail) ensures Order(Rail.Tick(rail)) == Order(rail)
  {
    var after := Rail.Tick(rail);
    if rail.Ticks >= Rail.Interval && rail.Waiting > 0 {
      assert Rolling(after) == Rolling(rail) + [rail.Queue[rail.Waiting - 1] as int];
      assert Waiting(rail) == [rail.Queue[rail.Waiting - 1] as int] + Waiting(after);
    } else { assert Rolling(after) == Rolling(rail) && Waiting(after) == Waiting(rail); }
  }
  lemma StrikeKeepsOrder(rail: RailState) requires Rail.Orderly(rail) ensures Order(Rail.Strike(rail)) == Order(rail) {}

  // ---- a ball drops, or comes off ----

  lemma AddsNext(rail: RailState, ball: int32)
    requires Rail.Orderly(rail) && rail.Out + rail.Waiting < Rail.Room
    ensures var after := Rail.Add(rail, ball); Rolling(after) == Rolling(rail) && Waiting(after) == [ball as int] + Waiting(rail)
  {}

  lemma TakenOut(balls: seq<int>, b: int, k: nat)
    requires k < |balls| && balls[k] == b && forall i :: 0 <= i < k ==> balls[i] != b
    ensures Without(balls, b) == balls[..k] + balls[k + 1..]
  { if k > 0 { TakenOut(balls[1..], b, k - 1); } }
  lemma NotThere(balls: seq<int>, b: int) requires b !in balls ensures Without(balls, b) == balls { if balls != [] { NotThere(balls[1..], b); } }
  lemma InTwo(a: seq<int>, c: seq<int>, b: int) ensures Without(a + c, b) == if b in a then Without(a, b) + c else a + Without(c, b)
  {
    if a == [] { assert a + c == c; } else { assert (a + c)[1..] == a[1..] + c; InTwo(a[1..], c, b); }
  }

  lemma TakesIt(rail: RailState, ball: int32)
    requires Rail.Orderly(rail) && Once(Order(rail))
    ensures Order(Rail.Take(rail, ball)) == Without(Order(rail), ball)
  {
    var number := Rail.NumberOf(rail, ball);
    var after := Rail.Take(rail, ball);
    InTwo(Rolling(rail), Waiting(rail), ball);
    if number < rail.Out {
      assert Rolling(rail)[number] == ball as int;
      TakenOut(Rolling(rail), ball, number);
      assert Rolling(after) == Rolling(rail)[..number] + Rolling(rail)[number + 1..] by {
        forall i | 0 <= i < after.Out ensures Rolling(after)[i] == (Rolling(rail)[..number] + Rolling(rail)[number + 1..])[i] { assert after.Line[i] == Rail.Closed(rail.Line, number as int, rail.Out as int, i); }
      }
      assert Waiting(after) == Waiting(rail);
    } else {
      assert ball as int !in Rolling(rail);
      var place := Rail.PlaceInQueue(rail, ball);
      if place < rail.Waiting {
        var k := rail.Waiting as int - 1 - place as int;
        assert Waiting(rail)[k] == ball as int;
        forall i | 0 <= i < k ensures Waiting(rail)[i] != ball as int { assert Order(rail)[rail.Out as int + i] == Waiting(rail)[i] && Order(rail)[rail.Out as int + k] == Waiting(rail)[k]; }
        TakenOut(Waiting(rail), ball, k);
        assert Waiting(after) == Waiting(rail)[..k] + Waiting(rail)[k + 1..] by {
          forall i | 0 <= i < after.Waiting ensures Waiting(after)[i] == (Waiting(rail)[..k] + Waiting(rail)[k + 1..])[i] {
            var at := rail.Waiting as int - 2 - i;
            assert after.Queue[at] == Rail.MovedUp(rail.Queue, place as int, rail.Waiting as int, at);
          }
        }
        assert Rolling(after) == Rolling(rail);
      } else {
        forall i | 0 <= i < |Waiting(rail)| ensures Waiting(rail)[i] != ball as int { }
        NotThere(Waiting(rail), ball);
      }
    }
  }

  lemma WithoutIs(balls: seq<int>, b: int) requires Once(balls) ensures var left := Without(balls, b); Once(left) && (forall x :: x in left <==> x in balls && x != b) && |left| <= |balls|
  {
    if balls != [] {
      var rest := balls[1..];
      assert Once(rest);
      WithoutIs(rest, b);
      assert balls == [balls[0]] + rest;
      assert balls[0] !in rest by { if balls[0] in rest { var j :| 0 <= j < |rest| && rest[j] == balls[0]; assert balls[j + 1] == balls[0]; } }
      if balls[0] != b { var left := Without(rest, b); OneMore(left, balls[0]); }
    }
  }
  lemma OneMore(balls: seq<int>, b: int) requires Once(balls) && b !in balls ensures Once([b] + balls) {}

  // Sixteen balls, one of which isn't there: at most fifteen are.
  lemma AreFew(balls: seq<int>, b: int) requires Once(balls) && InGame(balls) && b !in balls && 0 <= b < Rail.Room ensures |balls| < Rail.Room
  {
    var there := set x | x in balls;
    var all := UpTo(Rail.Room as int);
    AsMany(balls);
    assert there <= all - {b};
    Sixteen(Rail.Room as int);
    Fewer(there, all - {b});
  }
  lemma Fewer(a: set<int>, b: set<int>) requires a <= b ensures |a| <= |b| { if a != {} { var x :| x in a; Fewer(a - {x}, b - {x}); } }
  function UpTo(n: nat): (all: set<int>) ensures forall x :: x in all <==> 0 <= x < n { if n == 0 then {} else UpTo(n - 1) + {n - 1} }
  lemma Sixteen(n: nat) ensures |UpTo(n)| == n { if n > 0 { Sixteen(n - 1); } }
  lemma AsMany(balls: seq<int>) requires Once(balls) ensures |set x | x in balls| == |balls|
  {
    if balls != [] {
      var rest := balls[1..];
      AsMany(rest);
      assert balls == [balls[0]] + rest;
      assert balls[0] !in rest by { if balls[0] in rest { var j :| 0 <= j < |rest| && rest[j] == balls[0]; assert balls[j + 1] == balls[0]; } }
      assert (set x | x in balls) == (set x | x in rest) + {balls[0]};
    }
  }

  lemma AddedAt(a: seq<int>, c: seq<int>, b: int) requires Once(a + c) && b !in a + c ensures Once(a + ([b] + c)) && forall x :: x in a + ([b] + c) <==> x in a + c || x == b
  {
    var after := a + ([b] + c);
    forall i, j | 0 <= i < j < |after| ensures after[i] != after[j] {
      var f := (k: int) => if k < |a| then k else k - 1;
      if i != |a| && j != |a| { assert after[i] == (a + c)[f(i)] && after[j] == (a + c)[f(j)]; }
      else if i == |a| { assert after[j] == (a + c)[f(j)]; assert after[j] in a + c; } else { assert after[i] == (a + c)[f(i)]; assert after[i] in a + c; }
    }
  }

  // The balls in order that were there and still are, whatever joins them.
  function Those(balls: seq<int>, still: set<int>): seq<int> { if balls == [] then [] else (if balls[0] in still then [balls[0]] else []) + Those(balls[1..], still) }

  // What one ball does to the rail.
  function Followed(rail: RailState, ball: int32, had: bool, has: bool): RailState requires Rail.Orderly(rail) && 0 <= ball < Rail.Room { if had == has then rail else if has then Rail.Add(rail, ball) else Rail.Take(rail, ball) }

  lemma OneFollows(rail: RailState, ball: int32, had: bool, has: bool)
    requires Rail.Orderly(rail) && Once(Order(rail)) && InGame(Order(rail)) && 0 <= ball < Rail.Room && (ball as int in Order(rail) <==> had)
    ensures var after := Followed(rail, ball, had, has); Once(Order(after)) && InGame(Order(after)) && (ball as int in Order(after) <==> has) && forall b :: b != ball as int ==> (b in Order(after) <==> b in Order(rail))
    ensures var after := Followed(rail, ball, had, has); if had == has then after == rail else if has then Order(after) == Rolling(rail) + ([ball as int] + Waiting(rail)) else Order(after) == Without(Order(rail), ball)
  {
    if had != has {
      if has { AreFew(Order(rail), ball); AddsNext(rail, ball); AddedAt(Rolling(rail), Waiting(rail), ball); }
      else { TakesIt(rail, ball); WithoutIs(Order(rail), ball); }
    }
  }
  lemma FollowLoop(rail: RailState, before: Balls, after: Balls, ball: int32)
    requires Rail.Orderly(rail) && 0 <= ball <= Rail.Room && Once(Order(rail)) && InGame(Order(rail))
    requires forall b :: 0 <= b < Rail.Room ==> (b in Order(rail) <==> Rail.HasDropped(if b < ball then after[b] else before[b]))
    ensures Holds(Rail.Follow_Loop1(rail, before, after, ball), after)
    decreases Rail.Room - ball
  {
    if ball < Rail.Room {
      var had, has := Rail.HasDropped(before[ball]), Rail.HasDropped(after[ball]);
      OneFollows(rail, ball, had, has);
      hide Followed, Order;
      FollowLoop(Followed(rail, ball, had, has), before, after, ball + 1);
    }
  }
  // THE THEOREM: whatever happens to the balls, the rail has just those that have dropped, each once.
  lemma T17_JustThoseThatDropped(rail: RailState, before: Balls, after: Balls)
    requires Rail.Orderly(rail) && Holds(rail, before)
    ensures Holds(Rail.Follow(rail, before, after), after)
  { FollowLoop(rail, before, after, 0); }

  // ---- on every table ----

  // What moves a rail: a tick, a strike, or a change to the balls.
  datatype Happens = Ticks | Strikes | Changes(after: Balls)
  ghost function Then(rail: RailState, balls: Balls, what: Happens): (RailState, Balls) requires Rail.Orderly(rail)
  { match what case Ticks => (Rail.Tick(rail), balls) case Strikes => (Rail.Strike(rail), balls) case Changes(after) => (Rail.Follow(rail, balls, after), after) }
  ghost function Run(rail: RailState, balls: Balls, all: seq<Happens>): (result: (RailState, Balls)) requires Rail.Orderly(rail) ensures Rail.Orderly(result.0) decreases |all|
  { if all == [] then (rail, balls) else var (next, now) := Then(rail, balls, all[0]); Run(next, now, all[1..]) }

  // THE THEOREM: it stays so for as long as the table is open.
  lemma T17_AlwaysJustThose(rail: RailState, balls: Balls, all: seq<Happens>)
    requires Rail.Orderly(rail) && Holds(rail, balls)
    ensures var (end, now) := Run(rail, balls, all); Holds(end, now)
    decreases |all|
  {
    if all != [] {
      match all[0] { case Ticks => TickKeepsOrder(rail); case Strikes => StrikeKeepsOrder(rail); case Changes(after) => T17_JustThoseThatDropped(rail, balls, after); }
      var (next, now) := Then(rail, balls, all[0]);
      T17_AlwaysJustThose(next, now, all[1..]);
    }
  }
  // THE THEOREM: a player who joined halfway, and was told how the rail and the balls stood, sees what everyone sees.
  lemma T17_WheneverTheyJoined(rail: RailState, balls: Balls, before: seq<Happens>, since: seq<Happens>)
    requires Rail.Orderly(rail)
    ensures var (then_, those) := Run(rail, balls, before); Run(then_, those, since) == Run(rail, balls, before + since)
    decreases |before|
  {
    if before == [] { assert before + since == since; }
    else { var (next, now) := Then(rail, balls, before[0]); assert (before + since)[1..] == before[1..] + since; T17_WheneverTheyJoined(next, now, before[1..], since); }
  }
  // Nothing on it: no ball has dropped.
  lemma AnEmptyRail(rail: RailState, balls: Balls) requires rail.Out == 0 && rail.Waiting == 0 && 0 <= rail.Ticks <= Rail.Interval && (forall b :: 0 <= b < Rail.Room ==> !Rail.HasDropped(balls[b])) ensures Rail.Orderly(rail) && Holds(rail, balls) {}

  // One at a time: a tick lets out one ball at most, and the next no sooner than 41 ticks later.
  lemma T17_OneAtATime(rail: RailState) requires Rail.Orderly(rail) ensures var after := Rail.Tick(rail); (after.Out == rail.Out || (after.Out == rail.Out + 1 && rail.Ticks == Rail.Interval && after.Ticks == 0)) {}
  // Whatever else drops meanwhile, everything lies in its place eleven seconds after the last of them did: 738 ticks.
  lemma T17_WithinElevenSeconds(rail: RailState) requires Rail.Orderly(rail) ensures AllLie(Ticked(rail, 738))
  { EveryBallArrives(rail); var first := Between * rail.Waiting + Roll; Longer(rail, first, 738 - first); }
  lemma Longer(rail: RailState, first: nat, more: nat) requires Rail.Orderly(rail) && AllLie(Ticked(rail, first)) ensures AllLie(Ticked(rail, first + more)) decreases more
  { if more > 0 { Longer(rail, first, more - 1); OneLater(rail, first + more - 1); ThereTheyStay(Ticked(rail, first + more - 1)); } }
  lemma OneLater(rail: RailState, ticks: nat) requires Rail.Orderly(rail) ensures Ticked(rail, ticks + 1) == Rail.Tick(Ticked(rail, ticks)) decreases ticks { if ticks > 0 { OneLater(Rail.Tick(rail), ticks - 1); } }
}
