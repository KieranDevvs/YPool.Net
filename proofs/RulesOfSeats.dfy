include "RulesOfEnding.dfy"
// The plan's rules about who may sit, watch, invite and boot, and who a result goes to (T25, T36, T37, T38, T40, T43, T46),
// and that no game gets stuck (T28).
module RulesOfSeats {
  import opened TheTable
  import opened TableReached
  import opened RulesOfTheTable
  import opened RulesOfEnding
  import R = TheRules
  import P = RulesOfPlay
  import F = Fairness

  // ---- T36: in a rated game, a seat is its player's until the game ends ----

  // Whoever does whatever, the seats stay with the two who started.
  lemma T36_StaysTheirs(t: Table, e: Event)
    requires Reached(t) && Running(t) && t.settings.rated && Next(t, e).play.Play?
    ensures Next(t, e).play.whose == t.play.whose && Next(t, e).play.number == t.play.number
    ensures Reached(Next(t, e)) && forall seat :: seat in Next(t, e).seated ==> Next(t, e).seated[seat] == t.play.whose[seat]
  {
    NextIsReached(t, e);
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { Unmoved(t, p, c, f); if c.Moves? { assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), c.move, f); } }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { KeptOnlyGrows(t, now, 0); }
  }
  // "Nobody else can play, or lose, in their name": every move, resignation and answer in a seat is by its own player.
  lemma T36_OnlyTheirs(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Running(t) && Allowed(t, p, c, f) && (c.Moves? || c.Resign? || c.Ask? || c.Answer? || c.EndAlone? || c.Confirm?)
    ensures SeatOf(t, p) in t.play.whose && t.play.whose[SeatOf(t, p)] == p
  {}
  // "if they drop out they can always come back to it", whatever the privacy, and "is back once they sit in it again".
  lemma T36_CanComeBack(t: Table, seat: int, f: Facts)
    requires Reached(t) && Running(t) && t.settings.rated && seat in t.play.whose && seat !in t.seated
    ensures var p := t.play.whose[seat];
      && !Gone(t) && (p !in t.there ==> Allowed(t, p, Come, f))
      && var there := if p in t.there then t else Done(t, p, Come, f);
         Reached(there) && !Gone(there) && Allowed(there, p, Sit(seat), f) && Reached(Done(there, p, Sit(seat), f)) && Done(there, p, Sit(seat), f).seated == t.seated[seat := p]
  {
    var p := t.play.whose[seat];
    assert HasPlace(t, p);
    var there := if p in t.there then t else Done(t, p, Come, f);
    if p !in t.there { ComesIs(t, p); }
    assert !Seated(there, p) by { if Seated(there, p) { var s :| s in there.seated && there.seated[s] == p; assert t.play.whose[s] == p; } }
    SitsIs(there, p, seat);
  }
  lemma T36_NobodyElse(t: Table, p: Player, seat: int, f: Facts)
    requires Reached(t) && Running(t) && t.settings.rated && Allowed(t, p, Sit(seat), f)
    ensures t.play.whose[seat] == p
  {}

  // ---- T37: watching changes nothing ----

  // "A watcher joining, leaving or sending anything, short of taking a free seat, booting as the host or being the last to
  // leave a table (T43), has no effect on the game."
  lemma T37_WatchingChangesNothing(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && !Seated(t, p) && !c.Sit? && !c.Boot?
    ensures var after := Next(t, Asked(p, c, f)); after.play == t.play && after.seated == t.seated && after.pressed == t.pressed && after.last == t.last && after.now == t.now
  {}

  // ---- T25: who goes first ----

  // "If the same two play again at that table, the first turn goes to the player who didn't have it last time, however that
  // game went; but after a game of theirs that was cancelled before anyone struck, it stays with the same player".
  lemma T25_FirstTurn(t: Table, draw: int)
    requires Reached(t) && !Running(t) && t.seated.Keys == {0, 1} && !t.settings.training && draw in {0, 1}
    ensures var after := Starts(t, draw);
      && after.play.game == R.Start(t.settings.nineBall, false, after.play.first) && after.play.whose == t.seated
      && (!SameTwo(t) ==> after.play.first == draw && !after.play.again)
      && (SameTwo(t) ==> (after.play.whose[after.play.first] == t.last.whose[t.last.first] <==> CalledOff(t.last)) && (after.play.again <==> CalledOff(t.last)))
  {
    if SameTwo(t) {
      var hadIt := t.last.whose[t.last.first];
      assert hadIt in t.last.whose.Values;
      assert hadIt in t.seated.Values;
      assert t.seated[0] != t.seated[1];
    }
  }

  // ---- T40: the result goes to the two who started ----

  // The game that ends is the one that was running, with the seats as they were: so, by T36, with the two who started it.
  lemma T40_TheTwoWhoStarted(t: Table, e: Event)
    requires Reached(t) && Running(t) && Next(t, e).play.None?
    ensures Next(t, e).last.Last? && Next(t, e).last.whose == t.play.whose && Next(t, e).last.number == t.play.number && Next(t, e).last.winner <= {0, 1}
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { T34_OnlyByRight(t, p, c, f); }
    case Stopped(s) => P.StepIsReached(t.play.game, R.Stopped(s));
    case Time(now) => if t.now <= now { EndsByTime(t, now); }
  }
  // Who has won it: whoever the rules of the game say when a shot ends it (T21 to T24), the other player when one resigns, the
  // waiting player when they forfeit the other, and otherwise nobody.
  ghost function Winner(t: Table, e: Event): set<int>
    requires Reached(t) && Running(t)
  {
    match e
    case Asked(p, c, f) => if c.Resign? && !t.settings.training then {Other(SeatOf(t, p))} else if c.EndAlone? && c.forfeit then {SeatOf(t, p)} else {}
    case Stopped(s) => if t.play.game.stage == R.Moving && R.LegalShot(t.play.game, s) then R.Step(t.play.game, R.Stopped(s)).winner else {}
    case Time(now) => {}
  }
  lemma T40_TheWinner(t: Table, e: Event)
    requires Reached(t) && Running(t) && Next(t, e).play.None?
    ensures Next(t, e).last.Last? && Next(t, e).last.winner == Winner(t, e)
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { T34_OnlyByRight(t, p, c, f); }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { EndsByTime(t, now); }
  }
  lemma EndsByTime(t: Table, now: int)
    requires Reached(t) && Running(t) && t.now <= now && Later(t, now).play.None?
    ensures Later(t, now).last.Last? && Later(t, now).last.whose == t.play.whose && Later(t, now).last.number == t.play.number && Later(t, now).last.winner == {}
    decreases if now >= t.play.since then now - t.play.since else 0
  {
    if t.play.game.stage == R.Confirming { }
    else if Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES) { }
    else if RunsOut(t, now) { Passed(t); EndsByTime(TurnPasses(Wait(t, TurnEnds(t))), now); }
  }
  // "recorded once": what the last game came to stands until another one starts, which has another number.
  lemma T40_Once(t: Table, e: Event)
    requires Reached(t) && !Running(t)
    ensures Next(t, e).play.None? ==> Next(t, e).last == t.last
    ensures Next(t, e).play.Play? ==> Next(t, e).play.number == AfterNumber(t.games) != t.games && Next(t, e).last == Never
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { match c case Leave => case LeaveRoom => case Boot(who) => case _ => }
    case Stopped(_) =>
    case Time(_) =>
  }

  // ---- T43: seats are open and fair ----

  lemma T43_Opening(opening: int, settings: Settings, maker: Player, now: int)
    ensures var t := Opens(opening, settings, maker, now); t.privacy == Public && t.settings == settings && t.host == {maker} && t.there == [maker] && !Running(t)
  {}
  // "Its settings ... never change".
  lemma T43_SettingsStay(t: Table, e: Event)
    requires Reached(t)
    ensures Next(t, e).settings == t.settings && Next(t, e).opening == t.opening
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { SettingsDone(t, p, c, f); }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { SettingsLater(t, now); }
  }
  lemma SettingsDone(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Allowed(t, p, c, f)
    ensures Done(t, p, c, f).settings == t.settings && Done(t, p, c, f).opening == t.opening
  {
    match c
    case Boot(who) => SettingsBoot(t, who);
    case Leave => SettingsLeave(t, p);
    case LeaveRoom => if p in t.there { SettingsLeave(t, p); }
    case Moves(_, _, move) => assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), move, f);
    case _ =>
  }
  lemma SettingsLeave(t: Table, p: Player) requires Reached(t) && p in t.there ensures Leaves(t, p).settings == t.settings && Leaves(t, p).opening == t.opening {}
  lemma SettingsBoot(t: Table, who: Player) requires Reached(t) ensures Boots(t, who).settings == t.settings && Boots(t, who).opening == t.opening {}
  lemma SettingsLater(t: Table, now: int)
    requires Reached(t) && t.now <= now
    ensures Later(t, now).settings == t.settings && Later(t, now).opening == t.opening
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  { if t.play.Play? && t.play.game.stage != R.Confirming && !(Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES)) && RunsOut(t, now) { Passed(t); SettingsLater(TurnPasses(Wait(t, TurnEnds(t))), now); } }

  // "Public: anyone can watch or take a free seat. Protected: anyone can watch, only the host and the invited can sit.
  // Private: only they can do either." "T36 comes before all of this."
  lemma T43_Watching(t: Table, p: Player, f: Facts)
    requires Reached(t) && !Gone(t) && p !in t.there && !HasPlace(t, p)
    ensures Allowed(t, p, Come, f) <==> p !in t.barred && (t.privacy == Private ==> p in t.invited)
  {}
  lemma T43_Sitting(t: Table, p: Player, seat: int, f: Facts)
    requires Reached(t) && p in t.there && !Seated(t, p) && seat in SeatsOf(t.settings) && seat !in t.seated && !(t.settings.rated && Running(t))
    ensures Allowed(t, p, Sit(seat), f) <==> t.privacy == Public || p in t.invited || p in t.host
  {}
  // "A player holds at most one seat at a table."
  lemma T43_OneSeat(t: Table, a: int, b: int) requires Reached(t) && a in t.seated && b in t.seated && t.seated[a] == t.seated[b] ensures a == b {}
  // "A change of privacy removes nobody already there."
  lemma T43_PrivacyRemovesNobody(t: Table, p: Player, privacy: Privacy, f: Facts)
    requires Reached(t)
    ensures var after := Next(t, Asked(p, SetPrivacy(privacy), f)); after.there == t.there && after.seated == t.seated && after.play == t.play
  {}
  // "Only the host invites, boots or sets the privacy, and they can't boot themselves"; "The host can invite any other player."
  lemma T43_OnlyTheHost(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Allowed(t, p, c, f) && (c.Invite? || c.Boot? || c.SetPrivacy?)
    ensures t.host == {p} && p in t.there && (c.Boot? ==> c.who != p) && (c.Invite? ==> c.who != p)
  {}
  lemma T43_AnyOtherPlayer(t: Table, p: Player, who: Player, f: Facts)
    requires Reached(t) && p in t.host && who != p && f.reaches
    ensures Allowed(t, p, Invite(who), f)
    ensures var after := Next(t, Asked(p, Invite(who), f)); who in after.invited && who !in after.barred && who in after.invitations && p in after.invitations[who]
  {}
  // "they count as invited from the moment they were invited until they are booted or the table closes, and so, from then on,
  // does anyone who has hosted or sat there."
  lemma T43_StayInvited(t: Table, e: Event, who: Player)
    requires Reached(t) && who in t.invited
    ensures who !in Next(t, e).invited ==> e.Asked? && e.what == Boot(who) && Allowed(t, e.who, e.what, e.facts)
  {
    match e
    case Asked(p, c, f) =>
    case Stopped(s) =>
    case Time(now) => if t.now <= now { InvitedLater(t, now); }
  }
  lemma InvitedLater(t: Table, now: int)
    requires Reached(t) && t.now <= now
    ensures t.invited <= Later(t, now).invited && Later(t, now).barred == t.barred && Later(t, now).invitations == t.invitations && Later(t, now).privacy == t.privacy
    decreases if t.play.None? then 0 else 1 + (if now >= t.play.since then now - t.play.since else 0)
  { if t.play.Play? && t.play.game.stage != R.Confirming && !(Deserted(t) && t.emptied + THREE_MINUTES <= now && !(OnTheClock(t) && TurnEnds(t) < t.emptied + THREE_MINUTES)) && RunsOut(t, now) { Passed(t); InvitedLater(TurnPasses(Wait(t, TurnEnds(t))), now); } }
  lemma T43_HostedOrSat(t: Table, p: Player) requires Reached(t) && (p in t.host || Seated(t, p)) ensures p in t.invited && p !in t.barred {}
  // "It goes when they answer it, come to the table, are booted while there, or leave the room, or when the table closes."
  ghost predicate Goes(t: Table, e: Event, who: Player)
    requires Reached(t)
  {
    && e.Asked? && Allowed(t, e.who, e.what, e.facts)
    && ((e.who == who && (e.what.Accept? || e.what.Decline? || e.what.Come? || e.what.LeaveRoom?)) || (e.what == Boot(who) && who in t.there))
  }
  lemma T43_InvitationGoes(t: Table, e: Event, who: Player)
    requires Reached(t) && who in t.invitations
    ensures who !in Next(t, e).invitations <==> Goes(t, e, who)
  {
    match e
    case Asked(p, c, f) => if Allowed(t, p, c, f) { InvitationsAfter(t, p, c, f); }
    case Stopped(s) =>
    case Time(now) => if t.now <= now { InvitedLater(t, now); }
  }
  lemma InvitationsAfter(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && Allowed(t, p, c, f)
    ensures Done(t, p, c, f).invitations ==
      if c.Accept? || c.Decline? || c.Come? || c.LeaveRoom? then t.invitations - {p}
      else if c.Boot? && c.who in t.there then t.invitations - {c.who}
      else if c.Invite? then Done(t, p, c, f).invitations
      else t.invitations
    ensures c.Invite? ==> forall who :: who in t.invitations ==> who in Done(t, p, c, f).invitations
  { if c.Moves? { assert Done(t, p, c, f) == Moved(t, SeatOf(t, p), c.move, f); } }
  // "accept it, which brings them to the table".
  lemma T43_Accepting(t: Table, p: Player, f: Facts)
    requires Reached(t) && Allowed(t, p, Accept, f)
    ensures p in Next(t, Asked(p, Accept, f)).there
  {}
  // "But if they aren't in the room, or ... have turned invitations off or ignore the host, ... nothing else changes."
  lemma T43_NotReached(t: Table, p: Player, who: Player, f: Facts)
    requires Reached(t) && !f.reaches
    ensures Next(t, Asked(p, Invite(who), f)) == t
  {}

  // "if they leave, whoever has been there longest takes over, or if nobody is there, the first to come in."
  lemma T43_WhoIsHost(t: Table, p: Player, f: Facts)
    requires Reached(t) && Allowed(t, p, Leave, f)
    ensures var after := Next(t, Asked(p, Leave, f)); after.play == t.play ==> after.there == Without(t.there, p) && (p !in t.host && after.there != [] ==> after.host == t.host) && (p in t.host && after.there != [] ==> after.host == {after.there[0]})
  { if p !in t.host { var h :| h in t.there && t.host == {h}; WithoutIs(t.there, p); } }
  lemma T43_LongestFirst(t: Table, p: Player, f: Facts)
    requires Reached(t) && Allowed(t, p, Come, f)
    ensures var after := Next(t, Asked(p, Come, f)); after.there == t.there + [p] && after.host == if t.there == [] then {p} else t.host
  {}

  // "A boot bars a player from that table until they are invited again; if they are there, it takes them off at once, ... and
  // empties their seat, and if they aren't, they notice nothing until they try to come in."
  lemma T43_Booting(t: Table, p: Player, who: Player, f: Facts)
    requires Reached(t) && Allowed(t, p, Boot(who), f)
    ensures var after := Next(t, Asked(p, Boot(who), f));
      && Reached(after) && who in after.barred && who !in after.there && !Seated(after, who) && !Allowed(after, who, Come, f) && after.host == t.host
      && (who in t.there ==> who in after.told) && (who !in t.there ==> after.told == t.told && after.invitations == t.invitations)
  {
    BootsIs(t, p, who);
    var after := Boots(t, who);
    if HasPlace(after, who) { var seat :| seat in after.play.whose && after.play.whose[seat] == who; assert after.play.whose[seat] !in after.barred; }
    var h :| h in t.there && t.host == {h};
    assert h == p && p != who;
    BootKeepsHost(t, p, who);
  }
  lemma BootKeepsHost(t: Table, p: Player, who: Player)
    requires Reached(t) && !Gone(t) && t.host == {p} && p in t.there && who != p && !(t.settings.rated && Confirmed(t))
    ensures Boots(t, who).host == t.host
  {
    BootsIs(t, p, who);
    if who in t.there {
      WithoutIs(t.there, who);
      var off := if Running(t) && !Confirmed(t) && who in t.play.whose.Values then Finish(TableReached.OnRecord(t, who, true), {}) else TableReached.OnRecord(t, who, true);
      if Running(t) && !Confirmed(t) { FinishOnRecord(t, who, true); }
      assert off.there == t.there && off.host == t.host;
      assert p in Without(t.there, who);
    }
  }
  lemma T43_UntilInvited(t: Table, e: Event, who: Player)
    requires Reached(t) && who in t.barred
    ensures who !in Next(t, e).barred ==> e.Asked? && e.what == Invite(who) && Allowed(t, e.who, e.what, e.facts)
  {
    match e
    case Asked(p, c, f) =>
    case Stopped(s) =>
    case Time(now) => if t.now <= now { InvitedLater(t, now); }
  }
  // "Nobody, player or watcher, can be booted from a table while a rated game runs there, from the moment both tables have
  // confirmed its start until it ends."
  lemma T43_NoBootsInARatedGame(t: Table, p: Player, who: Player, f: Facts)
    requires Reached(t) && t.settings.rated && Confirmed(t)
    ensures !Allowed(t, p, Boot(who), f)
  {}
  // "A table closes and forgets everything": nothing can be asked of it any more.
  lemma T43_Closed(t: Table, p: Player, c: Command, f: Facts) requires Reached(t) && Gone(t) ensures !Allowed(t, p, c, f) && t.there == [] {}

  // ---- T38: training ----

  // "It starts when they press start and ends only when they resign or the table closes"; "they may ... re-rack at any time".
  lemma T38_Training(t: Table, p: Player, c: Command, f: Facts)
    requires Reached(t) && t.settings.training
    ensures !Running(t) && !Gone(t) && Seated(t, p) && c.Start? ==> Next(t, Asked(p, c, f)).play.Play? && Next(t, Asked(p, c, f)).play.game == R.Start(t.settings.nineBall, true, 0)
    ensures Running(t) && Next(t, Asked(p, c, f)).play.None? ==> c.Resign? && Next(t, Asked(p, c, f)).last.winner == {}
    ensures Running(t) && !Gone(t) && Seated(t, p) && c == Rerack(t.play.number) ==> Allowed(t, p, c, f) && Next(t, Asked(p, c, f)).play.game == R.Start(t.settings.nineBall, true, 0)
    ensures !OnTheClock(t) && !Deserted(t) && !KeepsWaiting(t, 0) && !KeepsWaiting(t, 1)
  { if Running(t) && Allowed(t, p, c, f) { T34_OnlyByRight(t, p, c, f); } }

  // ---- T46: each table stands alone ----

  // A room's tables, and one thing that happens at one of them.
  ghost function InRoom(tables: map<int, Table>, at: int, e: Event): map<int, Table>
    requires at in tables && forall n :: n in tables ==> Reached(tables[n])
  { tables[at := Next(tables[at], e)] }
  lemma T46_EachAlone(tables: map<int, Table>, at: int, e: Event, other: int)
    requires at in tables && other in tables && other != at && forall n :: n in tables ==> Reached(tables[n])
    ensures InRoom(tables, at, e)[other] == tables[other]
  {}

  // ---- T28: no dead ends ----

  // Whatever the shooter may play by the rules of the game, the table takes from them at once, and it does just that.
  lemma T28_ShooterMayPlay(t: Table, move: Move, f: Facts)
    requires Reached(t) && WaitsForAMove(t) && t.play.game.shooter in t.seated && MoveAllowed(t.play.game, t.play.game.shooter, move, f.fits)
    ensures Allowed(t, t.seated[t.play.game.shooter], Moves(t.play.number, t.play.turn, move), f)
    ensures Next(t, Asked(t.seated[t.play.game.shooter], Moves(t.play.number, t.play.turn, move), f)) == Moved(t, t.play.game.shooter, move, f)
  { var p := t.seated[t.play.game.shooter]; assert SeatOf(t, p) == t.play.game.shooter by { if 0 in t.seated && t.seated[0] == p { assert t.play.game.shooter == 0; } } assert p in t.there; }
  // "On a timed table the clock covers every wait for a player, connected or not"; on an untimed one the other player, if
  // they are there, can end a wait of more than three minutes.
  lemma T28_EveryWaitEnds(t: Table)
    requires Reached(t) && Running(t) && !t.settings.training
    ensures t.settings.timer.Seconds? && WaitsForAMove(t) ==> OnTheClock(t) && TurnEnds(t) <= t.play.since + THREE_MINUTES
    ensures t.settings.timer == Untimed && WaitsForAMove(t) && Other(t.play.game.shooter) in t.seated ==> KeepsWaiting(t, t.play.game.shooter)
    ensures t.play.game.stage == R.Confirming ==> Later(t, t.play.since + CONFIRMING).play.None?
  {}
  // And from any shot on, the shooter can still win: no foul, group or count leaves a game that can't be won.
  lemma T28_CanBeWon(t: Table) returns (moves: nat)
    requires Reached(t) && Running(t) && !t.settings.training && t.play.game.stage == R.Aiming
    ensures F.CanBeWonBy(t.play.game, t.play.game.shooter, moves)
  { moves := F.T28_ShooterCanWin(t.play.game); }
}
