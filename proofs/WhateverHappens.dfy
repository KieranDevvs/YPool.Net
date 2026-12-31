include "RulesOfSeats.dfy"
// What stays true of a table whatever happens there: who its host is (T43), what time alone can do to a game (T33 to T35),
// how a training game goes on (T38), and what stays allowed as time goes by (T45).
module WhateverHappens {
  import opened TheTable
  import opened TableReached
  import opened RulesOfTheTable
  import opened RulesOfEnding
  import R = TheRules
  import P = RulesOfPlay

  // ---- T43: "if they leave, whoever has been there longest takes over, or if nobody is there, the first to come in" ----

  // Those of them who are still there, in the same order.
  function Only(s: seq<Player>, stay: set<Player>): seq<Player> { if s == [] then [] else (if s[0] in stay then [s[0]] else []) + Only(s[1..], stay) }
  // Who should be host: whoever was, while they are there, or else whoever has been there longest.
  function Heir(host: set<Player>, there: seq<Player>): set<Player> { if host != {} && host <= People(there) then host else if there == [] then {} else {there[0]} }
  ghost predicate Thinner(t: Table, a: Table) { a.there == Only(t.there, People(a.there)) && a.host == Heir(t.host, a.there) }

  lemma OnlyIs(s: seq<Player>, stay: set<Player>)
    ensures People(Only(s, stay)) == People(s) * stay
    ensures People(s) <= stay ==> Only(s, stay) == s
  {
    if s != [] {
      assert s == [s[0]] + s[1..]; OnlyIs(s[1..], stay); assert People(s) == {s[0]} + People(s[1..]);
      var head := if s[0] in stay then [s[0]] else []; var rest := Only(s[1..], stay);
      forall p ensures p in head + rest <==> p in head || p in rest {}
      assert People(head + rest) == People(head) + People(rest);
      assert People(head) == {s[0]} * stay;
    }
  }
  lemma OnlyAgain(s: seq<Player>, a: set<Player>, b: set<Player>)
    requires b <= a
    ensures Only(Only(s, a), b) == Only(s, b)
  {
    if s != [] {
      OnlyAgain(s[1..], a, b);
      var rest := Only(s[1..], a);
      if s[0] in a { assert Only(s, a) == [s[0]] + rest; assert Only(s, a)[0] == s[0] && Only(s, a)[1..] == rest; assert Only(Only(s, a), b) == (if s[0] in b then [s[0]] else []) + Only(rest, b); }
      else { assert Only(s, a) == [] + rest == rest; assert s[0] !in b; assert Only(s, b) == [] + Only(s[1..], b); }
    }
  }
  lemma OnlySame(s: seq<Player>, a: set<Player>, b: set<Player>)
    requires People(s) * a == People(s) * b
    ensures Only(s, a) == Only(s, b)
  {
    if s != [] {
      assert s[0] in People(s);
      assert (s[0] in a) == (s[0] in People(s) * a) && (s[0] in b) == (s[0] in People(s) * b);
      assert (s[0] in a) == (s[0] in b);
      assert People(s[1..]) <= People(s);
      assert People(s[1..]) * a == People(s[1..]) * (People(s) * a);
      assert People(s[1..]) * b == People(s[1..]) * (People(s) * b);
      OnlySame(s[1..], a, b);
      assert Only(s, a) == (if s[0] in a then [s[0]] else []) + Only(s[1..], a);
      assert Only(s, b) == (if s[0] in b then [s[0]] else []) + Only(s[1..], b);
    } else { assert Only(s, a) == [] && Only(s, b) == []; }
  }
  lemma WithoutThins(s: seq<Player>, p: Player)
    requires NoneTwice(s)
    ensures Without(s, p) == Only(s, People(Without(s, p)))
  {
    WithoutIs(s, p);
    WithoutOnly(s, p);
    OnlySame(s, People(s) - {p}, People(Without(s, p)));
  }
  lemma WithoutOnly(s: seq<Player>, p: Player)
    requires NoneTwice(s)
    ensures Without(s, p) == Only(s, People(s) - {p})
  {
    if s != [] {
      assert s == [s[0]] + s[1..];
      assert s[0] !in s[1..];
      assert NoneTwice(s[1..]);
      if s[0] == p {
        assert People(s[1..]) <= People(s) - {p};
        OnlyIs(s[1..], People(s) - {p});
      } else {
        WithoutOnly(s[1..], p);
        assert People(s[1..]) * (People(s[1..]) - {p}) == People(s[1..]) * (People(s) - {p}) by { assert People(s) == {s[0]} + People(s[1..]); }
        OnlySame(s[1..], People(s[1..]) - {p}, People(s) - {p});
      }
    }
  }

  lemma SamePeople(t: Table, a: Table)
    requires PeopleFit(t) && a.there == t.there && a.host == t.host
    ensures Thinner(t, a)
  { OnlyIs(t.there, People(t.there)); }
  lemma OffThins(t: Table, p: Player)
    requires PeopleFit(t)
    ensures Thinner(t, TakenOff(t, p)) && NoneTwice(TakenOff(t, p).there)
  {
    if p !in t.there { SamePeople(t, t); return; }
    WithoutIs(t.there, p); WithoutThins(t.there, p);
    var h :| h in t.there && t.host == {h};
    var there := Without(t.there, p);
    if h != p { assert h in People(there); assert t.host <= People(there); } else { assert !(t.host <= People(there)); }
  }
  lemma ThinsTwice(a: Table, b: Table, c: Table)
    requires Thinner(a, b) && Thinner(b, c)
    ensures Thinner(a, c)
  {
    var B, C := People(b.there), People(c.there);
    OnlyIs(b.there, C); OnlyIs(a.there, B);
    assert C <= B;
    OnlyAgain(a.there, B, C);
    if c.there != [] && !(a.host != {} && a.host <= B) {
      assert b.there != [];
      if b.there[0] in C { assert c.there == [b.there[0]] + Only(b.there[1..], C); assert b.host <= C; }
    }
  }
  lemma FinishThins(t: Table, winner: set<int>)
    requires Reached(t) && Running(t)
    ensures Thinner(t, Finish(t, winner))
  {
    var ended := t.(play := None, last := Last(t.play.number, t.play.whose, t.play.first, t.play.struck, winner));
    assert Reached(ended);
    SamePeople(t, ended);
    var one := if 0 in t.play.asked && t.play.asked[0].toLeave then TakenOff(ended, t.play.whose[0]) else ended;
    if one != ended { OffThins(ended, t.play.whose[0]); TakenOffIs(ended, t.play.whose[0]); ThinsTwice(t, ended, one); }
    assert Reached(one);
    if 1 in t.play.asked && t.play.asked[1].toLeave { var two := TakenOff(one, t.play.whose[1]); OffThins(one, t.play.whose[1]); ThinsTwice(t, one, two); }
  }
  lemma StandsThins(t: Table, p: Player)
    requires Reached(t) && Seated(t, p)
    ensures Thinner(t, StandsUp(t, p))
  {
    var off := if Running(t) && t.play.game.stage == R.Confirming && SeatOf(t, p) !in t.play.confirmed then Finish(t, {}) else t;
    if off != t { FinishThins(t, {}); } else { SamePeople(t, t); }
  }
  lemma LeavesThins(t: Table, p: Player)
    requires Reached(t) && p in t.there
    ensures Thinner(t, Leaves(t, p))
  {
    var up := if Seated(t, p) then StandsUp(t, p) else t;
    if Seated(t, p) { StandsThins(t, p); StandsUpIs(t, p); } else { SamePeople(t, t); }
    OffThins(up, p);
    ThinsTwice(t, up, TakenOff(up, p));
  }
  lemma BootsThins(t: Table, p: Player, who: Player)
    requires Reached(t) && !Gone(t) && p in t.host && who != p && !(t.settings.rated && Confirmed(t))
    ensures Thinner(t, Boots(t, who))
  {
    var here := who in t.there;
    var off := t;
    SamePeople(t, t);
    if Running(t) && !Confirmed(t) && who in t.play.whose.Values { FinishIs(t, {}); FinishOnRecord(t, who, here); off := Finish(t, {}); FinishThins(t, {}); }
    assert Boots(t, who) == if here then TakenOff(Answered(OnRecord(off, who, here), who), who) else OnRecord(off, who, here);
    if here {
      var asked := Answered(off, who);
      if off != t { assert off.there == t.there && off.host == t.host; }
      assert Answered(OnRecord(off, who, here), who) == OnRecord(asked, who, here);
      TakenOffOnRecord(asked, who);
      OffThins(asked, who);
      assert Thinner(off, TakenOff(asked, who));
      ThinsTwice(t, off, TakenOff(asked, who));
    }
  }
  lemma LaterThins(t: Table, now: int)
    requires Reached(t) && t.now <= now
    ensures Thinner(t, Later(t, now))
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  {
    SamePeople(t, t);
    if t.play.None? { return; }
    if t.play.game.stage == R.Confirming {
      var at := t.play.since + CONFIRMING;
      if at <= now { WaitedThins(t, at); WaitThen(t, at); }
    } else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) {
      WaitedThins(t, t.emptied + THREE_MINUTES); WaitThen(t, t.emptied + THREE_MINUTES);
    } else if RunsOut(t, now) {
      Passed(t);
      var next := TurnPasses(Wait(t, TurnEnds(t)));
      LaterThins(next, now);
      assert next.there == t.there && next.host == t.host;
    }
  }
  lemma WaitedThins(t: Table, at: int)
    requires Reached(t) && Running(t) && t.now <= at
    ensures Thinner(t, Finish(Wait(t, at), {}))
  {
    var w := Wait(t, at);
    var ended := w.(play := None, last := Last(t.play.number, t.play.whose, t.play.first, t.play.struck, {}));
    assert Reached(ended);
    SamePeople(t, ended);
    var one := if 0 in t.play.asked && t.play.asked[0].toLeave then TakenOff(ended, t.play.whose[0]) else ended;
    if one != ended { OffThins(ended, t.play.whose[0]); TakenOffIs(ended, t.play.whose[0]); ThinsTwice(t, ended, one); }
    assert Reached(one);
    if 1 in t.play.asked && t.play.asked[1].toLeave { var two := TakenOff(one, t.play.whose[1]); OffThins(one, t.play.whose[1]); ThinsTwice(t, one, two); }
  }

  // THE THEOREM. Whatever happens, those who stay keep their order and whoever comes goes last; the host is who it was for as
  // long as they are there, and then whoever has been there longest, or the first to come in.
  lemma T43_AlwaysTheLongest(t: Table, e: Event)
    requires Reached(t)
    ensures var after := Next(t, e);
      && after.host == Heir(t.host, after.there)
      && (after.there == Only(t.there, People(after.there)) || (e.Asked? && e.who !in t.there && after.there == t.there + [e.who]))
  {
    SamePeople(t, t);
    match e
    case Asked(p, c, f) =>
      if Allowed(t, p, c, f) { ThinsAfter(t, p, c, f); }
    case Stopped(s) =>
      if Running(t) && t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s) { var judged := R.Step(t.play.game, R.Stopped(s)); if judged.stage == R.Over { FinishThins(t, judged.winner); } }
    case Time(now) => if t.now <= now { LaterThins(t, now); }
  }
  lemma ThinsAfter(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Allowed(t, p, c, f)
    ensures var after := Done(t, p, c, f); after.host == Heir(t.host, after.there) && (after.there == Only(t.there, People(after.there)) || (p !in t.there && after.there == t.there + [p]))
  {
    SamePeople(t, t);
    match c
    case Come => ComesLast(t, p);
    case Accept => if p !in t.there { ComesLast(t, p); }
    case Leave => LeavesThins(t, p);
    case LeaveRoom => if p in t.there { LeavesThins(t, p); }
    case Stand => StandsThins(t, p);
    case Boot(who) => BootsThins(t, p, who);
    case Resign(_) => FinishThins(t, if t.settings.training then {} else {Other(SeatOf(t, p))});
    case Answer(_, _, yes) => if yes { FinishThins(t, {}); }
    case EndAlone(_, _, forfeit) => FinishThins(t, if forfeit then {SeatOf(t, p)} else {});
    case Moves(_, _, move) => assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), move, f);
    case Sit(seat) => assert Done(t, p, c, f).there == t.there && Done(t, p, c, f).host == t.host;
    case Start(_) => assert Done(t, p, c, f).there == t.there && Done(t, p, c, f).host == t.host;
    case _ =>
  }
  lemma ComesLast(t: Table, p: Player)
    requires Reached(t) && p !in t.there
    ensures Comes(t, p).there == t.there + [p] && Comes(t, p).host == Heir(t.host, Comes(t, p).there)
  {
    if t.there == [] { assert t.host == {}; assert (t.there + [p])[0] == p; }
    else { var h :| h in t.there && t.host == {h}; assert h in t.there + [p]; assert h in People(t.there + [p]); }
  }

  // ---- T34 and T35: "Nothing else ends a game early" ----

  // Time alone ends a game only if its start was never confirmed, or both players of a rated one have been gone three minutes;
  // and then nobody wins.
  lemma T34_ByItself(t: Table, now: int)
    requires Reached(t) && Running(t) && t.now <= now
    ensures Later(t, now).play.None? <==> (t.play.game.stage == R.Confirming && t.play.since + CONFIRMING <= now) || (Deserted(t) && t.emptied + THREE_MINUTES <= now)
    ensures Later(t, now).play.None? ==> Later(t, now).last.Last? && Later(t, now).last.winner == {}
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if t.play.game.stage == R.Confirming { }
    else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { }
    else if RunsOut(t, now) {
      Passed(t);
      var next := TurnPasses(Wait(t, TurnEnds(t)));
      assert next.seated == t.seated && next.emptied == t.emptied && next.settings == t.settings && Confirmed(next);
      T34_ByItself(next, now);
    }
  }

  // ---- T38: training ----

  // "It starts when they press start and ends only when they resign or the table closes; if they leave while others watch,
  // whoever sits down next carries on."
  lemma T38_GoesOn(t: Table, e: Event)
    requires Reached(t) && t.settings.training && Running(t)
    ensures Next(t, e).play.None? ==> e.Asked? && e.what.Resign? && Seated(t, e.who)
    ensures Next(t, e).play.Play? ==> Next(t, e).play.number == t.play.number
    ensures !e.Stopped? && !(e.Asked? && (e.what.Moves? || e.what.Rerack?)) && Next(t, e).play.Play? ==> Next(t, e).play.game == t.play.game
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { T34_OnlyByRight(t, p, c, f); Unmoved(t, p, c, f); }
    case Stopped(s) => if t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s) { P.StepIsReached(t.play.game, R.Stopped(s)); NeverOver(t.play.game, s); }
    case Time(now) => if t.now <= now { T34_ByItself(t, now); }
  }
  lemma NeverOver(g: R.Game, s: R.Shot)
    requires P.Reached(g) && g.training && g.stage == R.Moving && R.LegalShot(g, s)
    ensures R.Step(g, R.Stopped(s)).stage != R.Over
  {}
  lemma T38_WhoeverSitsNext(t: Table, p: Player, f: Facts)
    requires Reached(t) && t.settings.training && Running(t) && 0 !in t.seated && Allowed(t, p, Sit(0), f)
    ensures var after := Next(t, Asked(p, Sit(0), f));
      && Reached(after) && after.play.game == t.play.game && after.play.whose == map[0 := p] && after.seated == map[0 := p]
      && (WaitsForAMove(t) ==> forall move, g: Facts :: MoveAllowed(t.play.game, 0, move, g.fits) ==> Allowed(after, p, Moves(after.play.number, after.play.turn, move), g))
      && Allowed(after, p, Rerack(after.play.number), f) && Allowed(after, p, Resign(after.play.number), f)
  {
    SitsIs(t, p, 0);
    var after := Sits(t, p, 0);
    assert after.seated == map[0 := p];
    assert after.play.whose == map[0 := p];
  }

  // ---- T45: what the rules allow somebody, time alone doesn't take from them ----

  // Only a move, and an answer to a request, are for one turn.
  ghost predicate ForThisTurn(c: Command) { c.Moves? || c.Answer? }
  lemma T45_TimeTakesNothing(t: Table, now: int, later: int, p: Player, c: Command, f: Facts)
    requires Reached(t) && t.now <= now <= later && !ForThisTurn(c)
    requires Running(t) ==> Running(Later(t, later))
    requires Allowed(Wait(t, now), p, c, f)
    ensures Allowed(Later(t, later), p, c, f)
    decreases if t.play.None? then 0 else 1 + (if later >= t.play.since then later - t.play.since else 0)
  {
    LaterIsReached(t, later);
    if t.play.None? { AllowedLater(t, now, later, p, c, f); return; }
    if t.play.game.stage == R.Confirming || (Deserted(t) && t.emptied + THREE_MINUTES <= later && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES)) || !RunsOut(t, later) {
      assert Later(t, later) == Wait(t, later);
      AllowedLater(t, now, later, p, c, f);
    } else {
      var at := TurnEnds(t);
      Passed(t);
      var next := TurnPasses(Wait(t, at));
      if now < at { AllowedLater(t, now, at, p, c, f); }
      var from := if now < at then at else now;
      OverTheTurn(t, from, p, c, f);
      T45_TimeTakesNothing(next, from, later, p, c, f);
    }
  }
  lemma AllowedLater(t: Table, a: int, b: int, p: Player, c: Command, f: Facts)
    requires Reached(t) && t.now <= a <= b && Allowed(Wait(t, a), p, c, f)
    ensures Allowed(Wait(t, b), p, c, f)
  {
    var x, y := Wait(t, a), Wait(t, b);
    assert Seated(x, p) == Seated(y, p) && HasPlace(x, p) == HasPlace(y, p) && Gone(x) == Gone(y) && Confirmed(x) == Confirmed(y);
    if t.play.Play? { assert forall seat :: seat in {0, 1} ==> x.play.kept[seat] <= y.play.kept[seat]; }
    hide R.Legal;
  }
  lemma OverTheTurn(t: Table, now: int, p: Player, c: Command, f: Facts)
    requires Reached(t) && RunsOut(t, now) && Reached(TurnPasses(Wait(t, TurnEnds(t)))) && !ForThisTurn(c) && Allowed(Wait(t, now), p, c, f)
    ensures Allowed(Wait(TurnPasses(Wait(t, TurnEnds(t))), now), p, c, f)
  {
    var next := TurnPasses(Wait(t, TurnEnds(t)));
    var x, y := Wait(t, now), Wait(next, now);
    assert next.play.game.stage == R.Aiming;
    assert next.seated == t.seated && next.play.whose == t.play.whose && next.play.number == t.play.number && next.play.refused == t.play.refused && next.play.asked == map[];
    assert Seated(x, p) == Seated(y, p) && HasPlace(x, p) == HasPlace(y, p) && Gone(x) == Gone(y) && Confirmed(x) && Confirmed(y);
    assert forall seat :: seat in {0, 1} ==> KeepsWaiting(next, seat) == KeepsWaiting(t, seat);
    assert forall seat :: seat in {0, 1} ==> x.play.kept[seat] == y.play.kept[seat];
  }
}
