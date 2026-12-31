# Java → C# name map

The legacy Java was decompiled (Jad), so many names are meaningless (`_cls159`, `Kv`, `zf`). The C# port renames them and keeps the logic line for line. This table maps each renamed type and member back to its Java original; names that didn't change aren't listed. The original name of each member is in [java-names.md](java-names.md) (the code's comments no longer give them). The code-style clean-up (October 2026) renamed more C# names to full words; `tools/CodeStyle/renames.tsv` lists each of those renames (old → new), and this map uses the new names.

## Types

| Java | C# | Notes |
|---|---|---|
| `common.po.Pool` | `YPool.Common.Pool.PoolGame` | renamed to avoid clashing with the namespace |
| `common.po.PoolMath` / `PoolMath2` | `PoolMath` | the 16.16 and 64-bit maths are the `Numerics.Fixed` / `Fixed64` operators |
| `common.po.PoolPocket` | `LineSegment` | it is a line segment, not a pocket |
| `common.po.Slot` | `Pocket` | |
| `common.po.PoolConsts` | `PoolLayout` | |
| `common.po.PoolSetup` static property table | `TableGeometry` | per `PoolContext`, not global |
| `common.po.PoolData` | `ShotResult` | |
| `common.po.IBall` | (removed) | `PoolBall` was its only implementation |
| `common.po.Setup` | `ISetup` | |
| `common.po.PoolHandler` | `IPoolHandler` | unused getters dropped; `NullPoolHandler` = no-op |
| `common.po.PoolEngineHandler` | `IPoolEngineHandler` | |
| `common.po.PoolParams` | `IPoolParams` | |
| `common.yutils._cls159` | `YPool.Common.Games.TurnRandom` | |
| `common.yutils.Game` / `GameHandler` | `Games.Game` / `IGameHandler` | |
| `common.utils.Buffer` | `Games.IntBuffer` | |
| `common.utils.ByteArrayData` | `Games.ByteArrayData` | |
| `common.yutils.Translater` | (gone with the legacy protocol; `LegacyKeystream` in the tests decodes the recordings) | |
| `common.io.YData` | `Protocol.Wire.IWireSerializable` | |
| `java.util.Random` | `Numerics.Lcg48Random` | bit-exact port (same 48-bit LCG sequence) |
| `DataInputStream` / `DataOutputStream` | `Protocol.Wire.JavaDataReader` / `JavaDataWriter` (`readUTF`/`writeUTF` are `ReadString`/`WriteString`), for stored data; the game protocol uses `WireReader` / `WireWriter` | modified UTF-8 in `JavaModifiedUtf8` |
| `Math.abs`, `/`, `Math.round` (Java integer and rounding semantics) | `Numerics.WrappingMath` (`Abs`, `Divide`, `Rem`, `RoundHalfUp`) | `Math.rint` is `Math.Round` |
| statics of `PoolBall`, `PoolEngine`, `PoolSetup`, `Obstacle` | `PoolContext` | see divergences |
| `java.awt.Event` (one class, an int `id`) | `Client.Toolkit.Input.UiEvent` and its typed events: `MouseEvent` (`MouseEventKind`), `KeyEvent` (`KeyEventKind`), `ActionEvent`, `ListSelectEvent`, `FocusEvent`, `WindowCloseEvent`, `DragDropEvent`, `ScrollEvent` | ids map to types/kinds: `MOUSE_DOWN`… → `MouseEventKind`, `KEY_PRESS`/`KEY_ACTION` → `KeyEventKind.Press`/`ActionPress`, `ACTION_EVENT` → `ActionEvent`, `LIST_SELECT` → `ListSelectEvent`, `GOT_FOCUS`/`LOST_FOCUS` → `FocusEvent.Gained`, `WINDOW_DESTROY` → `WindowCloseEvent`, the toolkit's 605 → `ScrollEvent`, its drop → `DragDropEvent` |
| `Event.SHIFT_MASK`… / `Event.HOME`… | `Input.ModifierKeys` (flags) / `Input.Keys` | `Event.arg` is `ActionEvent.Argument` (the drag image is `MouseEvent.DraggedImage`, the cue's pull length `ActionEvent.Amount`); `Event.when` is `Timestamp` |
| `java.awt.Color`, `Font`, `FontMetrics`, `Graphics`, `Image`, `Polygon`, `Rectangle` | `Client.Drawing.RgbColor`, `Font`, `FontMetrics`, `Graphics`, `PixelImage`, `Polygon`, `PixelRectangle` | the ports' namespace was `Awt`; Java2D's path filler is `PathRenderer` |
| `java.awt.Component` (the applet's and windows' event handling) | `Toolkit.EventOwner` | |
| `Font.PLAIN`/`BOLD`/`ITALIC` | `Drawing.FontStyle` (flags) | |
| the label's alignment and the scroll bar's orientation ints | `Toolkit.TextAlignment`, `Toolkit.ScrollBarOrientation` | |
| the aim's marker style ints | `Pool.AimMarkerStyle` | |
| `PoolBall.type`, `Pool.m_type0`/`m_type1` (0, 0x400, 0x800) | `PoolBall.Group`, `PoolGame.Group0`/`Group1`: `Pool.BallGroup` (`None`, `Solids`, `Stripes`) | `selectType` is `SelectGroup`, `selectMyType` `SelectMyGroup` |
| `Pool.m_currentState` (0, 1, 2, 3) | `PoolGame.Phase`: `Pool.GamePhase` (`Aiming`, `Moving`, `Reserved`, `ChoosingGroup`) | |
| `Setup.getState()` (0, 1, 2) | `ISetup.JudgeShot()`: `Pool.RulesVerdict` (`Continue`, `GameOver`, `ChooseGroup`) | |
| the handler's position kinds (0–3) and collision kinds (0–4) | `Pool.BallPositionKind`, `Pool.CollisionKind` | |
| the game-over bytes (1 win, 2 loss) | `Games.SeatResult` | the wire and the game log keep the numbers |
| `getX()`/`setX(…)`, `isX()` accessor methods | properties `X`, `IsX` | the converted ones are listed in `tools/CodeStyle/properties.tsv`; accessors that compute stay methods |
| `PoolSetup.getProperty("SLOTS")` and the other string keys | `PoolContext.Geometry` members (`Pockets`, `Obstacles`, `PlayArea`…); `INIT_TIME_PER_MOVE` is `PoolGame.InitialTimePerMove` | |
| `String.trim` (Java's) | `Room.TextTrimming.Trim` | trims everything up to U+0020 |

## Fields

| Java | C# |
|---|---|
| `YIPoint.a`, `b` (and `PoolBall` position) | `X`, `Y` |
| `YIVector.a`, `b`, `cos`, `sin`, `e` | `X`, `Y`, `CachedCos`, `CachedSin`, `CachedAbs` |
| `PoolBall.d` / `wX` / `h` / `m_inSlot` | `BitMask` / `Roll` / `SpinState` / `PocketIndex` |
| `PoolBall.K` / `L` / `ballColided` | `NearCushion` / `OpeningBreak` / `BallCollided` |
| `PoolBall.e1` / `N` / `O` / `P` (static) | `PoolContext.BreakDirection` / `BreakBoostCenter` / `BreakBoost` / `BreakBoostPending` |
| `PoolEngine.q` / `r` / `s` | `RailBalls` / `PendingRailBalls` / `RollingRailBalls` |
| `Pool.m_turn` / `m_turnNum` / `m_currentState` / `m_aimStateInit` | `Turn` / `TurnNumber` / `CurrentState` / `InitialAimState` |
| `Pool.g` / `x` / `i` / `q` | `Automatic` / `GroupsJustAssigned` / `_seed` / `_lastBreaker` |
| `Pool.setup` / `poolEngine` / `ball` | `Rules` / `Engine` / `Balls` |
| `NineBallSetup.e` / `f` / `g` | `TargetBall` / `Fouls0` / `Fouls1` |
| `Obstacle.pocket` / `c` | `Segment` / `Normal` |
| `Slot.c` | `Radius` |
| `PoolData.c` | `SideCollided` |

## Methods

| Java | C# |
|---|---|
| `PoolMath.Aa` / `Ga` / `Ha` / `ua` / `floatToYInt` / `yintToFloat` / `intToYInt` / `yintToInt` | `TanToAngle` / `AngleToTableUnits` / `Truncate8` / `TableUnitsToAngle` / `FloatToFixed` / `FixedToFloat` / `IntToFixed` / `FixedToInt` |
| `YIVector.versor` / `sub(int)` / `add(int)` / `je` / `setTo` / `setVersor` / `mul(YIVector)` | `Normalize` / `Shorten` / `Add(int)` / `Copy` / `CopyTo` / `CopyDirectionTo` / `Dot` |
| `YIVector.Nf` / `Of` / `Ef` / `zf` / `neg` / `neg2` / `noIsNull` | `IsOpposite` / `IsSameDirection` / `EqualsCoarse` / `AngleTo` / `Negate` / `Negate2` / `IsNonZero` |
| `Vel.he` / `ke` / `ne` / `setVel` | `AbsSpin` / `Spin` / `ReduceSpin` / `SetSpin` |
| `PoolBall.Kv` / `Mv` / `nv` / `ov` / `pv` / `Pv` | `Advance` / `DropInto` / `ClearMessages` / `ResolveBallCollision` / `ResolveCushionCollision` / `SetOpeningBreak` |
| `PoolBall.tz` / `uz` / `zz` / `Az` / `Bv` / `vv` / `Copy` | `RollStep` / `SlideStep` / `ApplyCollisionSpin` / `SetBreakBoost` / `SideSpin` / `GetBitMask` / `CopyBall` |
| `PoolEngine.E` / `J` / `L` / `M` / `N` / `S` | `NotifyIfSettled` / `IsFreeSpot` / `QueueForRail` / `PlaceAvoidingOverlap` / `ReleaseNextToRail` / `PackRail` |
| `Obstacle.Rl` / `Ul` / `Wl` | `NormalFor` / `TimeToHit` / `TimeToSegment` |
| `Slot.My` / `Ny` / `Oy` / `Py`, `Qy` | `PullVector` / `IndexByte` / `IsNear` / `Captures` |
| `PoolPocket.Iw` / `sw` | `LineSegment.Set` / `Intersect` |
| `Pool.Aj` / `Bj` / `Fj` / `doUpdatePB` / `doNotifyTELAPS` / `configDoStart` | `CanPlaceBall` / `IsOpeningBreakForLastHint` / `CanUpdatePlacedBall` / `DoUpdatePlacedBall` / `DoNotifyTimeElapsed` / `ConfigureStart` |
| `Pool.Sj` / `tj` / `Vj` / `Wj` / `Xj` / `yj` / `Yj` / `Zj` / `nj` / `xj` | `PlaceBallAvoidingOverlap` / `BuildShotResult` / `OnWrongPocket` / `SetInitialAimState` / `AssignGroups` / `IsRackUntouched` / `EndGame` / `SetSetup` / `GetType0` / `IsWhiteBall` |
| `Pool.isInSlot` | `IsOnTable` (the Java name is inverted: it returns true when the ball is **not** pocketed) |
| `Setup.ap` / `nl` / `ql` / `So` / `Uo` / `Zo` / `isFaul` | `IsNineBall` / `RestrictsBreakPlacement` / `CanPlaceBall` / `OnStrike` / `GetTargetBall` / `GetWinFlag` / `IsFoul` |
| `EightBallSetup.typePocketed` | `TypeOnTable` (also inverted: true when a ball of that type is still on the table) |
| `NineBallSetup.createRackPos` | `CreateRackPositions` |
| `_cls159.hy` / `fy` / `cy` | `TurnRandom.SetSeed` / `NextInt` / `NextIndex` |
| `PoolHandler.Ad` / `Bd` / `kd` / `nd` / `qd` / `rd` / `Sc` / `td` / `Xc` / `xd` / `zd` / `selectSlot` / `handleFirtsColl` | `OnTurnTimeElapsed` / `OnGroupsAssigned` / `OnChooseGroup` / `OnGameOver` / `OnBallPlaced` / `OnStateLoaded` / `OnGameStarted` / `OnTableReset` / `GetSeatName` / `OnStrike` / `OnTurnChanged` / `OnPocketSelected` / `HandleFirstContact` |

## Server (phase 3)

| Java | C# |
|---|---|
| `server.net.YahooServer` / `YahooPoolServer` | `Rooms.Lobby` (rooms, profiles, logins, physics tick) and `GameServerService` (listener) |
| `server.net.YahooServerConnection` / `YahooSocket` / `server.io.*` streams | `Net.GameConnection` (the game protocol's handshake and frames; `docs/protocol.md`); each open room is a `PortLink : IClientLink` |
| `server.io.YahooConnectionId` | `Rooms.ClientSession` |
| `server.yutils.YahooRoom` / `server.po.YahooPoolRoom` | `Rooms.Room` |
| `server.yutils.YahooTable` | `Rooms.Table` |
| `server.po.YahooPoolTable` | `Rooms.PoolTable` |
| `server.yutils.YahooProfileId` / `server.po.YahooPoolProfileId` | `Rooms.PlayerProfile` |
| `server.yutils.IgnoredEntry` | `YPool.Data.BanSnapshot` |
| `server.yutils.FloodRecord` | `Rooms.FloodRecord` |
| `server.po.Cue` / `English` | `Rooms.CueState` / `EnglishState` |
| `common.yutils.GameHistory` (server use) | `Rooms.GameHistory` |
| `YahooTable.computeRating` / `YahooUtils.provisional` | `Ratings.Compute` / `Ratings.Provisional` |
| `common.utils.ReverseClock` (engine timer) | `GameLoop` tick → `Lobby.Tick` → `PoolTable.Tick` |
| `data.MySQLTable` / `MySQLConnectionPool` / `MySQLAssync` | `YPool.Data.PoolStore` / `YPoolDbContext` (EF Core: Npgsql, SQL Server or SQLite) / `Persistence.StorePersistence` |
| `login.Login` | `YPool.Data.AccountService` |
| `ny/applet_login.jsp`, `applet_register.jsp`, `applet_change_password.jsp` | `YPool.Server.Http.AccountEndpoints` (`/applet/login`, `/applet/register`, `/applet/change-password`: `YPool.Common.Protocol.AccountRoutes`) |
| `YahooTable.writeHeader` + `id.write…` + `id.flush()` | `Message.Table(...)…ToArray()` / `Message.Room(...)` |

## Client core (phase 4)

| Java (`y.*`) | C# (`YPool.Client.Core`) |
|---|---|
| `y.net.YahooSocket` / `YahooConnectionThread` / `y.io.YPort` / `YahooInputStream` / `YahooOutputStream` | `Protocol.ServerConnection` over a `Transport.ITransport` |
| `y.utils.TimerEngine` (client timer thread) | `GameClient.Poll(nowMs)` → `RoomClient.Tick` → `PoolTableClient.Tick` |
| `y.yutils.AbstractYahooGamesApplet` / `CustomYahooGamesApplet` (room protocol) | `Room.RoomClient` |
| `y.yutils.Table` (room's view of a table) | `Room.TableInfo` |
| `y.po.PoolTableCreatorDialog` / `PoolTableOptions` | `Room.TableOptions` |
| `y.yutils.YahooTable` + `YahooGamesTable` + `y.po.YahooPoolTable` (protocol and timers) | `Room.PoolTableClient` (drawing is the UI's job) |
| `y.po.CueSprite` / `y.po.English` aim state on the wire | `Room.CueState` / `EnglishState` |
| `YahooPoolTable.strike()` | `PoolTableClient.Strike(ShotRequest)` |
| `y.utils.YahooStringLookuper` + `y/po/*.ldict` | `Text.ClientStrings` (embedded resources) |
| `AbstractYahooApplet.processAppletLoginResponse` and the login/register dialogs' posts | `Accounts.AccountClient` |
| `Pool` / `PoolGame` (client copy) | `YPool.Common.Pool.PoolGame`, one per table, with `PoolTableClient` as its `IPoolHandler` |
| `java.util.Hashtable` iteration order | `YPool.Common.Protocol.Wire.WirePropertyOrder` (both client and server use it) |

## Database (MySQL → PostgreSQL / SQL Server / SQLite)

The same table and column names are used on every provider.

| MySQL | YPool |
|---|---|
| `ids` | `accounts` |
| `ids.password` / `ycookie` / `cookie_expires` / `creation_date` / `last_access` / `e-mail` | `password_hash` / `session_token` / `session_expires_at` / `created_at` / `last_access_at` / `email` |
| `pool_ignoreds` (`ban_time`) | `pool_bans` (`ban_minutes`) |
| `pool_rooms.public` / `welcome_msg` / `id_count` | `is_public` / `welcome_message` / `occupant_count` |
| `pool_games.game_id` / `date` / `oldratings` / `newratings` | `id` / `played_at` / `old_ratings` / `new_ratings` |
| `games`, `*_admins`, checkers and pool2 tables | not created (unused by pool) |
