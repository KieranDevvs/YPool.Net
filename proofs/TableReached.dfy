include "TheTable.dfy"
include "RulesOfPlay.dfy"
// What is true of every table that can be reached, whatever is asked of it and however long it stands.
module TableReached {
  import opened TheTable
  import R = TheRules
  import P = RulesOfPlay

  ghost predicate NoneTwice(s: seq<Player>) { forall i, j :: 0 <= i < j < |s| ==> s[i] != s[j] }
  function People(s: seq<Player>): set<Player> { set p | p in s }
  // Two seats, two players.
  ghost predicate Apart(m: map<int, Player>) { forall a, b :: a in m && b in m && m[a] == m[b] ==> a == b }

  ghost predicate PeopleFit(t: Table)
  {
    && NoneTwice(t.there)
    && (if t.there == [] then t.host == {} else exists h :: h in t.there && t.host == {h})
    && (forall seat :: seat in t.seated ==> t.seated[seat] in t.there && t.seated[seat] in t.invited)
    && Apart(t.seated)
    && t.host <= t.invited && t.barred !! t.invited && t.told <= t.barred && t.unaware <= t.barred - t.told
    && (forall p :: p in t.barred ==> p !in t.there)
  }
  ghost predicate PlayFits(t: Table)
    requires t.play.Play? ==> t.play.kept.Keys == {0, 1}
  {
    && (t.play.Play? ==>
        && P.Reached(t.play.game) && t.last == Never && t.pressed == map[]
        && t.play.number == t.games && t.play.turn == t.turns
        && (forall seat :: seat in t.seated ==> seat in t.play.whose && t.seated[seat] == t.play.whose[seat])
        && (t.settings.rated ==> Apart(t.play.whose))
        && 0 <= t.play.kept[0] && 0 <= t.play.kept[1]
        && t.play.confirmed <= {0, 1} && t.play.refused <= {0, 1}
        && (t.play.game.stage == R.Confirming ==> t.play.confirmed != {0, 1} && t.play.asked == map[] && t.play.refused == {} && !t.play.struck
                                                  && forall seat :: seat in {0, 1} ==> seat in t.seated || seat in t.play.confirmed)
        && (t.play.game.stage != R.Confirming && !t.settings.training ==> t.play.confirmed == {0, 1})
        && (t.settings.rated ==> forall seat :: seat in t.play.whose ==> t.play.whose[seat] !in t.barred))
    && (forall seat :: seat in t.pressed ==> seat in t.seated && t.pressed[seat] <= t.now)
  }
  ghost predicate Reached(t: Table) { Whole(t) && UpToDate(t) && PeopleFit(t) && PlayFits(t) }

  lemma WithoutIs(s: seq<Player>, p: Player)
    requires NoneTwice(s)
    ensures NoneTwice(Without(s, p)) && forall q :: q in Without(s, p) <==> q in s && q != p
    ensures p !in s ==> Without(s, p) == s
    ensures |Without(s, p)| == if p in s then |s| - 1 else |s|
  {
    if s != [] && s[0] != p {
      var rest := Without(s[1..], p);
      WithoutIs(s[1..], p);
      assert Without(s, p) == [s[0]] + rest;
      assert s == [s[0]] + s[1..];
      if s[0] in rest { assert s[0] in s[1..]; }
      forall i, j | 0 <= i < j < |Without(s, p)| ensures Without(s, p)[i] != Without(s, p)[j]
      { if i == 0 { assert Without(s, p)[j] == rest[j - 1]; assert rest[j - 1] in rest; } else { assert Without(s, p)[i] == rest[i - 1] && Without(s, p)[j] == rest[j - 1]; } }
    } else if s != [] {
      assert s == [s[0]] + s[1..];
    }
  }

  lemma OpensIsReached(opening: int, settings: Settings, maker: Player, now: int)
    requires Offered(settings)
    ensures Reached(Opens(opening, settings, maker, now))
  {}

  // ---- small steps ----

  lemma StoodUpIs(t: Table, p: Player)
    requires Reached(t) && (t.play.Play? && t.play.game.stage == R.Confirming ==> Seated(t, p) && SeatOf(t, p) in t.play.confirmed)
    ensures Reached(StoodUp(t, p)) && !Seated(StoodUp(t, p), p)
  {
    var up := StoodUp(t, p);
    assert forall seat :: seat in up.seated ==> seat in t.seated && up.seated[seat] == t.seated[seat] != p;
    assert PeopleFit(up);
    if t.play.Play? && t.play.game.stage == R.Confirming {
      forall seat | seat in {0, 1} ensures seat in up.seated || seat in up.play.confirmed { if seat in t.seated && t.seated[seat] == p { assert seat == SeatOf(t, p); } }
    }
    assert PlayFits(up);
    assert Whole(up);
    assert UpToDate(up);
  }

  lemma TakenOffIs(t: Table, p: Player)
    requires Reached(t) && (t.play.Play? && t.play.game.stage == R.Confirming ==> Seated(t, p) ==> SeatOf(t, p) in t.play.confirmed)
    ensures Reached(TakenOff(t, p)) && p !in TakenOff(t, p).there && !Seated(TakenOff(t, p), p)
    ensures p !in t.host ==> TakenOff(t, p).host == t.host
  {
    if p in t.there {
      var up := if Seated(t, p) then StoodUp(t, p) else t;
      if Seated(t, p) { StoodUpIs(t, p); }
      WithoutIs(t.there, p);
      var there := Without(t.there, p);
      var after := TakenOff(t, p);
      if there != [] { assert there[0] in there; }
      if there != [] && p !in t.host { var h :| h in t.there && t.host == {h}; assert h in there; assert after.host == {h}; }
      if there == [] && p !in t.host { var h :| h in t.there && t.host == {h}; assert h in there; }
      assert PeopleFit(after);
    }
  }

  // Finishing a game leaves a table that can be reached.
  lemma FinishIs(t: Table, winner: set<int>)
    requires Reached(t) && t.play.Play?
    ensures Reached(Finish(t, winner))
    ensures forall p :: p in Finish(t, winner).there ==> p in t.there
    ensures forall p :: Seated(Finish(t, winner), p) ==> Seated(t, p)
  {
    var ended := t.(play := None, last := Last(t.play.number, t.play.whose, t.play.first, t.play.struck, winner));
    assert Reached(ended);
    var one := if 0 in t.play.asked && t.play.asked[0].toLeave then TakenOff(ended, t.play.whose[0]) else ended;
    if 0 in t.play.asked && t.play.asked[0].toLeave { TakenOffIs(ended, t.play.whose[0]); OffIsFewer(ended, t.play.whose[0]); }
    if 1 in t.play.asked && t.play.asked[1].toLeave { TakenOffIs(one, t.play.whose[1]); OffIsFewer(one, t.play.whose[1]); }
  }
  lemma OffIsFewer(t: Table, p: Player)
    requires Reached(t)
    ensures forall q :: q in TakenOff(t, p).there ==> q in t.there
    ensures forall q :: q != p && q in t.there ==> q in TakenOff(t, p).there
    ensures forall q :: Seated(TakenOff(t, p), q) ==> Seated(t, q)
    ensures forall q :: q != p && Seated(t, q) ==> Seated(TakenOff(t, p), q)
  {
    WithoutIs(t.there, p);
    var after := TakenOff(t, p);
    forall q | Seated(after, q) ensures Seated(t, q) { var seat :| seat in after.seated && after.seated[seat] == q; assert t.seated[seat] == q; }
    forall q | q != p && Seated(t, q) ensures Seated(after, q) { var seat :| seat in t.seated && t.seated[seat] == q; assert after.seated[seat] == q; }
  }

  // ---- each command ----

  lemma ComesIs(t: Table, p: Player)
    requires Reached(t) && !Gone(t) && MayCome(t, p)
    ensures Reached(Comes(t, p))
  {
    var after := Comes(t, p);
    if HasPlace(t, p) { assert p !in t.barred by { var seat :| seat in t.play.whose && t.play.whose[seat] == p; } }
    if t.there != [] { var h :| h in t.there && t.host == {h}; assert h in after.there && after.host == {h}; } else { assert p in after.there && after.host == {p}; }
    assert PeopleFit(after);
  }
  // Standing up, whoever asks for it.
  lemma StandsUpIs(t: Table, p: Player)
    requires Reached(t) && Seated(t, p)
    ensures Reached(StandsUp(t, p)) && !Seated(StandsUp(t, p), p)
    ensures forall q :: Seated(StandsUp(t, p), q) ==> Seated(t, q)
    ensures StandsUp(t, p).play.Play? && t.play.Play? && t.play.game.stage == R.Confirming ==> SeatOf(t, p) in t.play.confirmed
  {
    var off := if Running(t) && t.play.game.stage == R.Confirming && SeatOf(t, p) !in t.play.confirmed then Finish(t, {}) else t;
    if off != t { FinishIs(t, {}); }
    StoodUpIs(off, p);
    var after := StoodUp(off, p);
    forall q | Seated(after, q) ensures Seated(t, q) { var seat :| seat in after.seated && after.seated[seat] == q; assert off.seated[seat] == q; assert Seated(off, q); }
  }
  lemma LeavesIs(t: Table, p: Player)
    requires Reached(t) && p in t.there
    ensures Reached(Leaves(t, p)) && p !in Leaves(t, p).there
  {
    if Seated(t, p) { StandsUpIs(t, p); TakenOffIs(StandsUp(t, p), p); } else { TakenOffIs(t, p); }
  }

  lemma SitsIs(t: Table, p: Player, seat: int)
    requires Reached(t) && !Gone(t) && MaySit(t, p, seat)
    ensures Reached(Sits(t, p, seat))
  {
    var after := Sits(t, p, seat);
    assert p !in t.barred;
    assert forall s :: s in after.seated ==> s == seat || (s in t.seated && after.seated[s] == t.seated[s] != p);
    assert PeopleFit(after);
    if Running(t) { assert P.Reached(after.play.game); }
    assert PlayFits(after);
  }

  lemma StartsIs(t: Table, draw: int)
    requires Reached(t) && !Running(t) && t.seated.Keys == SeatsOf(t.settings)
    ensures Reached(Starts(t, draw))
  {
    P.StartIsReached(t.settings.nineBall, t.settings.training, FirstTurn(t, draw));
    var after := Starts(t, draw);
    assert PeopleFit(after);
    assert PlayFits(after);
  }
  lemma PressesIs(t: Table, p: Player, against: Player, draw: int)
    requires Reached(t) && !Gone(t) && MayStart(t, p, against)
    ensures Reached(Presses(t, SeatOf(t, p), draw))
  {
    assert SeatOf(t, p) in t.seated;
    if t.settings.training || !t.settings.rated || Counts(t, Other(SeatOf(t, p))) { assert t.seated.Keys == SeatsOf(t.settings); StartsIs(t, draw); }
  }
  lemma ConfirmsIs(t: Table, p: Player)
    requires Reached(t) && Seated(t, p) && Running(t) && t.play.game.stage == R.Confirming && SeatOf(t, p) !in t.play.confirmed
    ensures Reached(Confirms(t, SeatOf(t, p)))
  {
    P.StepIsReached(t.play.game, R.Ready);
    var after := Confirms(t, SeatOf(t, p));
    assert SeatOf(t, p) in t.seated;
    assert PlayFits(after);
    assert UpToDate(after);
  }

  lemma MovedIs(t: Table, seat: int, move: Move, f: Facts)
    requires Reached(t) && Running(t) && seat in {0, 1} && MoveAllowed(t.play.game, seat, move, f.fits)
    ensures Reached(Moved(t, seat, move, f))
  {
    var g := t.play.game;
    match move
    case Strike(ball) => P.StepIsReached(g, R.Strike(seat, ball, f.isBreak));
    case Place(ball) => P.StepIsReached(g, R.Place(seat, ball));
    case Call(pocket) => P.StepIsReached(g, R.Call(seat, pocket));
    case Choose(colour) => P.StepIsReached(g, R.Choose(seat, colour));
  }
  lemma ShotIsOverIs(t: Table, s: R.Shot)
    requires Reached(t) && Running(t) && t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s)
    ensures Reached(ShotIsOver(t, s))
  {
    P.StepIsReached(t.play.game, R.Stopped(s));
    var judged := R.Step(t.play.game, R.Stopped(s));
    if judged.stage == R.Over { FinishIs(t, judged.winner); }
    else { assert judged.stage in {R.Aiming, R.Choosing}; }
  }

  // Being barred goes on record once the player is off the table: the order makes no difference.
  function OnRecord(t: Table, who: Player, here: bool): Table
  {
    t.(invited := t.invited - {who}, barred := t.barred + {who}, told := if here then t.told + {who} else t.told,
       unaware := if !here && who in t.invited then t.unaware + {who} else t.unaware)
  }
  lemma FinishOnRecord(t: Table, who: Player, here: bool)
    requires Reached(t) && Running(t) && t.play.game.stage == R.Confirming
    ensures Finish(OnRecord(t, who, here), {}) == OnRecord(Finish(t, {}), who, here)
  {}
  lemma TakenOffOnRecord(t: Table, who: Player)
    requires Reached(t) && who in t.there && who !in t.host
    ensures TakenOff(OnRecord(t, who, true), who) == OnRecord(TakenOff(t, who), who, true)
  { assert t.invited + t.host == t.invited; }
  lemma BootsIs(t: Table, p: Player, who: Player)
    requires Reached(t) && !Gone(t) && p in t.host && who != p && !(t.settings.rated && Confirmed(t))
    ensures Reached(Boots(t, who))
  {
    var here := who in t.there;
    var off := t;
    if Running(t) && !Confirmed(t) && who in t.play.whose.Values {
      FinishIs(t, {}); FinishOnRecord(t, who, here); off := Finish(t, {});
      assert off.there == t.there && off.host == t.host;
    }
    assert Boots(t, who) == if here then TakenOff(Answered(OnRecord(off, who, here), who), who) else OnRecord(off, who, here);
    assert Reached(Answered(off, who));
    if here {
      assert Answered(OnRecord(off, who, here), who) == OnRecord(Answered(off, who), who, here);
      TakenOffOnRecord(Answered(off, who), who);
      if Running(off) && off.play.game.stage == R.Confirming && Seated(off, who) { var seat :| seat in off.seated && off.seated[seat] == who; assert who in off.play.whose.Values; }
      TakenOffIs(Answered(off, who), who);
      var after := TakenOff(Answered(off, who), who);
      Recorded(after, who, here);
    } else { Recorded(off, who, here); }
  }
  lemma Recorded(t: Table, who: Player, here: bool)
    requires Reached(t) && who !in t.there && who !in t.host && (t.settings.rated && Running(t) ==> who !in t.play.whose.Values) && (here ==> who !in t.barred)
    ensures Reached(OnRecord(t, who, here))
  {
    var after := OnRecord(t, who, here);
    assert PeopleFit(after);
    assert PlayFits(after);
  }

  // ---- the theorems: every command, every shot and any time leave a table that can be reached ----

  lemma DoneIsReached(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Allowed(t, p, c, f)
    ensures Reached(Done(t, p, c, f))
  {
    match c
    case Come => ComesIs(t, p);
    case Accept => if p !in t.there { ComesIs(t, p); }
    case Decline =>
    case Leave => LeavesIs(t, p);
    case LeaveRoom => if p in t.there { LeavesIs(t, p); }
    case Sit(seat) => SitsIs(t, p, seat);
    case Stand => StandsUpIs(t, p);
    case Start(against) => PressesIs(t, p, against, f.draw);
    case Confirm(_) => ConfirmsIs(t, p);
    case Moves(_, _, move) => MovedIs(t, SeatOf(t, p), move, f);
    case Rerack(_) => P.StepIsReached(t.play.game, R.Rerack);
    case Resign(_) => FinishIs(t, if t.settings.training then {} else {Other(SeatOf(t, p))});
    case Ask(_, _) =>
    case Answer(_, _, yes) => if yes { FinishIs(t, {}); }
    case EndAlone(_, _, forfeit) => FinishIs(t, if forfeit then {SeatOf(t, p)} else {});
    case SetPrivacy(_) =>
    case Invite(who) => InviteIs(t, p, who);
    case Boot(who) => BootsIs(t, p, who);
  }
  lemma InviteIs(t: Table, p: Player, who: Player)
    requires Reached(t) && p in t.host && who != p
    ensures Reached(Done(t, p, Invite(who), Facts(true, true, true, 0)))
  {}

  lemma LaterIsReached(t: Table, now: int)
    requires Reached(t) && t.now <= now
    ensures Reached(Later(t, now))
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  {
    if t.play.None? { return; }
    if t.play.game.stage == R.Confirming {
      var at := t.play.since + CONFIRMING;
      if at <= now { WaitThen(t, at); }
    } else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) {
      WaitThen(t, t.emptied + THREE_MINUTES);
    } else if OnTheClock(t) && TurnEnds(t) <= now {
      var waited := Wait(t, TurnEnds(t));
      P.StepIsReached(t.play.game, R.TimeOut);
      var after := TurnPasses(waited);
      assert Reached(after);
      LaterIsReached(after, now);
    }
  }
  // Finishing just when it is due.
  lemma WaitThen(t: Table, at: int)
    requires Reached(t) && Running(t) && t.now <= at
    ensures Reached(Finish(Wait(t, at), {})) && Finish(Wait(t, at), {}).play.None?
  {
    // Finish forgets the clock, so that nothing was late doesn't matter here.
    var waited := Wait(t, at);
    var ended := waited.(play := None, last := Last(t.play.number, t.play.whose, t.play.first, t.play.struck, {}));
    assert Reached(ended);
    var one := if 0 in t.play.asked && t.play.asked[0].toLeave then TakenOff(ended, t.play.whose[0]) else ended;
    if 0 in t.play.asked && t.play.asked[0].toLeave { TakenOffIs(ended, t.play.whose[0]); }
    if 1 in t.play.asked && t.play.asked[1].toLeave { TakenOffIs(one, t.play.whose[1]); }
  }
}
