include "SameRoom.dfy"
include "RulesOfSeats.dfy"
include "WhateverHappens.dfy"
// What each player's screen shows and offers (Screens in Kernel.dfy), against the plan's T16, T28, T33, T35, T43 and T45.
module WhatScreensShow {
  import opened CSharp
  import opened KernelTypes
  import opened SameTable
  import SameRoom
  import Scoring
  import PoolRules
  import TableRules
  import Screens
  import R = TheRules
  import T = TheTable
  import TR = TableReached
  import RT = RulesOfTheTable
  import RS = RulesOfSeats
  import WH = WhateverHappens

  // ---- T16, T45: "every player and watcher has the same game as the server, whenever they joined" ----

  // What T16 lists: the turn, groups, fouls, ball in hand, the called pocket, whether it is running, who won, what it waits
  // for, the time left, any open request to cancel, any right T34 gives, whose seat is kept; who is there, who sits where, who
  // has pressed start, the host and the privacy. (The balls are the physics's: Reports.dfy and Passing.dfy.)
  ghost predicate SameAsServer(seen: TableState, t: TableState)
  {
    && seen.Opening == t.Opening && seen.Settings == t.Settings && seen.Now == t.Now && seen.There == t.There && seen.Host == t.Host && seen.Privacy == t.Privacy
    && seen.Seat0 == t.Seat0 && seen.Seat1 == t.Seat1 && seen.GameNumber == t.GameNumber && seen.Turn == t.Turn && seen.Since == t.Since
    && (t.Game.Phase != RulesPhase.Confirming ==> seen.Game == t.Game) && (t.Game.Phase == RulesPhase.Confirming ==> seen.Game == t.Game.(Turn := 0))
  }
  lemma T16_EveryoneThere(t: TableState, v: int32)
    requires v in t.There
    ensures SameAsServer(Screens.Seen(t, v), t)
  {}
  // "everyone in the room sees ... the tables open now, with their settings, seats, who is there and privacy".
  lemma T45_EveryoneInTheRoom(t: TableState, v: int32)
    ensures var seen := Screens.Seen(t, v);
      && seen.Opening == t.Opening && seen.Settings == t.Settings && seen.There == t.There && seen.Privacy == t.Privacy && seen.Host == t.Host
      && seen.Seat0.Sitter == t.Seat0.Sitter && seen.Seat1.Sitter == t.Seat1.Sitter && seen.Seat0.Owner == t.Seat0.Owner && seen.Seat1.Owner == t.Seat1.Owner
      && (TableRules.IsRunning(seen) <==> TableRules.IsRunning(t))
  {}
  // "Each player's screen also knows which tables they count as invited to, even if they just came back (a boot while they were
  // away stays hidden)".
  lemma T45_InvitedToo(t: TableState, v: int32)
    requires Valid(t)
    ensures v in Screens.Seen(t, v).Invited <==> v in t.Invited || (v in t.Barred && v in t.Unaware)
    ensures v in Screens.Seen(t, v).Invitations <==> v in t.Invitations
    ensures v in t.Invitations ==> Screens.Seen(t, v).Invitations[v] == t.Invitations[v]
  {}

  // ---- What nobody is shown ----

  // Two tables that differ only in what is somebody else's business.
  ghost predicate SameButForOthers(t: TableState, u: TableState, v: int32)
  {
    && u == t.(Invited := u.Invited, Barred := u.Barred, Told := u.Told, Unaware := u.Unaware, Invitations := u.Invitations)
    && (v in t.Invited || v in t.Unaware <==> v in u.Invited || v in u.Unaware) && (v in t.Told <==> v in u.Told)
    && (v in t.Invitations <==> v in u.Invitations) && (v in t.Invitations ==> t.Invitations[v] == u.Invitations[v])
  }
  // Nothing on a screen tells who else was invited or booted. T43: "they notice nothing until they try to come in": a player
  // booted while away sees just what they would if they hadn't been.
  lemma T43_NobodyElsesBusiness(t: TableState, u: TableState, v: int32)
    requires SameButForOthers(t, u, v)
    ensures Screens.Seen(t, v) == Screens.Seen(u, v)
  {}
  lemma T43_TheyNoticeNothing(t: TableState, c: TableCommand, f: TableFacts, v: int32)
    requires Valid(t) && c.Kind == TableCommandKind.Boot && c.Player != 0 && c.Other == v && TableRules.WhyNot(t, c, f) == Refusal.None
    requires v !in t.There && v !in t.Barred && !(t.Game.Phase == RulesPhase.Confirming && (t.Seat0.Owner == v || t.Seat1.Owner == v))
    ensures Screens.Seen(TableRules.Do(t, c, f), v) == Screens.Seen(t, v) && Screens.Told(t, c, v) == Notice.None
  { SameAnswer(t, c, f); assert v !in t.Told && v !in t.Unaware by { assert TR.PeopleFit(AsTable(t)); } }
  // T25: "nobody can know any of them ... until both tables have confirmed the start".
  lemma T25_NobodyKnowsYet(t: TableState, v: int32, turn: int32, first: int32, again: bool)
    requires t.Game.Phase == RulesPhase.Confirming
    ensures Screens.Seen(t.(Game := t.Game.(Turn := turn), First := first, SameStart := again), v) == Screens.Seen(t, v)
  {}

  // ---- T45: "Everyone ... is offered all that these rules allow them, and nothing they would refuse" ----

  // The player was booted while they were away, and doesn't know.
  ghost predicate HiddenBoot(t: TableState, v: int32) { v in t.Barred && v !in t.Told }
  // A screen gets the same answer from what it was told as the server does, except that it doesn't know of such a boot.
  lemma T45_SameAnswer(t: TableState, v: int32, c: TableCommand, f: TableFacts)
    requires Stands(t) && c.Player == v != 0
    ensures TableRules.WhyNot(Screens.Seen(t, v), c, f) == TableRules.WhyNot(t, c, f) || (HiddenBoot(t, v) && TableRules.WhyNot(t, c, f) == Refusal.Barred)
  {
    assert TR.PeopleFit(AsTable(t));
    assert v in t.There ==> v !in t.Barred;
    assert v in t.Unaware ==> v in t.Barred && v !in t.Told;
    var seen := Screens.Seen(t, v);
    if v in t.There { SeatsSeen(t, v, c, f); }
    else { NotSeated(t, v); }
  }
  lemma NotSeated(t: TableState, v: int32)
    requires Stands(t) && v != 0 && v !in t.There
    ensures TableRules.SeatOf(t, v) == -1 && TableRules.SeatOf(Screens.Seen(t, v), v) == -1
  { SameSeats(t, v); if TableRules.SeatOf(t, v) >= 0 { var seat :| seat in AsTable(t).seated && AsTable(t).seated[seat] == v; } }
  lemma SeatsSeen(t: TableState, v: int32, c: TableCommand, f: TableFacts)
    requires v in t.There && TableRules.Sane(t)
    ensures TableRules.WhyNotPlay(Screens.Seen(t, v), c, f) == TableRules.WhyNotPlay(t, c, f)
  {}

  // Time goes by on the screen as it does at the table.
  lemma SeenLater(t: TableState, v: int32, now: int64)
    requires TableRules.Sane(t) && t.Now <= now <= TableRules.LastTime
    ensures Screens.Seen(TableRules.Pass(t, now), v) == TableRules.Pass(Screens.Seen(t, v), now)
  {}
  // It takes nothing from anyone that they could do, until something is due.
  lemma StillAllowed(t: TableState, c: TableCommand, f: TableFacts, later: int64)
    requires TableRules.Sane(t) && t.Now <= later <= TableRules.LastTime
    ensures TableRules.WhyNot(t, c, f) == Refusal.None ==> TableRules.WhyNot(TableRules.Pass(t, later), c, f) == Refusal.None
    ensures TableRules.WhyNot(t, c, f) == Refusal.Barred ==> TableRules.WhyNot(TableRules.Pass(t, later), c, f) == Refusal.Barred
  {
    var soon := TableRules.Pass(t, later);
    assert soon.Opening == t.Opening && soon.There == t.There && soon.Settings == t.Settings && soon.Game == t.Game;
    assert soon.Seat0.Sitter == t.Seat0.Sitter && soon.Seat1.Sitter == t.Seat1.Sitter && soon.Seat0.Owner == t.Seat0.Owner && soon.Seat1.Owner == t.Seat1.Owner;
    if c.Kind in {TableCommandKind.Come, TableCommandKind.Accept, TableCommandKind.Decline, TableCommandKind.Leave, TableCommandKind.LeaveRoom, TableCommandKind.Sit,
                  TableCommandKind.SetPrivacy, TableCommandKind.Invite, TableCommandKind.Boot} { NotAPlay(t, c, f, later); }
    else { if TableRules.WhyNotPlay(t, c, f) == Refusal.None { PlayStays(t, c, f, later); } PlayNeverBars(t, c, f); }
    hide TableRules.WhyNotPlay, TableRules.WhyNotCome, TableRules.WhyNotSit, TableRules.Pass, Valid;
  }
  lemma NotAPlay(t: TableState, c: TableCommand, f: TableFacts, later: int64)
    requires TableRules.Sane(t) && t.Now <= later <= TableRules.LastTime
    ensures TableRules.WhyNotCome(TableRules.Pass(t, later), c.Player) == TableRules.WhyNotCome(t, c.Player)
    ensures TableRules.WhyNotSit(TableRules.Pass(t, later), c.Player, c.Choice) == TableRules.WhyNotSit(t, c.Player, c.Choice)
    ensures TableRules.WhyNotSetPrivacy(TableRules.Pass(t, later), c) == TableRules.WhyNotSetPrivacy(t, c)
    ensures TableRules.WhyNotInvite(TableRules.Pass(t, later), c, f) == TableRules.WhyNotInvite(t, c, f)
    ensures TableRules.WhyNotBoot(TableRules.Pass(t, later), c) == TableRules.WhyNotBoot(t, c)
    ensures TableRules.Pass(t, later).Invitations == t.Invitations
  {}
  lemma PlayNeverBars(t: TableState, c: TableCommand, f: TableFacts)
    requires TableRules.Sane(t)
    ensures TableRules.WhyNotPlay(t, c, f) != Refusal.Barred
  {}
  lemma PlayStays(t: TableState, c: TableCommand, f: TableFacts, later: int64)
    requires TableRules.Sane(t) && t.Now <= later <= TableRules.LastTime && TableRules.WhyNotPlay(t, c, f) == Refusal.None
    ensures TableRules.WhyNotPlay(TableRules.Pass(t, later), c, f) == Refusal.None
  {
    var soon := TableRules.Pass(t, later);
    var seat := TableRules.SeatOf(t, c.Player);
    assert TableRules.SeatOf(soon, c.Player) == seat && seat >= 0;
    if TableRules.IsRunning(t) {
      MoveStays(t, c, f, seat, later);
      EndAloneStays(t, seat, later);
      assert TableRules.WhyNotCancel(t, c, seat) == Refusal.None ==> TableRules.WhyNotCancel(soon, c, seat) == Refusal.None by { hide TableRules.MayEndAlone; }
    }
    hide TableRules.WhyNotMove, TableRules.WhyNotCancel;
  }
  lemma MoveStays(t: TableState, c: TableCommand, f: TableFacts, seat: int32, later: int64)
    requires TableRules.Sane(t) && t.Now <= later <= TableRules.LastTime && seat in {0, 1}
    ensures TableRules.WhyNotMove(TableRules.Pass(t, later), c, f, seat) == TableRules.WhyNotMove(t, c, f, seat)
  {}
  lemma EndAloneStays(t: TableState, seat: int32, later: int64)
    requires TableRules.Sane(t) && t.Now <= later <= TableRules.LastTime && seat in {0, 1}
    ensures TableRules.MayEndAlone(t, seat) ==> TableRules.MayEndAlone(TableRules.Pass(t, later), seat)
  {}
  lemma OnlyPasses(t: TableState, now: int64)
    requires Valid(t) && t.Now <= now <= TableRules.LastTime && now < TableRules.Due(t)
    ensures TableRules.Advance(t, now) == TableRules.Pass(t, now) && Valid(TableRules.Pass(t, now))
  { SameAdvance(t, now); }
  lemma TimeOnTheScreen(t: TableState, v: int32, c: TableCommand, f: TableFacts, now: int64, later: int64)
    requires Valid(t) && c.Player == v != 0 && t.Now <= now <= later <= TableRules.LastTime && later < TableRules.Due(t)
    requires TableRules.WhyNot(TableRules.Pass(Screens.Seen(t, v), now), c, f) == Refusal.None
    ensures TableRules.WhyNot(TableRules.Advance(t, later), c, f) == Refusal.None || (HiddenBoot(t, v) && TableRules.WhyNot(TableRules.Advance(t, later), c, f) == Refusal.Barred)
  {
    SeenLater(t, v, now);
    OnlyPasses(t, now); OnlyPasses(t, later);
    var soon := TableRules.Pass(t, now);
    T45_SameAnswer(soon, v, c, f);
    StillAllowed(soon, c, f, later);
    PassTwice(t, now, later);
    assert soon.Barred == t.Barred && soon.Told == t.Told;
    hide TableRules.WhyNot, Screens.Seen, Valid, TableRules.Pass, TableRules.Advance;
  }
  lemma PassTwice(t: TableState, now: int64, later: int64)
    requires TableRules.Sane(t) && t.Now <= now <= later <= TableRules.LastTime
    ensures TableRules.Pass(TableRules.Pass(t, now), later) == TableRules.Pass(t, later)
  {}

  // The news left the server as the table changed, and took `there` to arrive; `elapsed` after that the player gave a command
  // their screen offered, and it took `back`. If the two delays together are no more than the stated one and nobody else did
  // anything meanwhile, the server takes it: always, for a move; and for anything else unless it answers a request that lapsed
  // because the turn's time ran out, or the game had ended by itself (T34_ByItself: its start wasn't confirmed, or both
  // players had been gone three minutes) before the news of that reached them.
  lemma T45_OfferedIsTaken(t: TableState, v: int32, c: TableCommand, fits: bool, there: int64, elapsed: int64, back: int64, f: TableFacts)
    requires Valid(t) && c.Player == v != 0 && 0 <= there && 0 <= elapsed && 0 <= back && there + back <= TableRules.Delay && t.Now + there + elapsed + back <= TableRules.LastTime
    requires Screens.Offers(Screens.Seen(t, v), c, fits, elapsed) && f.Fits == fits && f.Reaches
    ensures var at := t.Now + there + elapsed + back;
      TableRules.WhyNot(TableRules.Advance(t, at), c, f) == Refusal.None || (HiddenBoot(t, v) && TableRules.WhyNot(TableRules.Advance(t, at), c, f) == Refusal.Barred)
        || (!Screens.IsMove(c.Kind) && TableRules.Due(t) <= at && c.Kind in {TableCommandKind.Agree, TableCommandKind.Refuse})
        || (!Screens.IsMove(c.Kind) && TableRules.IsRunning(t) && !TableRules.IsRunning(TableRules.Advance(t, at)))
  {
    var at := t.Now + there + elapsed + back;
    OfferedMeans(t, v, c, fits, elapsed, f);
    if Screens.IsMove(c.Kind) { MoveInTime(t, v, c, fits, elapsed, at); }
    if at < TableRules.Due(t) { TimeOnTheScreen(t, v, c, f, t.Now + elapsed, at); }
    else if c.Kind !in {TableCommandKind.Agree, TableCommandKind.Refuse} && (TableRules.IsRunning(t) ==> TableRules.IsRunning(TableRules.Advance(t, at))) { NewsOnItsWay(t, v, c, f, t.Now + elapsed, at); }
    hide *;
    reveal HiddenBoot, TableRules.Delay;
  }
  // The turn's time has run out at the table, and the screen doesn't know yet.
  lemma NewsOnItsWay(t: TableState, v: int32, c: TableCommand, f: TableFacts, now: int64, later: int64)
    requires Valid(t) && c.Player == v != 0 && t.Now <= now <= later <= TableRules.LastTime && !Screens.IsMove(c.Kind) && c.Kind !in {TableCommandKind.Agree, TableCommandKind.Refuse}
    requires TableRules.IsRunning(t) ==> TableRules.IsRunning(TableRules.Advance(t, later))
    requires TableRules.WhyNot(TableRules.Pass(Screens.Seen(t, v), now), c, f) == Refusal.None
    ensures TableRules.WhyNot(TableRules.Advance(t, later), c, f) == Refusal.None || (HiddenBoot(t, v) && TableRules.WhyNot(TableRules.Advance(t, later), c, f) == Refusal.Barred)
  {
    var r, soon, after := AsTable(t), TableRules.Pass(t, now), TableRules.Advance(t, later);
    SeenLater(t, v, now);
    PassStands(t, now);
    T45_SameAnswer(soon, v, c, f);
    SameAdvance(t, later);
    if TableRules.WhyNot(soon, c, f) == Refusal.None {
      SameAnswer(soon, c, f);
      NotForThisTurn(c);
      WH.T45_TimeTakesNothing(r, now, later, v, AsCommand(c), AsFacts(f));
      TR.LaterIsReached(r, later);
      OpeningLater(t, later);
      SameAnswer(after, c, f);
    } else { StillBarred(t, c, f, now, later); }
    hide TableRules.WhyNot, Screens.Seen, TableRules.Pass, TableRules.Advance, Fits, T.Allowed, T.Later, T.Wait, TR.PeopleFit, TR.PlayFits, AsTable, AsCommand;
  }
  lemma PassStands(t: TableState, now: int64)
    requires Valid(t) && t.Now <= now <= TableRules.LastTime
    ensures var soon := TableRules.Pass(t, now); Stands(soon) && AsTable(soon) == T.Wait(AsTable(t), now) && soon.Barred == t.Barred && soon.Told == t.Told && soon.Opening == t.Opening
  { SamePass(t, now); }
  lemma NotForThisTurn(c: TableCommand)
    requires Means(c) && !Screens.IsMove(c.Kind) && c.Kind !in {TableCommandKind.Agree, TableCommandKind.Refuse}
    ensures !WH.ForThisTurn(AsCommand(c))
  {}
  lemma OpeningLater(t: TableState, later: int64)
    requires Valid(t) && t.Now <= later <= TableRules.LastTime
    ensures TableRules.Advance(t, later).Opening == t.Opening
  { SameAdvance(t, later); RS.SettingsLater(AsTable(t), later); }
  lemma StillBarred(t: TableState, c: TableCommand, f: TableFacts, now: int64, later: int64)
    requires Valid(t) && c.Player != 0 && t.Now <= now <= later <= TableRules.LastTime && TableRules.WhyNot(TableRules.Pass(t, now), c, f) == Refusal.Barred
    requires TableRules.IsRunning(t) ==> TableRules.IsRunning(TableRules.Advance(t, later))
    ensures TableRules.WhyNot(TableRules.Advance(t, later), c, f) == Refusal.Barred
  {
    var soon, after, r := TableRules.Pass(t, now), TableRules.Advance(t, later), AsTable(t);
    PassStands(t, now);
    OnlyComing(soon, c, f);
    SameAdvance(t, later);
    OpeningLater(t, later);
    RS.InvitedLater(r, later);
    RS.SettingsLater(r, later);
    if TableRules.IsRunning(t) { RT.KeptOnlyGrows(r, later, 0); } else { assert T.Later(r, later) == T.Wait(r, later); }
    assert after.There == t.There && after.Barred == t.Barred && after.Invitations.Keys == t.Invitations.Keys by { assert AsTable(after).invitations == r.invitations; }
    if TableRules.IsRunning(t) { assert AsTable(after).play.whose == r.play.whose; SameOwners(t, after, c.Player); }
    assert !TableRules.IsClosed(after) && !TableRules.HasPlace(after, c.Player);
    BarredIs(after, c, f);
  }
  lemma OnlyComing(t: TableState, c: TableCommand, f: TableFacts)
    requires TableRules.Sane(t) && TableRules.WhyNot(t, c, f) == Refusal.Barred
    ensures c.Kind in {TableCommandKind.Come, TableCommandKind.Accept} && c.Opening == t.Opening && !TableRules.IsClosed(t) && c.Player !in t.There && c.Player in t.Barred && !TableRules.HasPlace(t, c.Player)
    ensures c.Kind == TableCommandKind.Accept ==> c.Player in t.Invitations
  { if c.Kind !in {TableCommandKind.Come, TableCommandKind.Accept} { PlayNeverBars(t, c, f); } hide TableRules.WhyNotPlay; }
  lemma BarredIs(t: TableState, c: TableCommand, f: TableFacts)
    requires TableRules.Sane(t) && c.Kind in {TableCommandKind.Come, TableCommandKind.Accept} && c.Opening == t.Opening && !TableRules.IsClosed(t) && c.Player !in t.There && c.Player in t.Barred && !TableRules.HasPlace(t, c.Player)
    requires c.Kind == TableCommandKind.Accept ==> c.Player in t.Invitations
    ensures TableRules.WhyNot(t, c, f) == Refusal.Barred
  {}
  lemma SameOwners(t: TableState, u: TableState, p: int32)
    requires Stands(t) && Stands(u) && p != 0 && TableRules.IsRunning(t) && TableRules.IsRunning(u) && AsTable(t).play.whose == AsTable(u).play.whose && t.Settings == u.Settings
    ensures TableRules.HasPlace(t, p) == TableRules.HasPlace(u, p)
  { SamePlace(t, p); SamePlace(u, p); }
  lemma OfferedMeans(t: TableState, v: int32, c: TableCommand, fits: bool, elapsed: int64, f: TableFacts)
    requires Valid(t) && 0 <= elapsed && t.Now + elapsed <= TableRules.LastTime && f.Fits == fits && f.Reaches
    requires Screens.Offers(Screens.Seen(t, v), c, fits, elapsed)
    ensures TableRules.WhyNot(TableRules.Pass(Screens.Seen(t, v), t.Now + elapsed), c, f) == Refusal.None
  {
    FactsDontMatter(TableRules.Pass(Screens.Seen(t, v), t.Now + elapsed), c, TableFacts(fits, false, true, 0), f);
    hide TableRules.WhyNot, Valid, TableRules.Pass;
  }
  lemma FactsDontMatter(t: TableState, c: TableCommand, f: TableFacts, g: TableFacts)
    requires TableRules.Sane(t) && f.Fits == g.Fits && f.Reaches == g.Reaches
    ensures TableRules.WhyNot(t, c, f) == TableRules.WhyNot(t, c, g)
  {}
  // T33: "A shot or choice sent before the player's own screen shows zero is never too late".
  lemma MoveInTime(t: TableState, v: int32, c: TableCommand, fits: bool, elapsed: int64, at: int64)
    requires Valid(t) && c.Player == v != 0 && 0 <= elapsed && t.Now + elapsed <= at <= t.Now + elapsed + TableRules.Delay && at <= TableRules.LastTime
    requires Screens.IsMove(c.Kind) && Screens.Offers(Screens.Seen(t, v), c, fits, elapsed)
    ensures at < TableRules.Due(t)
  {
    var seen := Screens.Seen(t, v);
    if v !in t.There { NotSeated(t, v); }
    assert seen.Seat0 == t.Seat0 && seen.Seat1 == t.Seat1 && seen.Since == t.Since && seen.Now == t.Now;
    assert TableRules.IsConfirmed(t) && !TableRules.IsDeserted(t);
    assert seen.Game == t.Game;
  }
  // And whatever the rules allow a player at any moment is offered to them then, by the latest news they have had, however long
  // ago: a move, for as long as their screen's clock runs.
  lemma T45_AllIsOffered(t: TableState, v: int32, c: TableCommand, f: TableFacts, elapsed: int64)
    requires Valid(t) && c.Player == v != 0 && f.Reaches && 0 <= elapsed && t.Now + elapsed <= TableRules.LastTime && t.Now + elapsed < TableRules.Due(t)
    requires TableRules.WhyNot(TableRules.Advance(t, t.Now + elapsed), c, f) == Refusal.None
    ensures TableRules.Sane(Screens.Seen(t, v)) && Screens.Seen(t, v).Now == t.Now
    ensures var seen := Screens.Seen(t, v); (!TableRules.HasClock(seen) || !Screens.IsMove(c.Kind) || Screens.TimeShown(seen, elapsed) > 0 ==> Screens.Offers(seen, c, f.Fits, elapsed))
  {
    hide *;
    var now, seen, facts := t.Now + elapsed, Screens.Seen(t, v), TableFacts(f.Fits, false, true, 0);
    SeenIsSane(t, v);
    OnlyPasses(t, now);
    var soon := TableRules.Pass(t, now);
    SeenIsSane(soon, v);
    ValidStands(soon);
    T45_SameAnswer(soon, v, c, f);
    SeenLater(t, v, now);
    FactsDontMatter(Screens.Seen(soon, v), c, facts, f);
    assert seen.Now + elapsed == now;
    assert TableRules.WhyNot(TableRules.Pass(seen, now), c, facts) == Refusal.None;
    reveal Screens.Offers, CSharp.Add64;
  }
  lemma SeenIsSane(t: TableState, v: int32) requires Valid(t) ensures TableRules.Sane(t) && TableRules.Sane(Screens.Seen(t, v)) && Screens.Seen(t, v).Now == t.Now {}
  lemma ValidStands(t: TableState) requires Valid(t) ensures Stands(t) {}
  // T33: "a screen offers it only while its clock hasn't run out": a move, and nothing but a move.
  lemma T33_OnlyWhileItShows(seen: TableState, c: TableCommand, fits: bool, elapsed: int64)
    requires TableRules.Sane(seen) && 0 <= elapsed && seen.Now + elapsed <= TableRules.LastTime && Means(c)
    ensures Screens.IsMove(c.Kind) <==> AsCommand(c).Moves?
    ensures Screens.Offers(seen, c, fits, elapsed) && AsCommand(c).Moves? && TableRules.HasClock(seen) ==> Screens.TimeShown(seen, elapsed) > 0
  {}

  // ---- T33: the clock on the screen ----

  // T16: "the time left (within a stated error)": never more than there is, and less by no more than the stated delay.
  lemma T16_TimeLeft(t: TableState, v: int32, there: int64, elapsed: int64)
    requires Valid(t) && v in t.There && TableRules.HasClock(t) && 0 <= there <= TableRules.Delay && 0 <= elapsed && t.Now + there + elapsed <= TableRules.LastTime
    ensures var left := TableRules.TurnEnds(t) - (t.Now + there + elapsed); var shown := Screens.TimeShown(Screens.Seen(t, v), elapsed);
      shown <= (if left < 0 then 0 else left) && left <= shown + TableRules.Delay
  {}

  // ---- T28: "nobody seated in a rated game resigns or leaves it by choice, however they do it, without being asked first" ----

  lemma T28_AskedFirst(t: TableState, v: int32, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player == v != 0 && v in t.There && c.Kind in {TableCommandKind.Resign, TableCommandKind.Leave, TableCommandKind.Stand, TableCommandKind.LeaveRoom}
    ensures Screens.AsksFirst(Screens.Seen(t, v), v, c.Kind)
      <==> t.Settings.Rated && TableRules.IsRunning(t) && TableRules.SeatOf(t, v) >= 0 && TableRules.SeatAt(t, TableRules.SeatOf(t, v)).Confirmed
  {}
  // Once both have confirmed, that is every seated player.
  lemma T28_EverySeatedPlayer(t: TableState, v: int32)
    requires Valid(t) && v != 0 && t.Settings.Rated && TableRules.IsConfirmed(t) && TableRules.SeatOf(t, v) >= 0
    ensures Screens.AsksFirst(Screens.Seen(t, v), v, TableCommandKind.Leave)
  { ConfirmedBoth(t); SameSeats(t, v); assert v in t.There by { var seat :| seat in AsTable(t).seated && AsTable(t).seated[seat] == v; } }
  lemma ConfirmedBoth(t: TableState)
    requires Valid(t) && t.Settings.Rated && TableRules.IsConfirmed(t)
    ensures t.Seat0.Confirmed && t.Seat1.Confirmed
  { var both := AsTable(t).play.confirmed; assert both == {0, 1}; assert 0 in both && 1 in both; }

  // ---- T43 and T45: who is told what ----

  // "The invitation is shown to them", "whoever invited them is told", a boot "tells them", and a player hears that their
  // opponent won't cancel: each goes to just those players, every time it happens, and to nobody else.
  lemma T45_JustThoseAreTold(t: TableState, c: TableCommand, f: TableFacts, v: int32)
    requires Valid(t) && c.Player != 0 && v != 0 && TableRules.WhyNot(t, c, f) == Refusal.None
    requires c.Kind == TableCommandKind.Refuse ==> TableRules.SeatOf(t, c.Player) >= 0
    ensures Screens.Told(t, c, v) == Notice.Invited <==> c.Kind == TableCommandKind.Invite && c.Other == v
    ensures Screens.Told(t, c, v) == Notice.Declined <==> c.Kind == TableCommandKind.Decline && v in t.Invitations[c.Player]
    ensures Screens.Told(t, c, v) == Notice.Booted <==> c.Kind == TableCommandKind.Boot && c.Other == v && v in t.There
    ensures Screens.Told(t, c, v) == Notice.WontCancel <==> c.Kind == TableCommandKind.Refuse && AsTable(t).play.Play? && T.Other(T.SeatOf(AsTable(t), c.Player)) in AsTable(t).play.whose && AsTable(t).play.whose[T.Other(T.SeatOf(AsTable(t), c.Player))] == v
  {
    SameAnswer(t, c, f);
    SameSeats(t, c.Player);
    if c.Kind == TableCommandKind.Refuse { assert AsCommand(c).Answer?; assert T.Confirmed(AsTable(t)); }
  }
  // "if they aren't in the room, or ... have turned invitations off or ignore the host, the host is told that it didn't reach
  // them": and the answer means just that.
  lemma T43_HostIsTold(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && c.Kind == TableCommandKind.Invite && c.Opening == t.Opening && t.Host == c.Player && c.Other !in {0, c.Player}
    ensures TableRules.WhyNot(t, c, f) == if f.Reaches then Refusal.None else Refusal.NotReached
  { SameClosed(t); assert t.There != [] by { assert TR.PeopleFit(AsTable(t)); assert AsTable(t).host == {t.Host}; } }

  // ---- T45: "No message ever tells anyone of something that didn't happen" ----

  lemma T45_TrueNotices(t: TableState, c: TableCommand, f: TableFacts, v: int32)
    requires Valid(t) && c.Player != 0 && v != 0 && TableRules.WhyNot(t, c, f) == Refusal.None
    requires c.Kind == TableCommandKind.Refuse ==> TableRules.SeatOf(t, c.Player) >= 0
    ensures var after := TableRules.Do(t, c, f);
      match Screens.Told(t, c, v)
      case Invited => c.Player == t.Host && v in after.Invited && v in after.Invitations && t.Host in after.Invitations[v]
      case Declined => c.Player in t.Invitations && v in t.Invitations[c.Player] && c.Player !in after.Invitations
      case Booted => v in t.There && v !in after.There && v in after.Barred
      case WontCancel => exists seat :: seat in {0, 1} && TableRules.SeatAt(t, seat).Owner == v && TableRules.SeatAt(t, seat).Request != 0 && TableRules.SeatAt(after, seat).Request == 0 && TableRules.SeatAt(after, seat).Refused
      case None => true
  {
    SameAnswer(t, c, f);
    if Screens.Told(t, c, v) == Notice.Booted { SameDo(t, c, f); RS.T43_Booting(AsTable(t), c.Player, v, AsFacts(f)); }
  }
}
