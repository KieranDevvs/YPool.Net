include "WholeGame.dfy"
include "TableReached.dfy"
// The game's code for the table (TableRules in Kernel.dfy, made from the C#) does exactly what the rules in TheTable.dfy say:
// it allows the same commands, and does the same with them.
module SameTable {
  import opened CSharp
  import opened KernelTypes
  import opened Scoring
  import SameRules
  import SameJudge
  import PoolRules
  import TableRules
  import R = TheRules
  import P = RulesOfPlay
  import T = TheTable
  import TR = TableReached

  function AsSettings(s: TableSettings): T.Settings
  {
    T.Settings(s.Kind == GameKind.NineBall, s.Training, s.Rated, if s.Timer == 0 then T.Untimed else T.Seconds(s.Timer), s.Forfeits)
  }
  function AsPrivacy(p: TablePrivacy): T.Privacy
  {
    match p case Public => T.Public case Protected => T.Protected case Private => T.Private
  }
  // What each seat has, if it has it.
  function Have<A>(in0: bool, a: A, in1: bool, b: A): map<int, A>
  {
    if in0 then (if in1 then map[0 := a, 1 := b] else map[0 := a]) else (if in1 then map[1 := b] else map[])
  }
  function Which(in0: bool, in1: bool): set<int> { (if in0 then {0} else {}) + (if in1 then {1} else {}) }
  function AsPlayer(p: int): set<int> { if p == 0 then {} else {p} }

  function AsPlay(t: TableState): T.Play
  {
    if t.Game.Phase == RulesPhase.Over then T.None
    else T.Play(t.GameNumber, AsGame(t.Game), Have(t.Seat0.Owner != 0, t.Seat0.Owner, t.Seat1.Owner != 0, t.Seat1.Owner),
                Which(t.Seat0.Confirmed, t.Seat1.Confirmed), t.Turn, t.Since, map[0 := t.Seat0.Kept, 1 := t.Seat1.Kept],
                Have(t.Seat0.Request != 0, T.Request(t.Seat0.Request, t.Seat0.ToLeave), t.Seat1.Request != 0, T.Request(t.Seat1.Request, t.Seat1.ToLeave)),
                Which(t.Seat0.Refused, t.Seat1.Refused), t.First, t.Struck, t.SameStart)
  }
  function AsLast(t: TableState): T.Last
  {
    if t.Game.Phase != RulesPhase.Over || (t.Last0 == 0 && t.Last1 == 0) then T.Never
    else T.Last(t.GameNumber, Have(t.Last0 != 0, t.Last0, t.Last1 != 0, t.Last1), t.First, t.Struck, AsOne(t.Game.Winner))
  }
  function AsSeated(a: int, b: int): map<int, int> { Have(a != 0, a, b != 0, b) }
  function AsPressed(a: int, b: int): map<int, int> { Have(a >= 0, a, b >= 0, b) }
  function AsTable(t: TableState): T.Table
  {
    T.Table(t.Opening, AsSettings(t.Settings), t.Now, AsPrivacy(t.Privacy), t.There, AsPlayer(t.Host), t.Invited, t.Barred, t.Told, t.Unaware, t.Invitations,
            AsSeated(t.Seat0.Sitter, t.Seat1.Sitter), AsPressed(t.Seat0.Pressed, t.Seat1.Pressed), t.Empty, AsPlay(t), AsLast(t), t.GameNumber, t.Turn, t.Requests)
  }

  // How the code writes a table down: 0 for nobody, and nothing left over from a game that has ended.
  ghost predicate SeatFits(s: Seat, running: bool)
  {
    && (!running ==> s == Seat(s.Sitter, 0, s.Pressed, false, 0, 0, false, false))
    && (s.Request == 0 ==> !s.ToLeave) && s.Pressed >= -1
  }
  ghost predicate Fits(t: TableState)
  {
    && Scoring.Valid(t.Game) && t.Game.Kind == t.Settings.Kind && t.Game.Training == t.Settings.Training
    && 0 !in t.There && 0 !in t.Invited && 0 !in t.Barred
    && SeatFits(t.Seat0, TableRules.IsRunning(t)) && SeatFits(t.Seat1, TableRules.IsRunning(t))
    && t.First in {0, 1} && t.GameNumber >= 0 && t.Turn >= 0 && t.Requests >= 0
    && (t.Settings.Training ==> t.Last1 == 0) && (!t.Settings.Training ==> (t.Last0 == 0 <==> t.Last1 == 0))
  }
  ghost predicate Valid(t: TableState)
  {
    TableRules.Sane(t) && t.Now < TableRules.Due(t) && Fits(t) && TR.Reached(AsTable(t))
  }

  // The same, but for whatever is due and hasn't happened yet: how a table looks on a screen that the news hasn't reached.
  ghost predicate Stands(t: TableState)
  {
    TableRules.Sane(t) && Fits(t) && T.Whole(AsTable(t)) && TR.PeopleFit(AsTable(t)) && TR.PlayFits(AsTable(t))
  }

  function AsFacts(f: TableFacts): T.Facts { T.Facts(f.Fits, f.IsBreak, f.Reaches, f.Draw) }
  // Commands the wire can carry that mean nothing at all: a group or a privacy there isn't, and nobody for somebody.
  predicate Means(c: TableCommand)
  {
    && c.Player != 0
    && (c.Kind == TableCommandKind.ChooseGroup ==> c.Choice in {1024, 2048})
    && (c.Kind == TableCommandKind.SetPrivacy ==> c.Choice in {0, 1, 2})
    && (c.Kind in {TableCommandKind.Invite, TableCommandKind.Boot} ==> c.Other != 0)
  }
  function AsCommand(c: TableCommand): T.Command
    requires Means(c)
  {
    match c.Kind
    case Come => T.Come case Accept => T.Accept case Decline => T.Decline case Leave => T.Leave case LeaveRoom => T.LeaveRoom
    case Sit => T.Sit(c.Choice) case Stand => T.Stand
    case Start => T.Start(c.Other) case Confirm => T.Confirm(c.Game)
    case Strike => T.Moves(c.Game, c.Turn, T.Strike(c.Choice))
    case PlaceBall => T.Moves(c.Game, c.Turn, T.Place(c.Choice))
    case CallPocket => T.Moves(c.Game, c.Turn, T.Call(c.Choice))
    case ChooseGroup => T.Moves(c.Game, c.Turn, T.Choose(if c.Choice == 1024 then R.Solids else R.Stripes))
    case Rerack => T.Rerack(c.Game) case Resign => T.Resign(c.Game)
    case AskToCancel => T.Ask(c.Game, c.ToLeave)
    case Agree => T.Answer(c.Game, c.Choice, true) case Refuse => T.Answer(c.Game, c.Choice, false)
    case CancelAlone => T.EndAlone(c.Game, c.Other, false) case Forfeit => T.EndAlone(c.Game, c.Other, true)
    case SetPrivacy => T.SetPrivacy(if c.Choice == 0 then T.Public else if c.Choice == 1 then T.Protected else T.Private)
    case Invite => T.Invite(c.Other) case Boot => T.Boot(c.Other)
  }

  // ---- the same questions have the same answers ----

  lemma SameSeats(t: TableState, p: int32)
    requires Stands(t) && p != 0
    ensures T.Seated(AsTable(t), p) <==> TableRules.SeatOf(t, p) >= 0
    ensures TableRules.SeatOf(t, p) >= 0 ==> TableRules.SeatOf(t, p) == T.SeatOf(AsTable(t), p)
  {
    var m := AsTable(t).seated;
    if t.Seat0.Sitter == p { assert 0 in m && m[0] == p; }
    if t.Seat1.Sitter == p { assert 1 in m && m[1] == p; }
  }
  lemma SamePlace(t: TableState, p: int32)
    requires Stands(t) && p != 0
    ensures T.HasPlace(AsTable(t), p) <==> TableRules.HasPlace(t, p)
  {
    if TableRules.IsRunning(t) {
      var m := AsTable(t).play.whose;
      if t.Seat0.Owner == p { assert 0 in m && m[0] == p; }
      if t.Seat1.Owner == p { assert 1 in m && m[1] == p; }
    }
  }
  lemma SameCome(t: TableState, p: int32)
    requires Stands(t) && p != 0
    ensures TableRules.WhyNotCome(t, p) == Refusal.None <==> T.MayCome(AsTable(t), p)
  { SamePlace(t, p); }
  lemma SameSit(t: TableState, p: int32, seat: int32)
    requires Stands(t) && p != 0
    ensures TableRules.WhyNotSit(t, p, seat) == Refusal.None <==> T.MaySit(AsTable(t), p, seat)
  { SameSeats(t, p); }
  lemma SameMayEndAlone(t: TableState, seat: int32)
    requires Stands(t) && seat in {0, 1}
    ensures TableRules.MayEndAlone(t, seat) == T.MayEndAlone(AsTable(t), seat)
  {}

  lemma SameMove(t: TableState, c: TableCommand, f: TableFacts, seat: int32)
    requires Stands(t) && Means(c) && seat in {0, 1} && AsCommand(c).Moves? && TableRules.IsRunning(t)
    ensures TableRules.WhyNotMove(t, c, f, seat) == Refusal.None <==> c.Turn == t.Turn && T.MoveAllowed(AsGame(t.Game), seat, AsCommand(c).move, f.Fits)
  {
    SameRules.SameCallsPocket(t.Game);
    if TableRules.IsBall(c.Choice) { SameRules.SameMayPlace(t.Game, seat, c.Choice); BallSets.SetHas(t.Game.OnTable, c.Choice); }
    hide PoolRules.MayPlace, PoolRules.CallsPocket;
  }

  lemma SameCancel(t: TableState, c: TableCommand, seat: int32)
    requires Stands(t) && Means(c) && seat in {0, 1} && TableRules.IsConfirmed(t) && !t.Settings.Training
    requires c.Kind in {TableCommandKind.AskToCancel, TableCommandKind.Agree, TableCommandKind.Refuse, TableCommandKind.CancelAlone, TableCommandKind.Forfeit}
    requires TableRules.SeatAt(t, seat).Sitter == c.Player && c.Game == t.GameNumber
    ensures TableRules.WhyNotCancel(t, c, seat) == Refusal.None <==> T.Allowed(AsTable(t), c.Player, AsCommand(c), T.Facts(true, true, true, 0))
  {
    SameSeats(t, c.Player); SameMayEndAlone(t, seat);
    assert TableRules.SeatOf(t, c.Player) == seat;
    assert c.Player in t.There;
  }

  lemma SamePlay(t: TableState, c: TableCommand, f: TableFacts)
    requires Stands(t) && c.Player != 0 && !TableRules.IsClosed(t) && Means(c)
    requires c.Kind !in {TableCommandKind.Come, TableCommandKind.Accept, TableCommandKind.Decline, TableCommandKind.Leave, TableCommandKind.LeaveRoom, TableCommandKind.Sit,
                         TableCommandKind.SetPrivacy, TableCommandKind.Invite, TableCommandKind.Boot}
    ensures TableRules.WhyNotPlay(t, c, f) == Refusal.None <==> T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
  {
    SameSeats(t, c.Player);
    var seat := TableRules.SeatOf(t, c.Player);
    if seat >= 0 {
      if c.Kind == TableCommandKind.Confirm { }
      else if AsCommand(c).Moves? { if TableRules.IsRunning(t) { SameMove(t, c, f, seat); } }
      else if TableRules.IsConfirmed(t) && !t.Settings.Training && c.Game == t.GameNumber
        && c.Kind in {TableCommandKind.AskToCancel, TableCommandKind.Agree, TableCommandKind.Refuse, TableCommandKind.CancelAlone, TableCommandKind.Forfeit} {
        SameCancel(t, c, seat);
      }
    }
    hide TableRules.WhyNotMove, TableRules.WhyNotCancel;
  }

  // The code refuses exactly what the rules don't allow.
  lemma SameAnswer(t: TableState, c: TableCommand, f: TableFacts)
    requires Stands(t) && c.Player != 0
    ensures TableRules.WhyNot(t, c, f) == Refusal.None <==> Means(c) && c.Opening == t.Opening && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
  {
    if c.Opening == t.Opening && !TableRules.IsClosed(t) {
      SameCome(t, c.Player);
      if c.Kind == TableCommandKind.Sit { SameSit(t, c.Player, c.Choice); }
      if !Means(c) { NoMeaning(t, c, f); }
      else if c.Kind !in {TableCommandKind.Come, TableCommandKind.Accept, TableCommandKind.Decline, TableCommandKind.Leave, TableCommandKind.LeaveRoom, TableCommandKind.Sit,
                          TableCommandKind.SetPrivacy, TableCommandKind.Invite, TableCommandKind.Boot} { SamePlay(t, c, f); }
      hide TableRules.WhyNotPlay, TableRules.WhyNotCome, TableRules.WhyNotSit;
    }
  }
  lemma NoMeaning(t: TableState, c: TableCommand, f: TableFacts)
    requires Stands(t) && c.Player != 0 && !Means(c)
    ensures TableRules.WhyNot(t, c, f) != Refusal.None
  {}

  // ---- the same things happen ----

  lemma SameWithout(s: seq<int32>, p: int32) ensures WithoutFirst(s, p) == T.Without(s, p) {}

  lemma SameEmptySeat(t: TableState, seat: int32)
    requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && Fits(t) && seat in {0, 1} && TableRules.SeatAt(t, seat).Sitter != 0 && t.Seat0.Sitter != t.Seat1.Sitter
    ensures AsTable(TableRules.EmptySeat(t, seat)) == T.StoodUp(AsTable(t), TableRules.SeatAt(t, seat).Sitter)
    ensures Fits(TableRules.EmptySeat(t, seat))
  {
    var p := TableRules.SeatAt(t, seat).Sitter;
    var a, b := AsTable(TableRules.EmptySeat(t, seat)), T.StoodUp(AsTable(t), p);
    assert a.seated == b.seated;
    assert a.pressed == b.pressed;
  }

  // Off the table, once out of the seat.
  function GoneFrom(t: TableState, p: int32): TableState
  {
    var there := WithoutFirst(t.There, p);
    if there == [] then t.(There := there, Host := 0)
    else if t.Host == p then t.(There := there, Host := there[0], Invited := t.Invited + {there[0]}) else t.(There := there)
  }
  function RulesGoneFrom(t: T.Table, p: int): T.Table
  {
    var there := T.Without(t.there, p);
    var host := if there == [] then {} else if p in t.host then {there[0]} else t.host;
    t.(there := there, host := host, invited := t.invited + host)
  }
  lemma SameGoneFrom(t: TableState, p: int32)
    requires Fits(t) && p in t.There && t.Host in t.There && t.Host in t.Invited && forall q :: q in t.There ==> q != 0
    ensures AsTable(GoneFrom(t, p)) == RulesGoneFrom(AsTable(t), p)
    ensures Fits(GoneFrom(t, p))
  {
    SameWithout(t.There, p);
    WithoutFirstFewer(t.There, p);
    var there := WithoutFirst(t.There, p);
    if there != [] { assert there[0] in there; }
    assert AsTable(GoneFrom(t, p)).invited == RulesGoneFrom(AsTable(t), p).invited;
  }
  lemma WithoutFirstFewer(s: seq<int32>, p: int32) ensures forall q :: q in WithoutFirst(s, p) ==> q in s {}

  lemma SameTakeOff(t: TableState, p: int32)
    requires Valid(t)
    ensures AsTable(TableRules.TakeOff(t, p)) == T.TakenOff(AsTable(t), p)
    ensures Fits(TableRules.TakeOff(t, p))
  {
    if p in t.There {
      var seat := TableRules.SeatOf(t, p);
      var up := if seat >= 0 then TableRules.EmptySeat(t, seat) else t;
      SameSeats(t, p);
      if seat >= 0 { SittersApart(t); SameEmptySeat(t, seat); }
      HostIsThere(t);
      SameGoneFrom(up, p);
      assert TableRules.TakeOff(t, p) == GoneFrom(up, p);
      assert T.TakenOff(AsTable(t), p) == RulesGoneFrom(AsTable(up), p);
    }
  }
  lemma SittersApart(t: TableState)
    requires Valid(t)
    ensures t.Seat0.Sitter == t.Seat1.Sitter ==> t.Seat0.Sitter == 0
  {
    var m := AsTable(t).seated;
    if t.Seat0.Sitter != 0 && t.Seat1.Sitter != 0 { assert 0 in m && 1 in m && m[0] == t.Seat0.Sitter && m[1] == t.Seat1.Sitter; }
  }
  lemma HostIsThere(t: TableState)
    requires Valid(t) && t.There != []
    ensures t.Host in t.There && t.Host in t.Invited
  {}

  // t is the table while the game still runs, game what became of it.
  lemma SameEnd(t: TableState, game: RulesState)
    requires TableRules.Sane(t) && Fits(t) && TableRules.IsRunning(t) && game.Phase == RulesPhase.Over && Scoring.Valid(game) && game.Kind == t.Game.Kind && game.Training == t.Game.Training
    requires T.Whole(AsTable(t)) && TR.PeopleFit(AsTable(t)) && TR.PlayFits(AsTable(t))
    ensures AsTable(TableRules.End(t, game)) == T.Finish(AsTable(t), AsOne(game.Winner))
    ensures Valid(TableRules.End(t, game))
  {
    var ended := t.(Game := game, Last0 := t.Seat0.Owner, Last1 := t.Seat1.Owner, Seat0 := TableRules.Idle(t.Seat0.Sitter), Seat1 := TableRules.Idle(t.Seat1.Sitter));
    var mid := AsTable(t).(play := T.None, last := T.Last(t.GameNumber, AsTable(t).play.whose, t.First, t.Struck, AsOne(game.Winner)));
    assert AsTable(ended) == mid;
    assert TR.Reached(mid);
    assert (0 in AsTable(t).play.whose) == (t.Seat0.Owner != 0) && (1 in AsTable(t).play.whose) == (t.Seat1.Owner != 0);
    assert Valid(ended);
    var one := if t.Seat0.ToLeave then TableRules.TakeOff(ended, t.Seat0.Owner) else ended;
    if t.Seat0.ToLeave { SameTakeOff(ended, t.Seat0.Owner); TR.TakenOffIs(mid, t.Seat0.Owner); }
    assert Valid(one);
    if t.Seat1.ToLeave { SameTakeOff(one, t.Seat1.Owner); TR.TakenOffIs(AsTable(one), t.Seat1.Owner); }
  }

  // Cancelling and resigning, as the table does them.
  lemma SameCancelled(t: TableState)
    requires Valid(t) && TableRules.IsRunning(t)
    ensures AsTable(TableRules.End(t, PoolRules.Cancel(t.Game))) == T.Finish(AsTable(t), {}) && Valid(TableRules.End(t, PoolRules.Cancel(t.Game)))
  { SameRules.SameCancel(t.Game); SameEnd(t, PoolRules.Cancel(t.Game)); }
  lemma SameResigned(t: TableState, seat: int32)
    requires Valid(t) && TableRules.IsRunning(t) && seat in {0, 1}
    ensures AsTable(TableRules.End(t, PoolRules.Resign(t.Game, seat))) == T.Finish(AsTable(t), if t.Settings.Training then {} else {T.Other(seat)})
    ensures Valid(TableRules.End(t, PoolRules.Resign(t.Game, seat)))
  { SameRules.SameResign(t.Game, seat); SameEnd(t, PoolRules.Resign(t.Game, seat)); }

  lemma SameStand(t: TableState, p: int32)
    requires Valid(t) && p != 0 && TableRules.SeatOf(t, p) >= 0
    ensures T.Seated(AsTable(t), p)
    ensures AsTable(TableRules.Stand(t, TableRules.SeatOf(t, p))) == T.StandsUp(AsTable(t), p) && Valid(TableRules.Stand(t, TableRules.SeatOf(t, p)))
  {
    SameSeats(t, p); SittersApart(t);
    var seat := TableRules.SeatOf(t, p);
    TR.StandsUpIs(AsTable(t), p);
    if t.Game.Phase == RulesPhase.Confirming && !TableRules.SeatAt(t, seat).Confirmed {
      SameCancelled(t);
      var off := TableRules.End(t, PoolRules.Cancel(t.Game));
      NobodyLeaves(t, PoolRules.Cancel(t.Game));
      SameEmptySeat(off, seat);
    } else { SameEmptySeat(t, seat); }
  }
  // Nobody has asked to cancel a game that hasn't started, so nobody leaves when it is called off.
  lemma NobodyLeaves(t: TableState, game: RulesState)
    requires Valid(t) && t.Game.Phase == RulesPhase.Confirming && game.Phase == RulesPhase.Over
    ensures var off := TableRules.End(t, game); off.Seat0.Sitter == t.Seat0.Sitter && off.Seat1.Sitter == t.Seat1.Sitter && off.There == t.There && off.Host == t.Host && off.Invited == t.Invited && off.Invitations == t.Invitations
  {
    var asked := AsTable(t).play.asked;
    if t.Seat0.Request != 0 { assert 0 in asked; }
    if t.Seat1.Request != 0 { assert 1 in asked; }
  }

  lemma SameLeave(t: TableState, p: int32)
    requires Valid(t) && p != 0 && p in t.There
    ensures AsTable(TableRules.Leave(t, p)) == T.Leaves(AsTable(t), p) && Valid(TableRules.Leave(t, p))
  {
    SameSeats(t, p);
    TR.LeavesIs(AsTable(t), p);
    if TableRules.SeatOf(t, p) >= 0 { SameStand(t, p); SameTakeOff(TableRules.Stand(t, TableRules.SeatOf(t, p)), p); }
    else { SameTakeOff(t, p); }
  }
  lemma SameComing(t: TableState, p: int32)
    requires Valid(t) && p != 0 && !TableRules.IsClosed(t) && T.MayCome(AsTable(t), p)
    ensures AsTable(TableRules.Come(t, p)) == T.Comes(AsTable(t), p) && Valid(TableRules.Come(t, p))
  {
    TR.ComesIs(AsTable(t), p);
    var a, b := AsTable(TableRules.Come(t, p)), T.Comes(AsTable(t), p);
    assert a.invited == b.invited && a.host == b.host && a.there == b.there && a.invitations == b.invitations;
  }

  lemma SameSitting(t: TableState, p: int32, seat: int32)
    requires Valid(t) && p != 0 && !TableRules.IsClosed(t) && seat in {0, 1} && T.MaySit(AsTable(t), p, seat)
    ensures AsTable(TableRules.Sit(t, p, seat)) == T.Sits(AsTable(t), p, seat) && Valid(TableRules.Sit(t, p, seat))
  {
    TR.SitsIs(AsTable(t), p, seat);
    SatIn(t, p, seat);
    if !TableRules.IsRunning(t) { }
    else if TableRules.SeatAt(t, seat).Owner == p { SatBack(t, p, seat); }
    else { SatNew(t, p, seat); }
  }
  lemma SatIn(t: TableState, p: int32, seat: int32)
    requires Valid(t) && p != 0 && seat in {0, 1} && T.MaySit(AsTable(t), p, seat)
    ensures var a, b := AsTable(TableRules.Sit(t, p, seat)), T.Sits(AsTable(t), p, seat); a.seated == b.seated && a.pressed == b.pressed && a.invited == b.invited
  {}
  lemma {:isolate_assertions} SatBack(t: TableState, p: int32, seat: int32)
    requires Valid(t) && p != 0 && seat in {0, 1} && T.MaySit(AsTable(t), p, seat) && TableRules.IsRunning(t) && TableRules.SeatAt(t, seat).Owner == p
    ensures AsTable(TableRules.Sit(t, p, seat)) == T.Sits(AsTable(t), p, seat) && Fits(TableRules.Sit(t, p, seat))
  {
    SatIn(t, p, seat);
    var a, b := AsTable(TableRules.Sit(t, p, seat)), T.Sits(AsTable(t), p, seat);
    assert seat in AsTable(t).play.whose && AsTable(t).play.whose[seat] == p;
    assert a.play.kept == b.play.kept;
    assert a.play == b.play;
  }
  lemma {:isolate_assertions} SatNew(t: TableState, p: int32, seat: int32)
    requires Valid(t) && p != 0 && seat in {0, 1} && T.MaySit(AsTable(t), p, seat) && TableRules.IsRunning(t) && TableRules.SeatAt(t, seat).Owner != p
    ensures AsTable(TableRules.Sit(t, p, seat)) == T.Sits(AsTable(t), p, seat) && Fits(TableRules.Sit(t, p, seat))
  {
    SatIn(t, p, seat);
    var r := AsTable(t);
    var a, b := AsTable(TableRules.Sit(t, p, seat)), T.Sits(r, p, seat);
    assert !(seat in r.play.whose && r.play.whose[seat] == p);
    assert a.play.whose == r.play.whose[seat := p];
    assert a.play.kept == map[0 := 0, 1 := 0];
    assert a.play.asked == map[];
    assert a.play.refused == r.play.refused - {seat};
    assert a.play.confirmed == if T.Confirmed(r) then r.play.confirmed else r.play.confirmed - {seat};
    assert a.play == b.play;
  }

  lemma SameStartOver(t: TableState, draw: int32)
    requires Valid(t) && !TableRules.IsRunning(t) && draw in {0, 1} && t.Seat0.Sitter != 0 && (t.Settings.Training <==> t.Seat1.Sitter == 0)
    ensures AsTable(TableRules.Start(t, draw)) == T.Starts(AsTable(t), draw) && Valid(TableRules.Start(t, draw))
  {
    var r := AsTable(t);
    SittersApart(t);
    assert r.seated.Keys == T.SeatsOf(r.settings);
    TR.StartsIs(r, draw);
    SamePlayedLast(t);
    SameRules.SameStart(t.Settings.Kind, t.Settings.Training, T.FirstTurn(r, draw));
    var a, b := AsTable(TableRules.Start(t, draw)), T.Starts(r, draw);
    SameFirst(t, draw);
    assert a.play.whose == b.play.whose;
    assert a.play == b.play;
    assert a.seated == b.seated && a.pressed == b.pressed;
    assert Fits(TableRules.Start(t, draw));
  }
  lemma TwoValues(m: map<int, int>, a: int, b: int)
    requires m == map[0 := a, 1 := b]
    ensures m.Values == {a, b}
  { assert m[0] == a && m[1] == b; }
  lemma SamePlayedLast(t: TableState)
    requires Valid(t) && !TableRules.IsRunning(t) && t.Seat0.Sitter != 0 && (t.Settings.Training <==> t.Seat1.Sitter == 0)
    ensures TableRules.PlayedLast(t) == T.SameTwo(AsTable(t))
    ensures TableRules.PlayedLast(t) ==> t.Last0 != t.Last1 && AsTable(t).last.whose == map[0 := t.Last0, 1 := t.Last1]
  {
    var r := AsTable(t);
    SittersApart(t);
    if !t.Settings.Training {
      assert r.seated == map[0 := t.Seat0.Sitter, 1 := t.Seat1.Sitter];
      TwoValues(r.seated, t.Seat0.Sitter, t.Seat1.Sitter);
      if t.Last0 != 0 {
        assert r.last.whose == map[0 := t.Last0, 1 := t.Last1];
        TwoValues(r.last.whose, t.Last0, t.Last1);
        if r.last.whose.Values == r.seated.Values { assert t.Last0 in r.seated.Values && t.Last1 in r.seated.Values && t.Seat0.Sitter in r.last.whose.Values && t.Seat1.Sitter in r.last.whose.Values; }
      }
    }
  }
  lemma SameFirst(t: TableState, draw: int32)
    requires Valid(t) && !TableRules.IsRunning(t) && draw in {0, 1} && t.Seat0.Sitter != 0 && (t.Settings.Training <==> t.Seat1.Sitter == 0)
    ensures TableRules.Start(t, draw).First == T.FirstTurn(AsTable(t), draw)
    ensures TableRules.Start(t, draw).SameStart == (T.SameTwo(AsTable(t)) && T.CalledOff(AsTable(t).last))
  {
    SamePlayedLast(t); SittersApart(t);
    var r := AsTable(t);
    if TableRules.PlayedLast(t) { assert r.seated[0] == t.Seat0.Sitter; }
  }
  lemma SamePress(t: TableState, p: int32, against: int32, draw: int32)
    requires Valid(t) && p != 0 && !TableRules.IsClosed(t) && T.MayStart(AsTable(t), p, against)
    ensures TableRules.SeatOf(t, p) >= 0
    ensures AsTable(TableRules.Press(t, TableRules.SeatOf(t, p), draw)) == T.Presses(AsTable(t), T.SeatOf(AsTable(t), p), draw) && Valid(TableRules.Press(t, TableRules.SeatOf(t, p), draw))
  {
    var r := AsTable(t);
    SameSeats(t, p); SittersApart(t);
    TR.PressesIs(r, p, against, draw);
    var seat := TableRules.SeatOf(t, p);
    SamePressed(t, PoolRules.OtherSeat(seat));
    assert (0 in r.seated) == (t.Seat0.Sitter != 0) && (1 in r.seated) == (t.Seat1.Sitter != 0);
    assert t.Settings.Training ==> 1 !in r.seated;
    if t.Settings.Training || !t.Settings.Rated || TableRules.HasPressed(t, PoolRules.OtherSeat(seat)) {
      SameStartOver(t, if draw == 0 then 0 else 1);
      assert T.Starts(r, draw) == T.Starts(r, if draw == 0 then 0 else 1);
    } else {
      assert AsTable(TableRules.Press(t, seat, draw)).pressed == T.Presses(r, seat, draw).pressed;
    }
  }
  lemma SamePressed(t: TableState, seat: int32)
    requires Valid(t) && seat in {0, 1}
    ensures TableRules.HasPressed(t, seat) == T.Counts(AsTable(t), seat)
  {}

  lemma SameConfirm(t: TableState, p: int32)
    requires Valid(t) && p != 0 && TableRules.SeatOf(t, p) >= 0 && t.Game.Phase == RulesPhase.Confirming && !TableRules.SeatAt(t, TableRules.SeatOf(t, p)).Confirmed
    ensures AsTable(TableRules.Confirm(t, TableRules.SeatOf(t, p))) == T.Confirms(AsTable(t), T.SeatOf(AsTable(t), p)) && Valid(TableRules.Confirm(t, TableRules.SeatOf(t, p)))
  {
    var r := AsTable(t);
    SameSeats(t, p);
    var seat := TableRules.SeatOf(t, p);
    assert (0 in r.play.confirmed) == t.Seat0.Confirmed && (1 in r.play.confirmed) == t.Seat1.Confirmed;
    TR.ConfirmsIs(r, p);
    SameRules.SameReady(t.Game);
    var a, b := AsTable(TableRules.Confirm(t, seat)), T.Confirms(r, seat);
    assert a.play.confirmed == b.play.confirmed;
    assert a.play == b.play;
  }

  lemma SameMoving(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && Means(c) && AsCommand(c).Moves? && TableRules.WhyNot(t, c, f) == Refusal.None
    requires T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures AsTable(TableRules.Do(t, c, f)) == T.Done(AsTable(t), c.Player, AsCommand(c), AsFacts(f)) && Fits(TableRules.Do(t, c, f))
  {
    var r := AsTable(t);
    SameSeats(t, c.Player);
    var seat := TableRules.SeatOf(t, c.Player);
    TR.MovedIs(r, seat, AsCommand(c).move, AsFacts(f));
    if c.Kind == TableCommandKind.Strike { SameStriking(t, seat, c.Choice, f); }
    else if c.Kind == TableCommandKind.PlaceBall { SameRules.SamePlace(t.Game, seat, c.Choice); SameKind(t.Game, seat, c.Choice, BallGroup.None); }
    else if c.Kind == TableCommandKind.CallPocket { SameRules.SameCall(t.Game, seat, c.Choice); }
    else {
      var group := TableRules.GroupNamed(c.Choice);
      SameRules.SameChoose(t.Game, seat, group);
      var a, b := AsTable(TableRules.Do(t, c, f)), T.Done(r, c.Player, AsCommand(c), AsFacts(f));
      assert a.play.kept == b.play.kept;
      assert a.play == b.play;
    }
  }
  lemma SameKind(g: RulesState, seat: int32, ball: int32, group: BallGroup)
    requires Scoring.Valid(g) && 0 <= ball < 32
    ensures PoolRules.Place(g, seat, ball).Kind == g.Kind && PoolRules.Place(g, seat, ball).Training == g.Training && PoolRules.Place(g, seat, ball).Phase == g.Phase
  {}
  lemma SameStriking(t: TableState, seat: int32, ball: int32, f: TableFacts)
    requires Valid(t) && seat in {0, 1} && 0 <= ball < 32 && PoolRules.MayStrike(t.Game, seat, ball) && T.MoveAllowed(AsGame(t.Game), seat, T.Strike(ball), f.Fits)
    ensures AsTable(TableRules.Strike(t, seat, ball, f.IsBreak)) == T.Moved(AsTable(t), seat, T.Strike(ball), AsFacts(f)) && Fits(TableRules.Strike(t, seat, ball, f.IsBreak))
  {
    SameRules.SameStrike(t.Game, seat, ball, f.IsBreak);
    var a, b := AsTable(TableRules.Strike(t, seat, ball, f.IsBreak)), T.Moved(AsTable(t), seat, T.Strike(ball), AsFacts(f));
    assert a.play.kept == b.play.kept;
    assert a.play.asked == b.play.asked;
    assert a.play.refused == b.play.refused;
    assert a.play == b.play;
  }

  lemma SameBoot(t: TableState, p: int32, who: int32)
    requires Valid(t) && who != 0 && who != p && T.Allowed(AsTable(t), p, T.Boot(who), T.Facts(true, true, true, 0))
    ensures AsTable(TableRules.Boot(t, who)) == T.Boots(AsTable(t), who) && Valid(TableRules.Boot(t, who))
  {
    var r := AsTable(t);
    TR.BootsIs(r, p, who);
    var here := who in t.There;
    var owns := t.Seat0.Owner == who || t.Seat1.Owner == who;
    if TableRules.IsRunning(t) {
      if t.Seat0.Owner == who { assert 0 in r.play.whose && r.play.whose[0] == who; }
      if t.Seat1.Owner == who { assert 1 in r.play.whose && r.play.whose[1] == who; }
      assert who in r.play.whose.Values <==> owns;
    }
    var off := t;
    if t.Game.Phase == RulesPhase.Confirming && owns {
      SameCancelled(t); NobodyLeaves(t, PoolRules.Cancel(t.Game));
      off := TableRules.End(t, PoolRules.Cancel(t.Game));
      TR.FinishOnRecord(r, who, here);
    }
    // As in TableReached: the record can as well be made afterwards.
    BootInTurn(t, who, off);
    BootAfter(t, p, who, off);
  }
  lemma {:isolate_assertions} BootAfter(t: TableState, p: int32, who: int32, off: TableState)
    requires Valid(t) && Valid(off) && who != 0 && who != t.Host && off.Host == t.Host && off.There == t.There && t.There != []
    requires TableRules.Boot(t, who) == OnRecord(if who in t.There then TableRules.TakeOff(TableRules.WithoutInvitation(off, who), who) else off, who, who in t.There)
    requires AsTable(off) == if T.Running(AsTable(t)) && !T.Confirmed(AsTable(t)) && who in AsTable(t).play.whose.Values then T.Finish(AsTable(t), {}) else AsTable(t)
    requires TR.Reached(T.Boots(AsTable(t), who))
    ensures AsTable(TableRules.Boot(t, who)) == T.Boots(AsTable(t), who) && Valid(TableRules.Boot(t, who))
  {
    var r := AsTable(t);
    var here := who in t.There;
    var plain := TableRules.WithoutInvitation(off, who);
    PlainIs(off, who);
    var barred := TR.OnRecord(r, who, here);
    var finished := if T.Running(r) && !T.Confirmed(r) && who in r.play.whose.Values then T.Finish(barred, {}) else barred;
    if T.Running(r) && !T.Confirmed(r) { TR.FinishOnRecord(r, who, here); }
    assert finished == TR.OnRecord(AsTable(off), who, here);
    assert T.Boots(r, who) == if here then T.TakenOff(T.Answered(finished, who), who) else finished;
    HostIsThere(off);
    if here {
      SameTakeOff(plain, who);
      assert who !in AsTable(plain).host;
      TR.TakenOffOnRecord(AsTable(plain), who);
      assert T.Answered(finished, who) == TR.OnRecord(AsTable(plain), who, true);
      SameRecord(TableRules.TakeOff(plain, who), who, true);
    } else { SameRecord(off, who, false); }
  }
  lemma PlainIs(t: TableState, who: int32)
    requires Valid(t)
    ensures Valid(TableRules.WithoutInvitation(t, who)) && AsTable(TableRules.WithoutInvitation(t, who)) == T.Answered(AsTable(t), who)
  { assert TR.Reached(T.Answered(AsTable(t), who)); }
  lemma SameRecord(t: TableState, who: int32, here: bool)
    requires TableRules.Sane(t) && t.Now < TableRules.Due(t) && Fits(t) && who != 0
    ensures AsTable(OnRecord(t, who, here)) == TR.OnRecord(AsTable(t), who, here)
    ensures TableRules.Sane(OnRecord(t, who, here)) && OnRecord(t, who, here).Now < TableRules.Due(OnRecord(t, who, here)) && Fits(OnRecord(t, who, here))
  {}
  function OnRecord(t: TableState, who: int32, here: bool): TableState
  {
    t.(Invited := t.Invited - {who}, Barred := t.Barred + {who}, Told := if here then t.Told + {who} else t.Told,
       Unaware := if !here && who in t.Invited then t.Unaware + {who} else t.Unaware)
  }
  lemma BootInTurn(t: TableState, who: int32, off: TableState)
    requires Valid(t) && who != 0 && who != t.Host && Valid(off)
    requires off == if t.Game.Phase == RulesPhase.Confirming && (t.Seat0.Owner == who || t.Seat1.Owner == who) then TableRules.End(t, PoolRules.Cancel(t.Game)) else t
    requires off.There == t.There && off.Host == t.Host && off.Seat0.Sitter == t.Seat0.Sitter && off.Seat1.Sitter == t.Seat1.Sitter
    ensures TableRules.Boot(t, who) == OnRecord(if who in t.There then TableRules.TakeOff(TableRules.WithoutInvitation(off, who), who) else off, who, who in t.There)
  {
    var here := who in t.There;
    var called := t.Game.Phase == RulesPhase.Confirming && (t.Seat0.Owner == who || t.Seat1.Owner == who);
    if called { EndOnRecord(t, who, here); }
    if here { TakeOffOnRecord(off, who); }
    hide TableRules.End, TableRules.TakeOff, Valid;
  }
  lemma EndOnRecord(t: TableState, who: int32, here: bool)
    requires Valid(t) && t.Game.Phase == RulesPhase.Confirming
    ensures TableRules.End(OnRecord(t, who, here), PoolRules.Cancel(t.Game)) == OnRecord(TableRules.End(t, PoolRules.Cancel(t.Game)), who, here)
  { AskedNone(t); }
  lemma TakeOffOnRecord(t: TableState, who: int32)
    requires Valid(t) && who != t.Host && who in t.There
    ensures TableRules.TakeOff(TableRules.WithoutInvitation(OnRecord(t, who, true), who), who) == OnRecord(TableRules.TakeOff(TableRules.WithoutInvitation(t, who), who), who, true)
  {
    var plain := TableRules.WithoutInvitation(t, who);
    var marked := TableRules.WithoutInvitation(OnRecord(t, who, true), who);
    assert marked == OnRecord(plain, who, true);
    var seat := TableRules.SeatOf(t, who);
    if seat >= 0 { assert TableRules.EmptySeat(marked, seat) == OnRecord(TableRules.EmptySeat(plain, seat), who, true); }
  }
  lemma AskedNone(t: TableState)
    requires Valid(t) && t.Game.Phase == RulesPhase.Confirming
    ensures !t.Seat0.ToLeave && !t.Seat1.ToLeave
  {
    var asked := AsTable(t).play.asked;
    if t.Seat0.Request != 0 { assert 0 in asked; }
    if t.Seat1.Request != 0 { assert 1 in asked; }
  }

  // ---- the theorems ----

  // T32, T42: a command the rules allow does in the code exactly what the rules say.
  lemma SameDo(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && TableRules.WhyNot(t, c, f) == Refusal.None
    ensures Means(c) && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures AsTable(TableRules.Do(t, c, f)) == T.Done(AsTable(t), c.Player, AsCommand(c), AsFacts(f)) && Valid(TableRules.Do(t, c, f))
  {
    match c.Kind {
      case Come | Accept | Decline | Leave | LeaveRoom | Sit | Stand => SameForPeople(t, c, f);
      case Start | Confirm | Strike | PlaceBall | CallPocket | ChooseGroup | Rerack => SameForTheGame(t, c, f);
      case Resign | AskToCancel | Agree | CancelAlone | Forfeit | Refuse => SameForEndings(t, c, f);
      case SetPrivacy | Invite | Boot => SameForTheHost(t, c, f);
    }
    hide *;
  }
  lemma SameForPeople(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && TableRules.WhyNot(t, c, f) == Refusal.None && c.Kind in {TableCommandKind.Come, TableCommandKind.Accept, TableCommandKind.Decline, TableCommandKind.Leave, TableCommandKind.LeaveRoom, TableCommandKind.Sit, TableCommandKind.Stand}
    ensures Means(c) && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures AsTable(TableRules.Do(t, c, f)) == T.Done(AsTable(t), c.Player, AsCommand(c), AsFacts(f)) && Valid(TableRules.Do(t, c, f))
  {
    SameAnswer(t, c, f);
    var r := AsTable(t);
    var p := c.Player;
    TR.DoneIsReached(r, p, AsCommand(c), AsFacts(f));
    SameSeats(t, p);
    match c.Kind {
      case Come => SameComing(t, p);
      case Accept => if p !in t.There { SameComing(t, p); }
      case Decline =>
      case Leave => SameLeave(t, p);
      case LeaveRoom => if p in t.There { SameLeave(t, p); PlainIs(TableRules.Leave(t, p), p); }
      case Sit => SameSitting(t, p, c.Choice);
      case Stand => SameStand(t, p);
    }
    hide TableRules.WhyNot, TableRules.Boot, TableRules.Sit, TableRules.Stand, TableRules.Leave, TableRules.Come, TableRules.Press, TableRules.Confirm, TableRules.End, TableRules.Strike;
    hide T.Boots, T.Sits, T.StandsUp, T.Leaves, T.Comes, T.Presses, T.Confirms, T.Finish, T.Moved;
  }
  lemma SameForTheGame(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && TableRules.WhyNot(t, c, f) == Refusal.None && c.Kind in {TableCommandKind.Start, TableCommandKind.Confirm, TableCommandKind.Strike, TableCommandKind.PlaceBall, TableCommandKind.CallPocket, TableCommandKind.ChooseGroup, TableCommandKind.Rerack}
    ensures Means(c) && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures AsTable(TableRules.Do(t, c, f)) == T.Done(AsTable(t), c.Player, AsCommand(c), AsFacts(f)) && Valid(TableRules.Do(t, c, f))
  {
    SameAnswer(t, c, f);
    var r := AsTable(t);
    var p := c.Player;
    TR.DoneIsReached(r, p, AsCommand(c), AsFacts(f));
    SameSeats(t, p);
    match c.Kind {
      case Start => SamePress(t, p, c.Other, f.Draw);
      case Confirm => SameConfirm(t, p);
      case Strike => SameMoving(t, c, f);
      case PlaceBall => SameMoving(t, c, f);
      case CallPocket => SameMoving(t, c, f);
      case ChooseGroup => SameMoving(t, c, f);
      case Rerack => SameRules.SameRerack(t.Game);
    }
    hide TableRules.WhyNot, TableRules.Boot, TableRules.Sit, TableRules.Stand, TableRules.Leave, TableRules.Come, TableRules.Press, TableRules.Confirm, TableRules.End, TableRules.Strike;
    hide T.Boots, T.Sits, T.StandsUp, T.Leaves, T.Comes, T.Presses, T.Confirms, T.Finish, T.Moved;
  }
  lemma SameForEndings(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && TableRules.WhyNot(t, c, f) == Refusal.None && c.Kind in {TableCommandKind.Resign, TableCommandKind.AskToCancel, TableCommandKind.Agree, TableCommandKind.CancelAlone, TableCommandKind.Forfeit, TableCommandKind.Refuse}
    ensures Means(c) && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures AsTable(TableRules.Do(t, c, f)) == T.Done(AsTable(t), c.Player, AsCommand(c), AsFacts(f)) && Valid(TableRules.Do(t, c, f))
  {
    SameAnswer(t, c, f);
    var r := AsTable(t);
    var p := c.Player;
    TR.DoneIsReached(r, p, AsCommand(c), AsFacts(f));
    SameSeats(t, p);
    match c.Kind {
      case Resign => SameResigned(t, TableRules.SeatOf(t, p));
      case AskToCancel => SameAsk(t, TableRules.SeatOf(t, p), c.ToLeave);
      case Agree => SameCancelled(t);
      case CancelAlone => SameCancelled(t); ByRight(t, c, f);
      case Forfeit => SameResigned(t, PoolRules.OtherSeat(TableRules.SeatOf(t, p))); ByRight(t, c, f);
      case Refuse => SameRefuse(t, TableRules.SeatOf(t, p));
    }
    hide TableRules.WhyNot, TableRules.Boot, TableRules.Sit, TableRules.Stand, TableRules.Leave, TableRules.Come, TableRules.Press, TableRules.Confirm, TableRules.End, TableRules.Strike;
    hide T.Boots, T.Sits, T.StandsUp, T.Leaves, T.Comes, T.Presses, T.Confirms, T.Finish, T.Moved;
  }
  lemma SameForTheHost(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && TableRules.WhyNot(t, c, f) == Refusal.None && c.Kind in {TableCommandKind.SetPrivacy, TableCommandKind.Invite, TableCommandKind.Boot}
    ensures Means(c) && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures AsTable(TableRules.Do(t, c, f)) == T.Done(AsTable(t), c.Player, AsCommand(c), AsFacts(f)) && Valid(TableRules.Do(t, c, f))
  {
    SameAnswer(t, c, f);
    var r := AsTable(t);
    var p := c.Player;
    TR.DoneIsReached(r, p, AsCommand(c), AsFacts(f));
    SameSeats(t, p);
    match c.Kind {
      case SetPrivacy =>
      case Invite => SameInvite(t, c.Other);
      case Boot => SameBoot(t, p, c.Other);
    }
    hide TableRules.WhyNot, TableRules.Boot, TableRules.Sit, TableRules.Stand, TableRules.Leave, TableRules.Come, TableRules.Press, TableRules.Confirm, TableRules.End, TableRules.Strike;
    hide T.Boots, T.Sits, T.StandsUp, T.Leaves, T.Comes, T.Presses, T.Confirms, T.Finish, T.Moved;
  }
  lemma ByRight(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && c.Player != 0 && c.Kind in {TableCommandKind.CancelAlone, TableCommandKind.Forfeit} && Means(c) && T.Allowed(AsTable(t), c.Player, AsCommand(c), AsFacts(f))
    ensures !t.Settings.Training
  {}
  lemma SameAsk(t: TableState, seat: int32, toLeave: bool)
    requires Valid(t) && seat in {0, 1} && TableRules.IsConfirmed(t)
    ensures AsTable(TableRules.Ask(t, seat, toLeave)) == (var r := AsTable(t); r.(play := r.play.(asked := r.play.asked[seat := T.Request(T.AfterNumber(r.requests), toLeave)]), requests := T.AfterNumber(r.requests)))
    ensures Fits(TableRules.Ask(t, seat, toLeave))
  {
    var r := AsTable(t);
    assert AsTable(TableRules.Ask(t, seat, toLeave)).play.asked == r.play.asked[seat := T.Request(T.AfterNumber(r.requests), toLeave)];
  }
  lemma SameRefuse(t: TableState, seat: int32)
    requires Valid(t) && seat in {0, 1} && TableRules.IsConfirmed(t)
    ensures var other := PoolRules.OtherSeat(seat);
      var after := TableRules.WithSeat(t, other, TableRules.WithoutRequest(TableRules.SeatAt(t, other)).(Refused := true));
      AsTable(after) == (var r := AsTable(t); r.(play := r.play.(asked := r.play.asked - {other}, refused := r.play.refused + {other}))) && Fits(after)
  {
    var r := AsTable(t);
    var other := PoolRules.OtherSeat(seat);
    var after := AsTable(TableRules.WithSeat(t, other, TableRules.WithoutRequest(TableRules.SeatAt(t, other)).(Refused := true)));
    assert after.play.asked == r.play.asked - {other};
    assert after.play.refused == r.play.refused + {other};
  }
  lemma SameInvite(t: TableState, who: int32)
    requires Valid(t) && who != 0 && t.Host != 0
    ensures var r := AsTable(t); AsTable(TableRules.Invite(t, who)) == r.(invited := r.invited + {who}, barred := r.barred - {who}, told := r.told - {who}, unaware := r.unaware - {who},
      invitations := r.invitations[who := (if who in r.invitations then r.invitations[who] else {}) + r.host])
    ensures Fits(TableRules.Invite(t, who))
  {
    var r := AsTable(t);
    assert (if who in r.invitations then r.invitations[who] else {}) + r.host == if who in t.Invitations then t.Invitations[who] + {t.Host} else {t.Host};
  }

  // T43: a player who is turned away knows from then on that they were booted. Any other refusal changes nothing.
  lemma SameTurnedAway(t: TableState, c: TableCommand, f: TableFacts)
    requires Valid(t) && Means(c) && c.Opening == t.Opening && TableRules.WhyNot(t, c, f) != Refusal.None
    ensures AsTable(TableRules.Refuse(t, c, TableRules.WhyNot(t, c, f))) == T.TurnedAway(AsTable(t), c.Player, AsCommand(c))
    ensures Valid(TableRules.Refuse(t, c, TableRules.WhyNot(t, c, f)))
  {
    SameAnswer(t, c, f);
    SamePlace(t, c.Player);
    if TableRules.WhyNot(t, c, f) == Refusal.Barred { assert c.Kind in {TableCommandKind.Come, TableCommandKind.Accept}; }
  }

  // T18: judging a shot.
  lemma SameShotOver(t: TableState, shot: Shot)
    requires Valid(t) && t.Game.Phase == RulesPhase.Moving && Scoring.ValidShot(t.Game, shot)
    ensures AsTable(TableRules.ShotOver(t, shot).0) == T.ShotIsOver(AsTable(t), AsShot(shot)) && Valid(TableRules.ShotOver(t, shot).0)
    ensures TableRules.ShotOver(t, shot).1 == PoolRules.Judge(t.Game, shot).Respot
  {
    var judged := PoolRules.Judge(t.Game, shot).State;
    SameJudge.SameJudging(t.Game, shot);
    TR.ShotIsOverIs(AsTable(t), AsShot(shot));
    JudgedKind(t.Game, shot);
    if judged.Phase == RulesPhase.Over { SameEnd(t, judged); }
    else { assert AsTable(TableRules.ShotOver(t, shot).0).play == T.ShotIsOver(AsTable(t), AsShot(shot)).play; }
  }
  lemma JudgedKind(g: RulesState, shot: Shot)
    requires Scoring.Valid(g) && g.Phase == RulesPhase.Moving && Scoring.ValidShot(g, shot)
    ensures PoolRules.Judge(g, shot).State.Kind == g.Kind && PoolRules.Judge(g, shot).State.Training == g.Training
  {}

  // T33: time.
  lemma SamePass(t: TableState, now: int64)
    requires Valid(t) && t.Now <= now <= TableRules.LastTime
    ensures AsTable(TableRules.Pass(t, now)) == T.Wait(AsTable(t), now) && Fits(TableRules.Pass(t, now))
  {
    SameKeepsWaiting(t, 0); SameKeepsWaiting(t, 1);
    var a, b := AsTable(TableRules.Pass(t, now)), T.Wait(AsTable(t), now);
    if TableRules.IsRunning(t) { assert a.play.kept == b.play.kept; assert a.play == b.play; }
  }
  lemma SameKeepsWaiting(t: TableState, seat: int32)
    requires Valid(t) && seat in {0, 1}
    ensures TableRules.KeepsWaiting(t, seat) == T.KeepsWaiting(AsTable(t), seat)
  {}
  lemma SameDue(t: TableState)
    requires Valid(t)
    ensures var r := AsTable(t);
      && TableRules.IsDeserted(t) == T.Deserted(r) && TableRules.HasClock(t) == T.OnTheClock(r)
      && (T.OnTheClock(r) ==> TableRules.TurnEnds(t) == T.TurnEnds(r)) && (!T.OnTheClock(r) ==> TableRules.TurnEnds(t) == TableRules.Never)
      && (T.Deserted(r) ==> TableRules.GivenUp(t) == r.emptied + T.THREE_MINUTES) && (!T.Deserted(r) ==> TableRules.GivenUp(t) == TableRules.Never)
      && (r.play.None? ==> TableRules.Due(t) == TableRules.Never)
      && (r.play.Play? && r.play.game.stage == R.Confirming ==> TableRules.Due(t) == r.play.since + T.CONFIRMING)
  {}
  // What is due now, just before it happens.
  ghost predicate Nearly(t: TableState) { TableRules.Sane(t) && t.Now == TableRules.Due(t) && Fits(t) && T.Whole(AsTable(t)) && TR.PeopleFit(AsTable(t)) && TR.PlayFits(AsTable(t)) }

  lemma SameElapse(t: TableState)
    requires Nearly(t) && TableRules.IsRunning(t)
    ensures Valid(TableRules.Elapse(t))
    ensures AsTable(TableRules.Elapse(t)) == if t.Game.Phase == RulesPhase.Confirming || TableRules.GivenUp(t) <= t.Now then T.Finish(AsTable(t), {}) else T.NewTurn(T.NoRequests(AsTable(t)), R.Step(AsGame(t.Game), R.TimeOut))
  {
    if t.Game.Phase == RulesPhase.Confirming || TableRules.GivenUp(t) <= t.Now {
      SameRules.SameCancel(t.Game);
      SameEnd(t, PoolRules.Cancel(t.Game));
    } else {
      SameRules.SameTimeOut(t.Game);
      P.StepIsReached(AsGame(t.Game), R.TimeOut);
      var after := TableRules.Elapse(t);
      assert AsTable(after).play == T.NewTurn(T.NoRequests(AsTable(t)), R.Step(AsGame(t.Game), R.TimeOut)).play;
      assert TR.PlayFits(AsTable(after));
      assert TR.PeopleFit(AsTable(after));
      assert T.UpToDate(AsTable(after)) by { assert T.Deserted(AsTable(after)) == TableRules.IsDeserted(t); }
    }
  }

  lemma SameAdvance(t: TableState, now: int64)
    requires Valid(t) && t.Now <= now <= TableRules.LastTime
    ensures AsTable(TableRules.Advance(t, now)) == T.Later(AsTable(t), now) && Valid(TableRules.Advance(t, now))
  { SameLoop(t, now); }
  lemma SameLoop(t: TableState, now: int64)
    requires Valid(t) && t.Now <= now <= TableRules.LastTime
    ensures AsTable(TableRules.Advance_Loop1(t, now)) == T.Later(AsTable(t), now) && Valid(TableRules.Advance_Loop1(t, now))
    decreases if TableRules.Due(t) <= now then now - t.Since + 1 else 0
  {
    var r := AsTable(t);
    SameDue(t);
    TR.LaterIsReached(r, now);
    if TableRules.Due(t) <= now {
      var at := TableRules.Due(t);
      var waited := TableRules.Pass(t, at);
      SamePass(t, at);
      WaitedIs(t, at);
      SameElapse(waited);
      SameLoop(TableRules.Elapse(waited), now);
      LaterIs(t, now);
    } else {
      SamePass(t, now);
      assert T.Later(r, now) == T.Wait(r, now);
    }
  }
  lemma WaitedIs(t: TableState, at: int64)
    requires Valid(t) && at == TableRules.Due(t) <= TableRules.LastTime
    ensures Nearly(TableRules.Pass(t, at)) && TableRules.IsRunning(t)
    ensures TableRules.GivenUp(TableRules.Pass(t, at)) == TableRules.GivenUp(t) && TableRules.Pass(t, at).Game == t.Game
  { SamePass(t, at); SameDue(t); }
  lemma LaterIs(t: TableState, now: int64)
    requires Valid(t) && TableRules.Due(t) <= now <= TableRules.LastTime
    ensures var at := TableRules.Due(t); var waited := T.Wait(AsTable(t), at); TableRules.IsRunning(t) && T.Whole(waited) && t.Now <= at
    ensures var at := TableRules.Due(t); var waited := T.Wait(AsTable(t), at);
      var next := if t.Game.Phase == RulesPhase.Confirming || TableRules.GivenUp(t) <= at then T.Finish(waited, {}) else T.NewTurn(T.NoRequests(waited), R.Step(waited.play.game, R.TimeOut));
      T.Whole(next) && T.UpToDate(next) && next.now == at && T.Later(AsTable(t), now) == T.Later(next, now)
  { SameDue(t); }

  // T43: a table that opens, and one that is gone.
  lemma SameOpen(opening: int32, settings: TableSettings, maker: int32, now: int64)
    requires 0 <= now <= TableRules.LastTime && TableRules.IsOffered(settings) && maker != 0
    ensures AsTable(TableRules.Open(opening, settings, maker, now)) == T.Opens(opening, AsSettings(settings), maker, now) && Valid(TableRules.Open(opening, settings, maker, now))
  {
    SameRules.SameStart(settings.Kind, settings.Training, 0); SameRules.SameCancel(PoolRules.Start(settings.Kind, settings.Training, 0));
    TR.OpensIsReached(opening, AsSettings(settings), maker, now);
  }
  lemma SameOffered(settings: TableSettings)
    ensures TableRules.IsOffered(settings) ==> T.Offered(AsSettings(settings))
    ensures 0 <= settings.Timer && T.Offered(AsSettings(settings)) ==> TableRules.IsOffered(settings)
  {}
  lemma SameClosed(t: TableState)
    requires Valid(t)
    ensures TableRules.IsClosed(t) == T.Gone(AsTable(t))
  {}
}
