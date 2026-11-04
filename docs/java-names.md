# Original (Java) names

The C# code was ported from a decompiled Java applet and its server. Its comments used to give the original
name next to each C# member (often a meaningless decompiled one such as `Kz` or `_cls159`); those notes now live
here, by file, so the code reads on its own. [name-map.md](name-map.md) has the types and the main renames. A
blank C# column is a note on the file's type or inside a member.

## src/Client/Client.Core/Accounts/AccountClient.cs

| C# | Original |
|---|---|
| `AccountClient.Parse` | `processAppletLoginResponse` |

## src/Client/Client.Core/GameClient.cs

| C# | Original |
|---|---|
| `GameClient.ExitAsync` | `exit` |

## src/Client/Client.Core/Pool/CueState.cs

| C# | Original |
|---|---|
| `CueState` | `CueSprite.read/write` |

## src/Client/Client.Core/Pool/EnglishState.cs

| C# | Original |
|---|---|
| `EnglishState` | `English` |

## src/Client/Client.Core/Pool/PoolTableClient.cs

| C# | Original |
|---|---|
| `PoolTableClient.SitBegin` | `sitBegin` |
| `PoolTableClient.AwaitingShotResult` | `ypt_E` |
| `PoolTableClient.ClockRunning` | `ticking` |
| `PoolTableClient.Started` | `handleStart` |
| `PoolTableClient.Stopped` | `handleStop` |
| `PoolTableClient.StatusUpdated` | `handleUpdateStatus` |
| `PoolTableClient.ClockStarted` | `handleStartTick` |
| `PoolTableClient.Sat` | `doSit` |
| `PoolTableClient.Stood` | `doStand` |
| `PoolTableClient.SeatAvatarChanged` | `doChangeAvatar` |
| `PoolTableClient.Voice` | `doVoice` |
| `PoolTableClient.StateUpdated` | `doUpdate` |
| `PoolTableClient.CancelRequestReceived` | `SaveCancel.handleParseData('=')` |
| `PoolTableClient.SendCommand` | `YahooTable.send(char)` |
| `PoolTableClient.SendCommand` | `YahooTable.send(char, byte)` |
| `PoolTableClient.SendCommand` | `YahooTable.send(char, byte, byte)` |
| `PoolTableClient.SendCommand` | `YahooTable.send(char, String)` |
| `PoolTableClient.CallPocket` | `setSlot` |
| `PoolTableClient.Strike` | `YahooPoolTable.strike()` |
| `PoolTableClient.SendStrike` | `strike(index, …)` |
| `PoolTableClient.HandleShiftFromIntersect` | `doUpdateState` |
| `PoolTableClient.GetSeatName` | `Xc` |
| `PoolTableClient.OnTurnChanged` | `zd` |
| `PoolTableClient` | `YahooTable` |
| `PoolTableClient` | `YahooGamesTable` |
| `PoolTableClient` | `y.po.YahooPoolTable` |
| `PoolTableClient` | `y.ycontrols.SaveCancel` |
| `PoolTableClient..ctor` | `CustomTableOptions.makeGame` |
| `PoolTableClient..ctor` | `YahooPoolTable.createArea` |
| `PoolTableClient.BallSetPosition` | `handleSetPos` |
| `PoolTableClient.LeaveOnCancel` | `exit` |
| `PoolTableClient.Tick` | `TimerEngine` |
| `PoolTableClient.Tick` | `YahooPoolTable.handleTimer` |
| `PoolTableClient.Tick` | `YahooTable.processMessages` |
| `PoolTableClient.OnClock` | `YahooPoolTable.Kd` |
| `PoolTableClient.Stand` | `stand` |
| `PoolTableClient.ChooseMyGroup` | `selectMyType` |

## src/Client/Client.Core/Pool/ShotRequest.cs

| C# | Original |
|---|---|
| `ShotRequest` | `English.getPos` |

## src/Client/Client.Core/Protocol/ServerConnection.cs

| C# | Original |
|---|---|
| `ServerConnection` | `y.net.YahooSocket` |
| `ServerConnection` | `YahooConnectionThread` |

## src/Client/Client.Core/Room/ClientOptions.cs

| C# | Original |
|---|---|
| `ClientOptions.InternationalCode` | `intl_code` |
| `ClientOptions.NextRandom` | `new Random()` |

## src/Client/Client.Core/Room/Message.cs

| C# | Original |
|---|---|
| `Message` | `output.write…/flush` |

## src/Client/Client.Core/Room/Player.cs

| C# | Original |
|---|---|
| `Player` | `y.utils.Id` |
| `Player.AdminLevel` | `Id.getAdminFlags` |

## src/Client/Client.Core/Room/RoomClient.cs

| C# | Original |
|---|---|
| `RoomClient.Flags` | `idFlags` |
| `RoomClient.PlayerJoinedTable` | `doJoinTable` |
| `RoomClient.PlayerLeftTable` | `doLeaveTable` |
| `RoomClient.SeatChanged` | `doIdSit` |
| `RoomClient.AvatarChanged` | `doChangeAvatar` |
| `RoomClient.RatingChanged` | `doChangeRating` |
| `RoomClient.PublicFlagsChanged` | `doChangePublicFlags` |
| `RoomClient.TablePrivacyChanged` | `doChangeTablePrivacy` |
| `RoomClient.TablePropertiesChanged` | `doChangeTableProperties` |
| `RoomClient.FriendsChanged` | `updateFriends` |
| `RoomClient.IgnoredAdded` | `doIgnore` |
| `RoomClient.InstantMessagesFromFriendsOnlyChanged` | `doImFromFriendsOnly` |
| `RoomClient.Ignore` | `ignoreName` |
| `RoomClient` | `AbstractYahooGamesApplet` |
| `RoomClient` | `CustomYahooGamesApplet` |
| `RoomClient` | `YahooPool` |
| `RoomClient.Receive` | `processMessages` |
| `RoomClient.ReadProperties` | `readPropertyes` |
| `RoomClient.Send` | `send` |

## src/Client/Client.Core/Room/TableInfo.cs

| C# | Original |
|---|---|
| `TableInfo` | `y.yutils.Table` |

## src/Client/Client.Core/Room/TableOptions.cs

| C# | Original |
|---|---|
| `TableOptions.ToProperties` | `PoolTableCreatorDialog` |
| `TableOptions.ToProperties` | `TableCreator` |

## src/Client/Client.Core/Text/ClientStrings.cs

| C# | Original |
|---|---|
| `ClientStrings` | `lookupString` |
| `ClientStrings` | `YahooStringLookuper` |

## src/Client/Client.Core/Text/UiMessages.cs

| C# | Original |
|---|---|
| `UiMessages.Normalize` | `normalizeLocaleCode` |
| `UiMessages` | `AbstractYahooApplet.uiText` |

## src/Client/Client.Desktop/OpenAlSoundOutput.cs

| C# | Original |
|---|---|
| `OpenAlSoundOutput.Play` | `AudioClip.play()` |

## src/Client/Client.Desktop/Program.cs

| C# | Original |
|---|---|
| `Program.OpenUrl` | `showDocument` |

## src/Client/Client/Audio/ISoundOutput.cs

| C# | Original |
|---|---|
| `ISoundOutput.Play` | `AudioClip.play` |

## src/Client/Client/Audio/SoundPlayer.cs

| C# | Original |
|---|---|
| `SoundPlayer` | `y.ycontrols.Sound` |

## src/Client/Client/Drawing/Font.cs

| C# | Original |
|---|---|
| `Font` | `java.awt.Font` |

## src/Client/Client/Drawing/FontMetrics.cs

| C# | Original |
|---|---|
| `FontMetrics` | `java.awt.FontMetrics (FontDesignMetrics rounding)` |

## src/Client/Client/Drawing/Graphics.cs

| C# | Original |
|---|---|
| `Graphics` | `java.awt.Graphics` |
| `Graphics (path fill)` | `java.awt.geom` |
| `Graphics.ControlValue` | `java.awt.geom.Ellipse2D` |
| `Graphics.RrA` | `java.awt.geom.RoundRectangle2D` |
| `Graphics.DrawOval` | `LoopPipe.drawOval -> draw(new Ellipse2D.Float(x, y, w, h))` |

## src/Client/Client/Drawing/PixelImage.cs

| C# | Original |
|---|---|
| `PixelImage` | `java.awt.Image` |

## src/Client/Client/Drawing/PixelRectangle.cs

| C# | Original |
|---|---|
| `struct` | `java.awt.Rectangle` |

## src/Client/Client/Drawing/Polygon.cs

| C# | Original |
|---|---|
| `Polygon` | `java.awt.Polygon` |

## src/Client/Client/Drawing/RgbColor.cs

| C# | Original |
|---|---|
| `RgbColor` | `java.awt.Color` |

## src/Client/Client/Drawing/SpanFiller.cs

| C# | Original |
|---|---|
| `SpanFiller` | `Java2D shape filler` |

## src/Client/Client/Hosting/AvaloniaWindowSystem.cs

| C# | Original |
|---|---|
| `AvaloniaWindowSystem (close request)` | `WINDOW_DESTROY` |

## src/Client/Client/Hosting/HostServices.cs

| C# | Original |
|---|---|
| `HostServices.LoadImage` | `getImage` |
| `HostServices.ScreenSizeStatus` | `java.awt.Dimension.toString()` |

## src/Client/Client/Hosting/PageWindow.cs

| C# | Original |
|---|---|
| `PageWindow (close button)` | `WINDOW_DESTROY` |

## src/Client/Client/Pool/Aim.cs

| C# | Original |
|---|---|
| `Aim` | `y.po.Aim` |
| `Aim.Now` | `new Date()` |
| `Aim._lineColor` | `a_e` |
| `Aim._green` | `a_h` |
| `Aim._ghostImage` | `a_f` |
| `Aim._ghostSize` | `a_g` |
| `Aim._table` | `table` |
| `Aim._lines` | `line` |
| `Aim._path` | `path` |
| `Aim.Add` | `add` |

## src/Client/Client/Pool/BallImage.cs

| C# | Original |
|---|---|
| `BallImage` | `y.po.BallImage` |
| `BallImage._overlayImage` | `bi_a` |
| `BallImage._overlayX` | `bi_b` |
| `BallImage._overlayX` | `bi_c` |
| `BallImage` | `BallImage()` |
| `BallImage.SetOverlayImage` | `xl` |

## src/Client/Client/Pool/BallSprite.cs

| C# | Original |
|---|---|
| `BallSprite` | `y.po.BallSprite` |
| `BallSprite.Random` | `Math.random()` |
| `BallSprite.Active` | `active` |
| `BallSprite.Ball` | `poolBall` |
| `BallSprite.Solid` | `bs_d` |
| `BallSprite.RollOffset` | `e` |
| `BallSprite._highlight` | `bs_f` |
| `BallSprite.BaseImage` | `bs_g` |
| `BallSprite.InSlot` | `inSlot` |
| `BallSprite.SpotVisible` | `k` |
| `BallSprite.WhiteImage` | `image` |
| `BallSprite._shadow` | `bs_o` |
| `BallSprite.NumberVisible` | `bs_p` |
| `BallSprite.Color` | `color` |
| `BallSprite.Rolled` | `bs_r` |
| `BallSprite.Text` | `bs_v` |
| `BallSprite._rollImages` | `bs_x` |
| `BallSprite._numberImage` | `bs_y` |
| `BallSprite.NumberImage` | `bs_y` |
| `BallSprite._rollStep` | `bs_A` |
| `BallSprite.SetLayer` | `ae` |
| `BallSprite.ShowNumber` | `be` |
| `BallSprite.ApplySpin` | `ee` |
| `BallSprite.MoveTo` | `fe` |
| `BallSprite.PlaceAt` | `Ld` |
| `BallSprite.RollIndex` | `Od` |
| `BallSprite.Shadow` | `Pd` |
| `BallSprite.HideNumber` | `Sd` |
| `BallSprite.DropInto` | `Td` |
| `BallSprite.SyncPosition` | `Wd` |
| `BallSprite.Roll` | `Xd` |
| `BallSprite.HideInSlot` | `C (static)` |
| `BallSprite.Radius` | `radius` |
| `BallSprite._wrapOffset, _rollDelta, _spinOffset` | `bs_s, bs_t, bs_u` |

## src/Client/Client/Pool/BlackProducer.cs

| C# | Original |
|---|---|
| `BlackProducer` | `y.po.BlackProducer` |
| `BlackProducer._source` | `a` |
| `BlackProducer._grabbed` | `b` |

## src/Client/Client/Pool/ColorChannelSlider.cs

| C# | Original |
|---|---|
| `ColorChannelSlider` | `y.po.ColorChannelSlider` |

## src/Client/Client/Pool/ColoredBallProducer.cs

| C# | Original |
|---|---|
| `ColoredBallProducer` | `y.po.ColoredBallProducer` |
| `ColoredBallProducer._hueShift` | `a` |
| `ColoredBallProducer._source` | `b` |
| `ColoredBallProducer._grabbed` | `d` |
| `ColoredBallProducer._hsb` | `f` |

## src/Client/Client/Pool/CueControlEditor.cs

| C# | Original |
|---|---|
| `CueControlEditor` | `y.po.CueControlEditor` |

## src/Client/Client/Pool/CueSprite.cs

| C# | Original |
|---|---|
|  | `y.po.CueSprite` |
| `CueSprite.Clock` | `System.currentTimeMillis` |
| `CueSprite.RestTip` | `cs_a` |
| `CueSprite.Tip` | `m_ball` |
| `CueSprite._visible` | `m_visible` |
| `CueSprite._active` | `m_active` |
| `CueSprite._grabbed` | `m_grabed` |
| `CueSprite._highlighted` | `cs_g` |
| `CueSprite._pulled` | `m_pulled` |
| `CueSprite._pseudoPulled` | `m_pseudoPulled` |
| `CueSprite._pullStart` | `j` |
| `CueSprite._stroke` | `m_stroke` |
| `CueSprite.PullPower` | `power1` |
| `CueSprite.RemotePower` | `power` |
| `CueSprite._color` | `cs_o` |
| `CueSprite._color` | `cs_p` |
| `CueSprite.Cue` | `m_cue` |
| `CueSprite.SelectedBall` | `m_selectedBall` |
| `CueSprite._defaultFrom` | `cs_s` |
| `CueSprite._positionX` | `posX` |
| `CueSprite._positionX` | `posY` |
| `CueSprite._body` | `cs_v` |
| `CueSprite._hitArea` | `cs_w` |
| `CueSprite._pullDrag` | `cs_x` |
| `CueSprite._aimer` | `cs_y` |
| `CueSprite.RemoteTip` | `cueTip` |
| `CueSprite.RemoteCue` | `cueTipOffset` |
| `CueSprite._animationStep` | `D` |
| `CueSprite._animationStep` | `E` |
| `CueSprite._animationStep` | `F` |
| `CueSprite._animationStep` | `G` |
| `CueSprite._pull` | `cs_H` |
| `CueSprite.WorldLeft` | `cs_J` |
| `CueSprite.WorldLeft` | `K` |
| `CueSprite._tipGap` | `N` |
| `CueSprite._length` | `O` |
| `CueSprite._idleX` | `P` |
| `CueSprite._idleX` | `Q` |
| `CueSprite._idleX` | `R` |
| `CueSprite._idleX` | `S` |
| `CueSprite._buttWidth` | `T` |
| `CueSprite._rectangle` | `rectangle` |
| `CueSprite._poolArea` | `poolArea` |
| `CueSprite.ForwardToAimer` | `beginDrag` |
| `CueSprite.Contains` | `contains` |
| `CueSprite.ContainsPoint` | `containsPoint` |
| `CueSprite.DoChangeDirection` | `doChangeDirection` |
| `CueSprite.DoChangePower` | `doChangePower` |
| `CueSprite.Animate` | `el` |
| `CueSprite.HandleGrab` | `Fk` |
| `CueSprite.GetPosition` | `getPos` |
| `CueSprite.HandleAimDrag` | `Gk` |
| `CueSprite.BoundsOf` | `hk` |
| `CueSprite.HandleRelease` | `Hk` |
| `CueSprite.HitTest` | `ik` |
| `CueSprite.HandleBeginPull` | `Ik` |
| `CueSprite.IsGrabbed` | `isGrabed` |
| `CueSprite.HandleEndPull` | `Kk` |
| `CueSprite.TipPolygon` | `mk` |
| `CueSprite.BodyPolygon` | `nk` |
| `CueSprite.PullCue` | `pullCue` |
| `CueSprite.Read` | `read(DataInput)` |
| `CueSprite.Read` | `read(YPoint, YVector, int)` |
| `CueSprite.RebuildRemoteCueFromSelectedBall` | `rebuildRemoteCueFromSelectedBall` |
| `CueSprite.ApplyRemoteState` | `applyRemoteState` |
| `CueSprite.ReleasePowerBar` | `releasePowerBar` |
| `CueSprite.SetDirectionControl` | `setDirectionControl` |
| `CueSprite.SetGrabbed` | `setGrabed` |
| `CueSprite.SetPower` | `setPower` |
| `CueSprite.AimAt` | `sk` |
| `CueSprite.Strike` | `strike` |
| `CueSprite.AimAt` | `tk` |
| `CueSprite.AimTowards` | `Tk` |
| `CueSprite.ToString` | `toString` |
| `CueSprite.Update` | `update` |
| `CueSprite.PlaceTowards` | `Vk` |
| `CueSprite.IsAiming` | `wk` |
| `CueSprite.ResetPosition` | `Wk` |
| `CueSprite.UpdatePosition` | `Xk` |
| `CueSprite._scratchPoint, _scratchVector, _perpendicular, _x` | `U, V, W, X` |
| `CueSprite.IntBounds` | `java.awt.Rectangle` |
| `CueSprite.IntBounds.Contains` | `Rectangle.contains(x, y)` |
| `CueSprite (remarks: _positionX, _positionY)` | `posX, posY` |

## src/Client/Client/Pool/English.cs

| C# | Original |
|---|---|
| `English` | `y.po.English` |
| `English._radius` | `e_d` |
| `English._reach` | `e` |
| `English._ballImage` | `e_f` |
| `English._centerMark` | `e_g` |
| `English._aimMark` | `h` |
| `English._ballX` | `i` |
| `English._ballX` | `j` |
| `English._markHalf` | `k` |
| `English._center` | `l` |
| `English._tipPosition` | `m` |
| `English.Remote` | `e_n` |
| `English._shown` | `e_visible` |
| `English._area` | `e_q` |
| `English._circleColor` | `e_u` |
| `English._scratch` | `e_v` |
| `English.GetOffset` | `Db` |
| `English.GetPosition` | `getPos` |
| `English.SetArea` | `Ob` |
| `English.SetVisible` | `setVisible` |
| `English.Update` | `update` |
| `English (left-out unused fields)` | `e_a, e_b, e_c, e_p` |

## src/Client/Client/Pool/IBallProducer.cs

| C# | Original |
|---|---|
| `IBallProducer` | `y.po.BallProducer` |
| `IBallProducer.Produce` | `Wm` |
| `IBallProducer.SetSource` | `Xm` |

## src/Client/Client/Pool/IColorChannelSliderOwner.cs

| C# | Original |
|---|---|
| `IColorChannelSliderOwner.HandleTableColorSliderChange` | `handleTableColorSliderChange` |
| `IColorChannelSliderOwner` | `YahooPoolTable (the owner)` |

## src/Client/Client/Pool/ICueControlEditorOwner.cs

| C# | Original |
|---|---|
| `ICueControlEditorOwner.SetCueControlPanelVisible` | `setCueControlPanelVisible` |
| `ICueControlEditorOwner.HandleCueControlChange` | `handleCueControlChange` |
| `ICueControlEditorOwner` | `YahooPoolTable (the owner)` |

## src/Client/Client/Pool/IPoolAreaHandler.cs

| C# | Original |
|---|---|
| `IPoolAreaHandler` | `y.po.PoolAreaHandler` |
| `IPoolAreaHandler.CueActive` | `cueActive` |
| `IPoolAreaHandler.ShowMessage` | `Fd` |
| `IPoolAreaHandler.PullHintPending` | `get_n` |
| `IPoolAreaHandler.GetBallInPlayArea` | `getBallInPlayArea` |
| `IPoolAreaHandler.BounceArea` | `getBounceArea` |
| `IPoolAreaHandler.CenterPoint` | `getCenterPoint` |
| `IPoolAreaHandler.InArea` | `getInArea` |
| `IPoolAreaHandler.Obstacles` | `getObstacles` |
| `IPoolAreaHandler.PlayArea` | `getPlayArea` |
| `IPoolAreaHandler.PocketArea` | `getPocketArea` |
| `IPoolAreaHandler.GetPool` | `getPool` |
| `IPoolAreaHandler.SitCount` | `getSitCount` |
| `IPoolAreaHandler.Slots` | `getSlots` |
| `IPoolAreaHandler.HandleCollision` | `handleColl` |
| `IPoolAreaHandler.HaveInitialTimePerMove` | `haveInitTimePorMove` |
| `IPoolAreaHandler.ShowTurnHint` | `Hd` |
| `IPoolAreaHandler.IsSmallWindows` | `isSmallWidows` |
| `IPoolAreaHandler.Reset` | `reset` |
| `IPoolAreaHandler.SetSlot` | `setSlot` |
| `IPoolAreaHandler.Strike` | `strike` |
| `IPoolAreaHandler.GetSitContainer` | `Sz` |
| `IPoolAreaHandler.UpdatePlacedBall` | `updatePB` |
| `IPoolAreaHandler` | `YahooPoolTable (the implementing class)` |
| `IPoolAreaHandler.CueActive` | `cueSprite.wk()` |
| `IPoolAreaHandler.ShowMessage` | `Lq(getMySitIndex(), s)` |
| `IPoolAreaHandler.GetPool` | `common.po.Pool` |
| `IPoolAreaHandler.GetSitContainer` | `y.ycontrols.SitContainer` |

## src/Client/Client/Pool/ISelectTypeDialogOwner.cs

| C# | Original |
|---|---|
| `ISelectTypeDialogOwner.GetApplet` | `getApplet` |
| `ISelectTypeDialogOwner.SelectMyGroup` | `selectMyType` |
| `ISelectTypeDialogOwner` | `YahooPoolTable (the owner)` |
| `ISelectTypeDialogOwner.GetApplet` | `lookupString` |

## src/Client/Client/Pool/ITableColorEditorOwner.cs

| C# | Original |
|---|---|
| `ITableColorEditorOwner.SetCustomTableColorPanelVisible` | `setCustomTableColorPanelVisible` |
| `ITableColorEditorOwner.HandleCustomTableColorChange` | `handleCustomTableColorChange` |
| `ITableColorEditorOwner` | `YahooPoolTable (the owner)` |

## src/Client/Client/Pool/PoolAimer.cs

| C# | Original |
|---|---|
| `PoolAimer` | `y.po.PoolAimer` |
| `PoolAimer.DefaultTableColor` | `DEFAULT_TABLE_COLOR` |
| `PoolAimer.DefaultTableSurround` | `DEFAULT_TABLE_SURROUND` |
| `PoolAimer.CloneBall` | `cloneBall` |
| `PoolAimer._table` | `table` |
| `PoolAimer.AimBallInitialPoint` | `aimBallInitPoint` |
| `PoolAimer._playAreaBalls` | `playAreaBalls` |
| `PoolAimer.PlayAreaAim` | `playAreaAim` |
| `PoolAimer.PlayAreaAim` | `playArea` |
| `PoolAimer._barLeft` | `pa_o` |
| `PoolAimer._barLeft` | `pa_p` |
| `PoolAimer._barLeft` | `pa_q` |
| `PoolAimer._previewLength` | `pa_r` |
| `PoolAimer.Arrow` | `arrow` |
| `PoolAimer._arrowShown` | `arrowChanged` |
| `PoolAimer._arrowPhase` | `pa_v` |
| `PoolAimer._arrowY` | `pa_w` |
| `PoolAimer._arrowY` | `pa_x` |
| `PoolAimer._ballCollided` | `ballColided` |
| `PoolAimer._firstContact` | `firstColl` |
| `PoolAimer._index` | `index` |
| `PoolAimer._clothColor` | `pa_C` |
| `PoolAimer._lineColor` | `pa_D` |
| `PoolAimer._surroundColor` | `pa_S` |
| `PoolAimer._barColor` | `pa_T` |
| `PoolAimer._smallWindows` | `pa_F` |
| `PoolAimer.Aim` | `aim` |
| `PoolAimer.CueSprite` | `cueSprite` |
| `PoolAimer._tableBackground` | `tableBackground` |
| `PoolAimer._firstContactResult` | `firstColl1` |
| `PoolAimer._collidedBalls` | `colBalls` |
| `PoolAimer.MaxAimCount` | `maxAimCount` |
| `PoolAimer.ExtendToBounds` | `extendToBounds` |
| `PoolAimer.ComputeAim` | `computeAim(PoolBall)` |
| `PoolAimer.ComputeAim` | `computeAim(PoolBall, YVector)` |
| `PoolAimer.AddBalls` | `fs` |
| `PoolAimer.GetFirstContact` | `getFirstColl` |
| `PoolAimer.GetIndex` | `getIndex` |
| `PoolAimer.HandleTimer` | `handleTimer` |
| `PoolAimer.HideArrow` | `ls` |
| `PoolAimer.RepaintAim` | `ms` |
| `PoolAimer.ShowArrow` | `os` |
| `PoolAimer.SetCueSprite` | `setCueSprite` |
| `PoolAimer.SetTableColor` | `setTableColor` |
| `PoolAimer.CreateTableBackground` | `createTableBackground` |
| `PoolAimer.TintTableImage` | `tintTableImage` |
| `PoolAimer.CloneBall` | `poolBall.setPreviewMode(true)` |
| `PoolAimer._cushion*, _pocket*, _base*` | `pa_I..pa_Q, R` |

## src/Client/Client/Pool/PoolArea.cs

| C# | Original |
|---|---|
| `PoolArea` | `y.po.PoolArea` |
| `PoolArea.SeatLabels` | `pa_b` |
| `PoolArea.Buttons` | `pa_c` |
| `PoolArea.PoolAimer` | `poolAimer` |
| `PoolArea.English` | `english` |
| `PoolArea._powerBar` | `powerBar` |
| `PoolArea.Arrow1` | `arrow1` |
| `PoolArea.Arrow1` | `arrow2` |
| `PoolArea.Seat0Bar` | `j` |
| `PoolArea.Seat1Bar` | `k` |
| `PoolArea.TimeBar` | `l` |
| `PoolArea.SideBar` | `m` |
| `PoolArea._resetButton` | `btnReset` |
| `PoolArea._groupImage0` | `ballImage1` |
| `PoolArea._groupImage0` | `ballImage2` |
| `PoolArea.StatusLabel` | `pa_u` |
| `PoolArea._handler` | `handler` |
| `PoolArea._backgroundColor` | `pa_w` |
| `PoolArea._backgroundColor` | `pa_x` |
| `PoolArea._backgroundColor` | `pa_y` |
| `PoolArea.TimeLabel` | `lblTime` |
| `PoolArea._slots` | `slot` |
| `PoolArea.SelectedSlot` | `pa_B` |
| `PoolArea.SelectedSlot` | `pa_C` |
| `PoolArea.PlacingBall` | `pa_D` |
| `PoolArea.PlacedBall` | `pa_E` |
| `PoolArea.ClickedBall` | `pa_F` |
| `PoolArea.CueBall` | `pa_G` |
| `PoolArea.NoCueBall` | `pa_H` |
| `PoolArea.CueSprite` | `cueSprite` |
| `PoolArea.Ready` | `pa_J` |
| `PoolArea.HideResetButton` | `_c` |
| `PoolArea.HandleMouseDown` | `cc` |
| `PoolArea.HandleMouseUp` | `dc` |
| `PoolArea.SetBallPosition` | `fc` |
| `PoolArea.SmoothBalls` | `gc` |
| `PoolArea.BallPlaced` | `hc` |
| `PoolArea.CreateTopBar` | `ic` |
| `PoolArea.HandleRightMouseDown` | `kc` |
| `PoolArea.HandleRightMouseUp` | `lc` |
| `PoolArea.SelectCueBall` | `oc` |
| `PoolArea.SetCueBall` | `pc` |
| `PoolArea.PullCue` | `pullCue` |
| `PoolArea.ShowTargetBall` | `qc` |
| `PoolArea.ReleasePowerBar` | `releasePowerbar` |
| `PoolArea.SelectSlot` | `sc` |
| `PoolArea.SetBackColor` | `setBackColor()` |
| `PoolArea.SetTableColor` | `setTableColor` |
| `PoolArea.SwapArrow` | `swapArrow` |
| `PoolArea.SetGroupImage` | `tc` |
| `PoolArea.CreateBallSprites` | `Ub` |
| `PoolArea.SetGroupImage` | `uc` |
| `PoolArea.ShowGroups` | `vc` |
| `PoolArea.ShowNumbers` | `wc` |
| `PoolArea.ActivateBalls` | `xc` |
| `PoolArea.HideNumbers` | `Yb` |
| `PoolArea.ShowCue` | `yc` |
| `PoolArea.ShowResetButton` | `zc` |
| `PoolArea.BallSprites` | `ballSprite` |
| `PoolArea.InitializeBalls` | `rd (the handler's)` |

## src/Client/Client/Pool/PoolTableDefaults.cs

| C# | Original |
|---|---|
| `PoolTableDefaults.CueTapUnits` | `DEFAULT_CUE_TAP_UNITS` |
| `PoolTableDefaults.CueMaxUnits` | `DEFAULT_CUE_MAX_UNITS` |
| `PoolTableDefaults.CueAccelerationDelayMilliseconds` | `DEFAULT_CUE_ACCEL_DELAY_MS` |
| `PoolTableDefaults.CueAccelerationRampMilliseconds` | `DEFAULT_CUE_ACCEL_RAMP_MS` |
| `PoolTableDefaults` | `y.po.YahooPoolTable DEFAULT_CUE_*` |

## src/Client/Client/Pool/PowerBar.cs

| C# | Original |
|---|---|
| `PowerBar` | `y.po.PowerBar` |
| `PowerBar._handler` | `pb_a` |
| `PowerBar._step` | `pb_b` |
| `PowerBar._barHeight` | `pb_c` |
| `PowerBar._barWidth` | `pb_d` |
| `PowerBar._barX` | `e` |
| `PowerBar._barX` | `pb_f` |
| `PowerBar._level` | `pb_g` |
| `PowerBar._maxPower` | `h` |
| `PowerBar._frameColor, _green, _yellow, _orange, _red` | `i, j, k, l, m` |

## src/Client/Client/Pool/SelectTypeDialog.cs

| C# | Original |
|---|---|
| `SelectTypeDialog` | `y.po.SelectTypeDialog` |
| `SelectTypeDialog._table` | `table` |
| `SelectTypeDialog._question` | `std_b` |
| `SelectTypeDialog._solidsCell` | `e` |
| `SelectTypeDialog._solidsCell` | `std_f` |
| `SelectTypeDialog._stripesImage` | `std_g` |
| `SelectTypeDialog._stripesImage` | `h` |
| `SelectTypeDialog._stripesButton` | `i` |
| `SelectTypeDialog._solidsButton` | `j` |
| `SelectTypeDialog._unusedButton` | `k` |
| `SelectTypeDialog.UnusedButton` | `k` |

## src/Client/Client/Pool/TableColorEditor.cs

| C# | Original |
|---|---|
| `TableColorEditor` | `y.po.TableColorEditor` |
| `TableColorEditor` | `visible` |
| `TableColorEditor` | `c` |
| `TableColorEditor` | `setCustomTableColorPanelVisible` |

## src/Client/Client/Pool/YahooBallImage.cs

| C# | Original |
|---|---|
| `YahooBallImage` | `y.po.YahooBallImage` |
| `YahooBallImage._sprite` | `ybi_a` |
| `YahooBallImage._shadow` | `ybi_c` |
| `YahooBallImage.SetShadowLayer` | `dp` |

## src/Client/Client/Pool/YahooPoolImageList.Data.cs (removed: the images are PNG files in src/Client/Client/Assets/Images now)

| C# | Original |
|---|---|
| `YahooPoolImageList.Names` | `a` |
| `YahooPoolImageList.RollNames` | `b` |
| `YahooPoolImageList.StripeRollNames` | `c` |
| `YahooPoolImageList.Data` | `e` |

## src/Client/Client/Pool/YahooPoolImageList.cs

| C# | Original |
|---|---|
| `YahooPoolImageList` | `y.po.YahooPoolImageList` |
| `YahooPoolImageList.RollSlots` | `d` |
| `YahooPoolImageList._imageList` | `imageList` |
| `YahooPoolImageList.CushionTop` | `g` |
| `YahooPoolImageList.CushionBottom` | `h` |
| `YahooPoolImageList.CushionLeft` | `i` |
| `YahooPoolImageList.CushionRight` | `j` |
| `YahooPoolImageList.PocketTopLeft` | `k` |
| `YahooPoolImageList.PocketBottomLeft` | `l` |
| `YahooPoolImageList.PocketTopMiddle` | `m` |
| `YahooPoolImageList.PocketBottomMiddle` | `n` |
| `YahooPoolImageList.PocketTopRight` | `o` |
| `YahooPoolImageList.PocketBottomRight` | `p` |
| `YahooPoolImageList.GhostBall` | `q` |
| `YahooPoolImageList.Shadow` | `r` |
| `YahooPoolImageList.SolidsIcon` | `s` |
| `YahooPoolImageList.StripesIcon` | `t` |
| `YahooPoolImageList.EnglishBall` | `u` |
| `YahooPoolImageList.EnglishCenterMark` | `v` |
| `YahooPoolImageList.EnglishAimMark` | `w` |
| `YahooPoolImageList.WhiteBall` | `whiteBall` |
| `YahooPoolImageList.SolidRoll` | `y` |
| `YahooPoolImageList.StripeRoll` | `z` |
| `YahooPoolImageList.Numbers` | `A` |
| `YahooPoolImageList.BallBases` | `B` |
| `YahooPoolImageList.RedBall` | `C` |
| `YahooPoolImageList.LoadImages` | `loadImages` |
| `YahooPoolImageList.Produce` | `kf` |
| `YahooPoolImageList.Assign` | `mf` |

## src/Client/Client/Room/AllStarDialog.cs

| C# | Original |
|---|---|
| `AllStarDialog` | `y.ydialogs.AllStarDialog` |
| `AllStarDialog._allStarOrderUrl` | `allstar_order_url` |
| `AllStarDialog.MessageLabel` | `asd_a` |
| `AllStarDialog.CancelButton` | `asd_b` |
| `AllStarDialog.LearnMoreButton` | `asd_c` |
| `AllStarDialog (Learn More)` | `showDocument(url, "_blank")` |

## src/Client/Client/Room/AppletLogin.cs

| C# | Original |
|---|---|
| `AppletLogin.ProcessCredentialResponse` | `processSuccessfulCredentialResponse` |
| `AppletLogin` | `AbstractYahooGamesApplet's login` |
| `AppletLogin.OnAuthenticationFailed` | `AuthenticationFailed` |
| `AppletLogin.RunRequest` | `UrlProcessQueue -> process(5)` |

## src/Client/Client/Room/AvatarImage.cs

| C# | Original |
|---|---|
| `AvatarImage` | `y.ycontrols.AvatarImage` |
| `AvatarImage._image` | `ai_a` |
| `AvatarImage._applet` | `ai_b` |
| `AvatarImage` | `getImage(url)` |

## src/Client/Client/Room/AvatarImageList.cs

| C# | Original |
|---|---|
| `AvatarImageList` | `y.ycontrols.AvatarImageList` |
| `AvatarImageList.Items` | `items` |

## src/Client/Client/Room/ClientPlatform.cs

| C# | Original |
|---|---|
| `ClientPlatform.OpenUrl` | `showDocument(url, target)` |
| `ClientPlatform.PlaySound` | `playSound` |
| `ClientPlatform.ScreenSize` | `Toolkit.getScreenSize` |
| `ClientPlatform.LoadImage` | `getImage(url)` |

## src/Client/Client/Room/IIdFrameHandler.cs

| C# | Original |
|---|---|
| `IIdFrameHandler` | `y.controls.IdFrameHandler` |
| `IIdFrameHandler.HandleIdClick` | `handleIdClick` |

## src/Client/Client/Room/ILoginView.cs

| C# | Original |
|---|---|
| `ILoginView` | `AppletLoginDialog's public methods` |

## src/Client/Client/Room/IRoomTableWindow.cs

| C# | Original |
|---|---|
| `IRoomTableWindow.AddId` | `addId` |
| `IRoomTableWindow.RemoveId` | `jq` |
| `IRoomTableWindow.AddToList` | `addToList` |
| `IRoomTableWindow.OnPublicFlagsChanged` | `ar` |
| `IRoomTableWindow.CloseWindow` | `close` |
| `IRoomTableWindow` | `YahooTable's room-facing methods` |

## src/Client/Client/Room/IdFrame.cs

| C# | Original |
|---|---|
| `IdFrame` | `y.controls.IdFrame` |
| `IdFrame._table` | `table` |
| `IdFrame._okButton` | `e` |
| `IdFrame._keepOpen` | `g` |
| `IdFrame._handler` | `handler` |
| `IdFrame.List` | `if_c` |
| `IdFrame.NameBox` | `d` |
| `IdFrame.OkButton` | `e` |
| `IdFrame.Open` | `open` |

## src/Client/Client/Room/InformationFrame.cs

| C# | Original |
|---|---|
| `InformationFrame` | `y.ydialogs.InformationFrame` |
| `InformationFrame.IdName` | `idName` |
| `InformationFrame.ProfileLabel` | `lblProfile` |
| `InformationFrame.PingLabel` | `lblPing` |
| `InformationFrame.PingButton` | `btnPing` |
| `InformationFrame.SetIdle` | `setIdle` |
| `InformationFrame (avatar image)` | `getImage(url)` |

## src/Client/Client/Room/InvitedFrame.cs

| C# | Original |
|---|---|
| `InvitedFrame` | `y.ydialogs.InvitedFrame` |
| `InvitedFrame._applet` | `d` |
| `InvitedFrame._table` | `e` |
| `InvitedFrame._inviter` | `f` |
| `InvitedFrame.AcceptButton` | `a` |
| `InvitedFrame.DeclineAllCheckBox` | `b` |
| `InvitedFrame.ReasonTextBox` | `c` |
| `InvitedFrame.Close` | `close` |

## src/Client/Client/Room/LoginDialog.cs

| C# | Original |
|---|---|
| `LoginDialog` | `AppletLoginDialog` |

## src/Client/Client/Room/OptionsDialog.cs

| C# | Original |
|---|---|
| `OptionsDialog` | `y.ydialogs.OptionsDialog` |
| `OptionsDialog.DoneButton` | `btnDone` |

## src/Client/Client/Room/PoolTableCreator.cs

| C# | Original |
|---|---|
| `PoolTableCreator` | `y.po.PoolTableCreator` |
| `PoolTableCreator.Dialog` | `a` |

## src/Client/Client/Room/PoolTableCreatorDialog.cs

| C# | Original |
|---|---|
| `PoolTableCreatorDialog` | `y.po.PoolTableCreatorDialog` |
| `PoolTableCreatorDialog._creator` | `tableCreator` |
| `PoolTableCreatorDialog._gameOptionsCards` | `h` |
| `PoolTableCreatorDialog._gameOptions` | `i` |
| `PoolTableCreatorDialog._timerCards` | `j` |
| `PoolTableCreatorDialog._owner` | `ptc_n` |
| `PoolTableCreatorDialog._description` | `ptc_o` |
| `PoolTableCreatorDialog.RatedCheckBox` | `chkRated` |
| `PoolTableCreatorDialog.TrainingCheckBox` | `chkTraining` |
| `PoolTableCreatorDialog.NineBallTrainingCheckBox` | `chkNineBallTraining` |
| `PoolTableCreatorDialog.AutomaticCheckBox` | `chkAutomat` |
| `PoolTableCreatorDialog.EightBallGameCheckBox` | `chkEightBallGame` |
| `PoolTableCreatorDialog.NineBallGameCheckBox` | `chkNineBallGame` |
| `PoolTableCreatorDialog.TimerCheckBox` | `chkTimer` |
| `PoolTableCreatorDialog.ForceForfeitCheckBox` | `chkForceForfeit` |
| `PoolTableCreatorDialog.TimerTextBox` | `txtTimer` |
| `PoolTableCreatorDialog.StartButton` | `l` |
| `PoolTableCreatorDialog.CancelButton` | `m` |

## src/Client/Client/Room/PoolTableOptions.cs

| C# | Original |
|---|---|
| `PoolTableOptions.GetSeatCaption` | `sa` |
| `PoolTableOptions.ToString` | `CustomTableOptions.toString` |
| `PoolTableOptions.CreateTableCreator` | `createTableCreator` |
| `PoolTableOptions` | `y.ycontrols.CustomTableOptions + y.po.PoolTableOptions` |

## src/Client/Client/Room/PrivateChatFrame.cs

| C# | Original |
|---|---|
| `PrivateChatFrame` | `y.ydialogs.PrivateChatFrame` |
| `PrivateChatFrame._fromIdName` | `fromIdName` |
| `PrivateChatFrame.FormatTimestamp` | `Date.toString()` |
| `PrivateChatFrame.AppendMessage` | `apendMessage(message)` |
| `PrivateChatFrame.AppendMessage` | `apendMessage(message, color)` |
| `PrivateChatFrame.AppendMessage` | `apendMessage(name, message)` |
| `PrivateChatFrame.AppendMessage` | `apendMessage(name, message, color)` |

## src/Client/Client/Room/RatingSort.cs

| C# | Original |
|---|---|
| `RatingSort` | `y.yutils.RatingSort` |

## src/Client/Client/Room/RoomApplet.cs

| C# | Original |
|---|---|
| `RoomApplet.DefaultSayLabelColor` | `defaultSayLabelColor` |
| `RoomApplet.TableHeaderColor` | `YahooTable.c` |
| `RoomApplet.Container` | `container` |
| `RoomApplet.SoundOn` | `i` |
| `RoomApplet.VisibleTables` | `visibleTables` |
| `RoomApplet.ExtraOptions` | `w` |
| `RoomApplet.UnusedPanel` | `C` |
| `RoomApplet.ChatPanel` | `G` |
| `RoomApplet.ConnectionState` | `connectionState` |
| `RoomApplet.LeftColumn` | `m` |
| `RoomApplet.Start` | `init` |
| `RoomApplet.Start` | `start` |
| `RoomApplet.CompareIdsByRating` | `compareIdsByRating` |
| `RoomApplet.Action` | `action` |
| `RoomApplet.HandleEvent` | `handleEvent` |
| `RoomApplet.Close` | `close` |
| `RoomApplet.CloseTable` | `closeTable` |
| `RoomApplet.DoChangePublicFlags` | `doChangePublicFlags` |
| `RoomApplet.BuildRoom` | `Gi` |
| `RoomApplet.HandleDisconnect` | `handleDisconnect` |
| `RoomApplet.InitializeProperties` | `initProperties` |
| `RoomApplet.SetSoundPreference` | `Kg` |
| `RoomApplet.ChatRowCount` | `ph` |
| `RoomApplet.PlawNow` | `plawNow` |
| `RoomApplet.UpdateIdProperty` | `updateIdProperty` |
| `RoomApplet.SetListsPaintEnabled` | `Zh` |
| `RoomApplet.AddComponent` | `addComponent` |
| `RoomApplet.ShowsSmallWindowsOption` | `Dm` |
| `RoomApplet.InviteOrBoot` | `Gm` |
| `RoomApplet.TableWindowFactory` | `tableSettings.newTable()` |
| `RoomApplet.TableWindowFactory` | `setup` |
| `RoomApplet` | `AbstractYahooApplet + AbstractYahooGamesApplet + CustomYahooGamesApplet + y.po.YahooPool (doXxx handlers)` |
| `RoomApplet (section 'applet')` | `AbstractYahooApplet` |
| `RoomApplet (section 'games room')` | `AbstractYahooGamesApplet` |
| `RoomApplet (section 'table room')` | `CustomYahooGamesApplet` |
| `RoomApplet (section 'pool room')` | `y.po.YahooPool` |
| `RoomApplet.GetParameter` | `getParameter` |
| `RoomApplet.Start` | `init (page already showing)` |
| `RoomApplet.HandleTimer` | `handleTimer` |
| `RoomApplet.OnAuthenticationFailed` | `AuthenticationFailed path in processMessages` |

## src/Client/Client/Room/RoomTable.cs

| C# | Original |
|---|---|
| `RoomTable` | `y.yutils.Table` |
| `RoomTable.Time` | `time` |
| `RoomTable.YahooTable` | `yahooTable` |
| `RoomTable.Sit` | `sit` |
| `RoomTable.Ids` | `ids` |
| `RoomTable.Training` | `training` |
| `RoomTable.SeatCount` | `automat` |
| `RoomTable.ListHeight` | `a` |
| `RoomTable.ListRows` | `b` |
| `RoomTable.ListColumns` | `c` |
| `RoomTable.ListTop` | `d` |
| `RoomTable.PropertiesText` | `strProperties` |

## src/Client/Client/Room/TableCreator.cs

| C# | Original |
|---|---|
| `TableCreator` | `y.ycontrols.TableCreator` |
| `TableCreator._properties` | `properties` |
| `TableCreator._dialog` | `yahooDialog` |
| `TableCreator.Applet` | `applet` |
| `TableCreator.Container` | `container` |
| `TableCreator.AddProperty` | `addProperty` |
| `TableCreator.Cancel` | `cancel` |
| `TableCreator.CreateDialog` | `createDialog` |
| `TableCreator.GetApplet` | `getApplet` |
| `TableCreator.MakeTable` | `makeTable` |
| `TableCreator._properties` | `Hashtable(7)` |
| `TableCreator.MakeTable` | `applet.makeTable(properties)` |
| `TableCreator.ToTableOptions (timer reader)` | `Pool.getTimer` |

## src/Client/Client/Room/TableDescription.cs

| C# | Original |
|---|---|
| `TableDescription` | `y.ycontrols.TableDescription` |
| `TableDescription.TextBox` | `td_a` |
| `TableDescription.AddTo` | `Qa` |

## src/Client/Client/Room/TableLabelDialog.cs

| C# | Original |
|---|---|
| `TableLabelDialog` | `y.ycontrols.TableLabelDialog` |
| `TableLabelDialog._creator` | `tld_a` |
| `TableLabelDialog._description` | `tld_b` |
| `TableLabelDialog._okButton` | `tld_c` |
| `TableLabelDialog._cancelButton` | `tld_d` |

## src/Client/Client/Room/TableList.cs

| C# | Original |
|---|---|
| `TableList` | `y.ycontrols.TableList` |
| `TableList.CellColor` | `tlh_n` |
| `TableList.LineColor` | `tlh_o` |
| `TableList._tableSettings` | `tlh_a` |
| `TableList._applet` | `tlh_b` |
| `TableList._tables` | `tlh_c` |
| `TableList._seatLabels` | `tlh_d` |
| `TableList._watchFace` | `e` |
| `TableList._pressedRow` | `tlh_r` |
| `TableList._pressedSeat` | `tlh_s` |
| `TableList._optionsHeight` | `tlh_t` |
| `TableList._rowHeight` | `tlh_u` |
| `TableList._optionsFont` | `tlh_v` |
| `TableList._metrics` | `tlh_w` |
| `TableList._optionsMetrics` | `tlh_x` |
| `TableList.RowHeight` | `tlh_u` |
| `TableList.Add` | `add` |
| `TableList.ClearAll` | `ex` |
| `TableList.PaintSeat` | `fx` |
| `TableList.DrawSeatText` | `gx` |
| `TableList.FindInsertIndex` | `hx` |
| `TableList.HitTest` | `ix` |
| `TableList.RowAt` | `jx` |
| `TableList.SortGroup` | `kx` |
| `TableList.LayoutTables` | `lx` |
| `TableList.Reinsert` | `mx` |
| `TableList.NotifyChangeProperties` | `notifyChangeProperties` |
| `TableList.NotifyClose` | `notifyClose` |
| `TableList.NotifySit` | `notifySit` |
| `TableList.PaintArea` | `paint(g, l, r, t, b)` |
| `TableList.NotifyChangePrivacy` | `qx` |
| `TableList.Refresh` | `remove` |
| `TableList.NotifyRatingColor` | `rx` |

## src/Client/Client/Room/TableListAction.cs

| C# | Original |
|---|---|
| `TableListAction` | `Vector{table, Integer seat}` |

## src/Client/Client/Room/TextTrimming.cs

| C# | Original |
|---|---|
| `TextTrimming.Trim` | `String.trim` |
| `TextTrimming` | `java.lang.String (trim)` |

## src/Client/Client/Room/YahooAdmPannel.cs

| C# | Original |
|---|---|
| `YahooAdmPannel` | `y.ycontrols.YahooAdmPannel` |
| `YahooAdmPannel.TimeCaptions` | `yap_g` |
| `YahooAdmPannel.Time` | `time` |
| `YahooAdmPannel._informationFrame` | `informationFrame` |

## src/Client/Client/Table/AbortGameDialog.cs

| C# | Original |
|---|---|
| `AbortGameDialog` | `y.ydialogs.AbortGameDialog` |
| `AbortGameDialog.QuitAndForfeitButton` | `btnQuitAndForfeit` |
| `AbortGameDialog.QuitAndSaveButton` | `btnQuitAndSave` |
| `AbortGameDialog.QuitAndCancelButton` | `btnQuitAndCancel` |
| `AbortGameDialog.NeverMindButton` | `btnNeverMind` |
| `AbortGameDialog._table` | `table` |

## src/Client/Client/Table/Advertisement.cs

| C# | Original |
|---|---|
| `Advertisement` | `y.ycontrols.Advertisement` |
| `Advertisement.Countdown` | `ad_b` |
| `Advertisement.AdvertisementImage` | `ad_c` |
| `Advertisement.AdvertisementPanel` | `ad_d` |
| `Advertisement.AdvertisementContent` | `e` |
| `Advertisement.AdvertisementUrl` | `ad_f` |
| `Advertisement.Applet` | `ad_g` |
| `Advertisement.CountdownLabel` | `h` |
| `Advertisement.CountdownPrefix` | `i` |
| `Advertisement.ShowAdvertisement` | `Ap` |
| `Advertisement.UpdateCountdown` | `Bp` |
| `Advertisement.HideAdvertisement` | `Cp` |
| `Advertisement.SetAdvertisementContent` | `Dp` |

## src/Client/Client/Table/CenteredControl.cs

| C# | Original |
|---|---|
| `CenteredControl` | `y.ycontrols._cls114` |

## src/Client/Client/Table/ForceForfeitDialog.cs

| C# | Original |
|---|---|
| `ForceForfeitDialog` | `y.ydialogs.ForceForfeitDialog` |
| `ForceForfeitDialog.ForceForfeitButton` | `btnForceForfeit` |
| `ForceForfeitDialog.SaveButton` | `btnSave` |
| `ForceForfeitDialog.CancelButton` | `btnCancel` |
| `ForceForfeitDialog.WaitButton` | `btnWait` |
| `ForceForfeitDialog.Table` | `table` |
| `ForceForfeitDialog.PlayerAbandonedLabel` | `lblPlayerAbandoned` |
| `ForceForfeitDialog.WaitForLabel` | `lblWaitFor` |
| `ForceForfeitDialog.ForceForfeitLabel` | `lblForceForfeit` |
| `ForceForfeitDialog.CurrentTurn` | `currTurn` |

## src/Client/Client/Table/GameOverDialog.cs

| C# | Original |
|---|---|
| `GameOverDialog` | `y.ydialogs.GameOverDialog` |
| `GameOverDialog._okButton` | `god_a` |
| `GameOverDialog._applet` | `god_b` |
| `GameOverDialog.Applet` | `god_b` |

## src/Client/Client/Table/IGamesTable.cs

| C# | Original |
|---|---|
| `IGamesTable.Applet` | `getApplet()` |
| `IGamesTable.Applet` | `getYahooGamesApplet()` |
| `IGamesTable.Sits` | `sits` |
| `IGamesTable.SeatCount` | `getAutomat()` |
| `IGamesTable.BackColor` | `getBackColor()` |
| `IGamesTable.GetAvatarWidth` | `Kz(int)` |
| `IGamesTable.GetAvatarHeight` | `Jz(int)` |
| `IGamesTable.GetSeatFont` | `Oz(int)` |
| `IGamesTable.ChangeAvatar` | `changeAvatar(int, boolean)` |
| `IGamesTable.HandleInformation` | `handleInformation(int)` |
| `IGamesTable.Information` | `information(String)` |
| `IGamesTable.Number` | `getNumber()` |
| `IGamesTable.MyId` | `getMyId()` |
| `IGamesTable.GetId` | `getId(String)` |
| `IGamesTable.MySitIndex` | `getMySitIndex()` |
| `IGamesTable.GetGame` | `getGame()` |
| `IGamesTable.Properties` | `getPropertyes()` |
| `IGamesTable.IsTicking` | `isTicking()` |
| `IGamesTable.FinishedGameCount` | `getFinishedGameCount()` |
| `IGamesTable.IsSmallWindows` | `isSmallWidows()` |
| `IGamesTable.LogMessage` | `logMessage(String, Color)` |
| `IGamesTable.Send` | `send(char)` |
| `IGamesTable.Send` | `send(char, byte)` |
| `IGamesTable.Send` | `send(char, byte, byte)` |
| `IGamesTable.Send` | `send(char, String)` |
| `IGamesTable.ChangePrivacyComboBox` | `cmbChangePrivacy` |
| `IGamesTable.SoundCheckBox` | `chkSound` |
| `IGamesTable.HelpButton` | `btnHelp` |
| `IGamesTable.AutoButton` | `btnAuto` |
| `IGamesTable.StartGameButton` | `btnStartGame` |
| `IGamesTable.StandButton` | `btnStand` |
| `IGamesTable.BootButton` | `btnBoot` |
| `IGamesTable.InviteButton` | `btnInvite` |
| `IGamesTable.QuitButton` | `ygt_l` |
| `IGamesTable.ResignButton` | `btnResign` |
| `IGamesTable.YahooObjects` | `yahooObjects` |
| `IGamesTable.Objects` | `objects` |
| `IGamesTable.SecondaryArea` | `o` |
| `IGamesTable.GameArea` | `gameArea` |
| `IGamesTable.TableAdvertisementUrl` | `A` |
| `IGamesTable.TableSideTabColorBackground` | `table_side_tabcolor_bg` |
| `IGamesTable.TableSideTabColorForeground` | `table_side_tabcolor_fg` |
| `IGamesTable.ResignDialog` | `resignDialog` |
| `IGamesTable.GetTableControlContainer` | `getTableControlContainer()` |
| `IGamesTable.GetChatRows` | `Op()` |
| `IGamesTable.AllowsKidsChat` | `Vp()` |
| `IGamesTable.WhiteColor` | `getWhiteColor()` |
| `IGamesTable.BlackColor` | `getBlackColor()` |
| `IGamesTable.IsRobot` | `isRobot()` |
| `IGamesTable.ShowsStartButton` | `Tp()` |
| `IGamesTable.ShowsStandButton` | `Sp()` |
| `IGamesTable.DefaultButton` | `Pp()` |
| `IGamesTable.Sit` | `sit(int)` |
| `IGamesTable.Resign` | `resign()` |
| `IGamesTable.Resign` | `resign(int)` |
| `IGamesTable.BootAll` | `bootAll()` |
| `IGamesTable.CanSave` | `canSave()` |
| `IGamesTable.Exit` | `exit()` |
| `IGamesTable.Hide` | `hide()` |
| `IGamesTable.ProcessEvent` | `processEvent(Event)` |
| `IGamesTable.GhostStyleComboBox` | `cmbGhostStyle` |
| `IGamesTable.TableColorComboBox` | `cmbTableColor` |
| `IGamesTable.CueControlsButton` | `btnCueControls` |
| `IGamesTable.TableColorEditor` | `tableColorEditor` |
| `IGamesTable.CueControlEditor` | `cueControlEditor` |
| `IGamesTable.CustomTableColorPanel` | `customTableColorPanel` |
| `IGamesTable.CueControlPanel` | `cueControlPanel` |
| `IGamesTable.ApplyGhostStyleSelection` | `applyGhostStyleSelection()` |
| `IGamesTable.ApplyTableColorSelection` | `applyTableColorSelection()` |
| `IGamesTable.IsCueControlPanelVisible` | `isCueControlPanelVisible()` |
| `IGamesTable.SetCueControlPanelVisible` | `setCueControlPanelVisible(boolean)` |
| `IGamesTable.IsCustomTableColorPanelVisible` | `isCustomTableColorPanelVisible()` |
| `IGamesTable.SetCustomTableColorPanelVisible` | `setCustomTableColorPanelVisible(boolean)` |
| `IGamesTable.LayoutChatPanel` | `vq` |
| `IGamesTable.LayoutChatInput` | `zq` |
| `IGamesTable.LayoutIdList` | `Bq` |
| `IGamesTable.LayoutChatList` | `wq` |
| `IGamesTable.LayoutBanner` | `Aq` |
| `IGamesTable.LayoutButtonsColumn` | `xq` |
| `IGamesTable.LayoutButtonsGap` | `yq` |
| `IGamesTable.LayoutStatusLabel` | `dd` |
| `IGamesTable.LayoutGameArea` | `cd` |
| `IGamesTable.LayoutAdvertisement` | `uq` |
| `IGamesTable` | `y.yutils.YahooTable + YahooGamesTable + y.po.YahooPoolTable (implements YesNoDialogHandler)` |
| `IGamesTable (layout hooks)` | `vq, wq, xq...` |
| `IGamesTable.LayoutGameArea / LayoutStatusLabel` | `cd / dd (overridden by y.po.YahooPoolTable)` |
| `IGamesTable.Sits` | `created through Sz` |
| `IGamesTable.TableColorEditor` | `y.po.TableColorEditor` |
| `IGamesTable.CueControlEditor` | `y.po.CueControlEditor` |

## src/Client/Client/Table/IYahooGamesTableListener.cs

| C# | Original |
|---|---|
| `IYahooGamesTableListener` | `y.ycontrols.YahooGamesTableListener` |
| `IYahooGamesTableListener.HandleHide` | `handeHide` |
| `IYahooGamesTableListener.HandleAddId` | `handleAddId` |
| `IYahooGamesTableListener.HandleStand` | `handleStand` |
| `IYahooGamesTableListener.HandleUpdateTitle` | `handleUpdateTitle` |
| `IYahooGamesTableListener.CanExit` | `tg` |
| `IYahooGamesTableListener.CanStand` | `ug` |

## src/Client/Client/Table/IYahooTableListener.cs

| C# | Original |
|---|---|
| `IYahooTableListener` | `y.yutils.YahooTableListener` |
| `IYahooTableListener.HandleClose` | `handleClose` |
| `IYahooTableListener.HandleCreateFrame` | `handleCreateFrame` |
| `IYahooTableListener.HandleEvent` | `handleEvent` |
| `IYahooTableListener.HandleIterate` | `handleIterate` |
| `IYahooTableListener.HandleIterate` | `processMessages` |
| `IYahooTableListener.HandleParseData` | `handleParseData` |
| `IYahooTableListener.HandleSetProperties` | `handleSetProperties` |
| `IYahooTableListener.HandleStart` | `handleStart` |
| `IYahooTableListener.HandleStop` | `handleStop` |
| `IYahooTableListener.Initialize` | `im` |
| `IYahooTableListener.HandleTick` | `nm` |

## src/Client/Client/Table/PaddedControl.cs

| C# | Original |
|---|---|
| `PaddedControl` | `y.ycontrols._cls139` |
| `PaddedControl._inner` | `control` |

## src/Client/Client/Table/PoolControlContainer.cs

| C# | Original |
|---|---|
| `PoolControlContainer` | `y.po.PoolControlContainer` |
| `PoolControlContainer._poolTable` | `poolTable` |

## src/Client/Client/Table/PoolSoundMixer.cs

| C# | Original |
|---|---|
| `PoolSoundMixer` | `handleColl` |
| `PoolSoundMixer` | `playPoolSound` |
| `PoolSoundMixer._collided` | `ypt_q` |
| `PoolSoundMixer._hardHits` | `ypt_r` |
| `PoolSoundMixer._softHits` | `ypt_s` |
| `PoolSoundMixer._cushionHits` | `t` |
| `PoolSoundMixer._cueHits` | `v` |
| `PoolSoundMixer._pocketed` | `u` |

## src/Client/Client/Table/PoolTableWindow.cs

| C# | Original |
|---|---|
| `PoolTableWindow.TableColorNames` | `TABLE_COLOR_NAMES` |
| `PoolTableWindow.TableColorValues` | `TABLE_COLOR_VALUES` |
| `PoolTableWindow` | `tableSettings.newTable()` |
| `PoolTableWindow` | `setup(table, applet, connection)` |
| `PoolTableWindow.Register` | `tableSettings.newTable` |
| `PoolTableWindow.Advertisement` | `r` |
| `PoolTableWindow.CreateControls` | `YahooPoolTable.rq` |
| `PoolTableWindow.CreateControls` | `YahooGamesTable.rq` |
| `PoolTableWindow.CreateControls` | `YahooTable.rq` |
| `PoolTableWindow.CreateArea` | `YahooPoolTable.createArea` |
| `PoolTableWindow.CreateArea` | `YahooGamesTable.createArea` |
| `PoolTableWindow.AddSitParser` | `addSitParser` |
| `PoolTableWindow.GetRealSitIndex` | `getRealIndex` |
| `PoolTableWindow.GetRealSitIndex` | `getRealSitIndex` |
| `PoolTableWindow.DoChangeAvatar` | `doChangeAvatar` |
| `PoolTableWindow.DoFocus` | `doFocus` |
| `PoolTableWindow.DoSit` | `doSit` |
| `PoolTableWindow.DoStand` | `doStand` |
| `PoolTableWindow.DoUpdate` | `doUpdate` |
| `PoolTableWindow.HandleStart` | `handleStart` |
| `PoolTableWindow.HandleStartTick` | `handleStartTick` |
| `PoolTableWindow.HandleStop` | `handleStop` |
| `PoolTableWindow.HandleClockTick` | `Kd` |
| `PoolTableWindow.SetSit` | `setSit` |
| `PoolTableWindow.IsRobotName` | `sq` |
| `PoolTableWindow.GetSitContainer` | `Sz` |
| `PoolTableWindow.GetSeatColor` | `Wp` |
| `PoolTableWindow.IsHost` | `imHost` |
| `PoolTableWindow.ShowStatus` | `_r` |
| `PoolTableWindow.ActionChat` | `actionChat` |
| `PoolTableWindow.ActivateControls` | `activateControls` |
| `PoolTableWindow.DeactivateControls` | `deactivateControls` |
| `PoolTableWindow.AddId` | `addId` |
| `PoolTableWindow.AddToList` | `addToList` |
| `PoolTableWindow.OnPublicFlagsChanged` | `ar` |
| `PoolTableWindow.Beep` | `beep` |
| `PoolTableWindow.CloseWindow` | `close` |
| `PoolTableWindow.DoChangeHost` | `doChangeHost` |
| `PoolTableWindow.DoVoice` | `doVoice` |
| `PoolTableWindow.RefreshSeats` | `Eq` |
| `PoolTableWindow.UpdateStartButton` | `hq` |
| `PoolTableWindow.RemoveId` | `jq` |
| `PoolTableWindow.UpdateWaitingStatus` | `Jq` |
| `PoolTableWindow.UpdateTableStatus` | `Kq` |
| `PoolTableWindow.ShowSeatHint` | `Lq` |
| `PoolTableWindow.SetSeatStatus` | `Mq` |
| `PoolTableWindow.NotifyChangePrivacy` | `notifyChangePrivacy` |
| `PoolTableWindow.NotifyChangeProperties` | `notifyChangeProperties` |
| `PoolTableWindow.SetStatusLine` | `Nq` |
| `PoolTableWindow.ShowQuickMessage` | `Pq` |
| `PoolTableWindow.ProcessMessages` | `processMessages` |
| `PoolTableWindow.HandleSeatTaken` | `Rq` |
| `PoolTableWindow.SetSit1` | `setSit1` |
| `PoolTableWindow.Stand` | `stand` |
| `PoolTableWindow.Up` | `Up` |
| `PoolTableWindow.HandleUpdateStatus` | `handleUpdateStatus` |
| `PoolTableWindow.OnTurnTimeElapsed` | `Ad` |
| `PoolTableWindow.ShowMessage` | `Fd` |
| `PoolTableWindow.HandleCollision` | `handleColl` |
| `PoolTableWindow.HandleUpdateCue` | `handleUpdateCue` |
| `PoolTableWindow.HandleUpdateEnglish` | `handleUpdateEnglish` |
| `PoolTableWindow.ShowTurnHint` | `Hd` |
| `PoolTableWindow.Id` | `Id` |
| `PoolTableWindow.RestoreMyTurnViewWithBeep` | `Jd` |
| `PoolTableWindow.OnChooseGroup` | `kd` |
| `PoolTableWindow.GetSitIdCaption` | `getSitIdCaption` |
| `PoolTableWindow.OnGameOver` | `nd` |
| `PoolTableWindow.Reset` | `reset` |
| `PoolTableWindow.OnGameStarted` | `Sc` |
| `PoolTableWindow.SelectMyGroup` | `selectMyType` |
| `PoolTableWindow.SetSlot` | `setSlot` |
| `PoolTableWindow.Strike` | `strike()` |
| `PoolTableWindow.UpdatePlacedBall` | `updatePB` |
| `PoolTableWindow.OnStrike` | `xd` |
| `PoolTableWindow.OnTurnChanged` | `zd` |
| `PoolTableWindow` | `UI side of y.yutils.YahooTable + YahooGamesTable + y.po.YahooPoolTable (doXxx / handleXxx / PoolHandler callbacks)` |
| `PoolTableWindow._firstTurnHint` | `k` |
| `PoolTableWindow._placeHintPending` | `ypt_o` |
| `PoolTableWindow._chooseHintPending` | `m` |
| `PoolTableWindow._pullHintPending` | `n` |
| `PoolTableWindow._aimHintShown` | `p` |
| `PoolTableWindow.GetRealSitIndex` | `Kc (false)` |
| `PoolTableWindow.HandleStartTick (clock caption)` | `lblTime.setCaption(Formater.formatTimer(l1 / 1000)); zd = OnTurnChanged` |
| `PoolTableWindow.ShowStatus` | `v[sitId.length] (_statusLocked = v)` |
| `PoolTableWindow.ShowQuickMessage` | `Wh` |
| `PoolTableWindow.ResolveEndAdvertisement` | `Uq` |
| `PoolTableWindow.HandleTimer` | `handleTimer + applet processMessages` |
| `PoolTableWindow.HandleTimer (sound)` | `playPoolSound` |
| `PoolTableWindow (constructor)` | `YahooPoolTable(); YahooTable.setup` |
| `PoolTableWindow.CreateControls` | `YahooPoolTable.rq / YahooGamesTable.rq` |
| `PoolTableWindow.CreateArea` | `YahooGamesTable.createArea / YahooPoolTable.createArea` |
| `PoolTableWindow (pool callbacks subscription)` | `PoolHandler (YahooPoolTable)` |

## src/Client/Client/Table/PoolTopMessageOverlay.cs

| C# | Original |
|---|---|
| `PoolTopMessageOverlay` | `y.ycontrols.PoolTopMessageOverlay` |
| `PoolTopMessageOverlay.RandomSource` | `RANDOM` |
| `PoolTopMessageOverlay.TextColor` | `TEXT_FG` |
| `PoolTopMessageOverlay.Messages` | `MESSAGES` |
| `PoolTopMessageOverlay._content` | `content` |
| `PoolTopMessageOverlay._bannerHeight` | `bannerHeight` |
| `PoolTopMessageOverlay._message` | `message` |
| `PoolTopMessageOverlay.PickFont` | `pickFont` |
| `PoolTopMessageOverlay.Fits` | `fits` |
| `PoolTopMessageOverlay.WrapMessage` | `wrapMessage` |
| `PoolTopMessageOverlay.SplitOnSpaces` | `String.split(" ")` |

## src/Client/Client/Table/RaisedFrame.cs

| C# | Original |
|---|---|
| `RaisedFrame` | `y.ycontrols._cls43` |
| `RaisedFrame.HighlightColor` | `a43` |
| `RaisedFrame.ShadowLineColor` | `b43` |
| `RaisedFrame.OutlineColor` | `c43` |
| `RaisedFrame.FillColor` | `d43` |
| `RaisedFrame.DrawRaisedFrame` | `cf` |

## src/Client/Client/Table/SaveCancel.cs

| C# | Original |
|---|---|
| `SaveCancel` | `y.ycontrols.SaveCancel` |
| `SaveCancel._enabled` | `enabled` |
| `SaveCancel._table` | `table` |
| `SaveCancel._acceptAndSaveDialog` | `acceptAndSaveDialog` |
| `SaveCancel._acceptOnlyDialog` | `acceptOnlyDialog` |
| `SaveCancel.AcceptAndSaveDialog` | `acceptAndSaveDialog` |
| `SaveCancel.AcceptOnlyDialog` | `acceptOnlyDialog` |
| `SaveCancel.GetCurrentTurn` | `getCurrentTurn` |
| `SaveCancel.HandleParseData` | `handleParseData` |
| `SaveCancel.IsEnabled` | `isEnabled` |
| `SaveCancel.HandleTick` | `nm` |
| `SaveCancel.ShowForceForfeitDialog` | `showForceForfeitDialog` |
| `SaveCancel.SitTypeToString` | `sitTypeToString` |
| `SaveCancel.HandleCancelRequest` | `body of handleParseData('=')` |

## src/Client/Client/Table/SeatNameLabel.cs

| C# | Original |
|---|---|
| `SeatNameLabel` | `y.ycontrols._cls84` |
| `SeatNameLabel._lines` | `a84` |
| `SeatNameLabel._width` | `b84` |
| `SeatNameLabel._lineCount` | `c84` |
| `SeatNameLabel._pressed` | `d84` |
| `SeatNameLabel._pressedColor` | `e` |
| `SeatNameLabel._font` | `f84` |
| `SeatNameLabel._fontMetrics` | `fontMetrics` |
| `SeatNameLabel.IsInside` | `Go` |
| `SeatNameLabel.SetLine` | `Io` |

## src/Client/Client/Table/SitContainer.cs

| C# | Original |
|---|---|
| `SitContainer` | `y.ycontrols.SitContainer` |
| `SitContainer.SitButton` | `btnSit` |
| `SitContainer.NameLabel` | `sc_b` |
| `SitContainer.SitCard` | `sc_c` |
| `SitContainer.Image` | `image` |
| `SitContainer._table` | `table` |
| `SitContainer._index` | `index` |
| `SitContainer` | `Qz` |
| `SitContainer` | `Rz` |
| `SitContainer` | `Mz()` |
| `SitContainer.SetSecondLine` | `Pw` |
| `SitContainer.SetText` | `setText` |
| `SitContainer(hasSitButton) / RoomApplet.NoFaceIcons` | `nofaceicons` |

## src/Client/Client/Table/StatusBubble.cs

| C# | Original |
|---|---|
| `StatusBubble` | `y.ycontrols._cls88` |
| `StatusBubble.FramedColor` | `f88` |
| `StatusBubble._label` | `a88` |
| `StatusBubble._framed` | `e` |
| `StatusBubble.SetText` | `Ro` |

## src/Client/Client/Table/TableControlContainer.cs

| C# | Original |
|---|---|
| `TableControlContainer` | `y.ycontrols.TableControlContainer` |
| `TableControlContainer.Table` | `table` |
| `TableControlContainer.ExtraControls` | `tcc_b` |
| `TableControlContainer.OptionsControls` | `tcc_c` |
| `TableControlContainer.StatusLabel` | `lblStatus` |
| `TableControlContainer.IdList` | `idList` |
| `TableControlContainer.ChatList` | `tcc_f` |
| `TableControlContainer.ChatTextBox` | `txtChat` |
| `TableControlContainer.VoiceButton` | `btnVoice` |
| `TableControlContainer.Image` | `image` |
| `TableControlContainer.GameAreaCards` | `j` |
| `TableControlContainer.Advertisement` | `advertisement` |
| `TableControlContainer.CreateControlPanel` | `createControlPannel` |
| `TableControlContainer.Initialize` | `initialize` |
| `TableControlContainer.TranslateMessage` | `common.yutils.YahooUtils.translateMessage` |
| `TableControlContainer.ParseCommand` | `parseCommand` |
| `TableControlContainer.EvaluateJavaScript` | `evalJS` |
| `TableControlContainer.CreateControlPanel (bannerImage)` | `cyga_b` |
| `TableControlContainer.CreateControlPanel (table ad request)` | `applet.Jm(table, true)` |

## src/Client/Client/Table/TableControler.cs

| C# | Original |
|---|---|
| `TableControler` | `y.yutils.TableControler` |
| `TableControler._table` | `table` |

## src/Client/Client/Table/TablePreferences.cs

| C# | Original |
|---|---|
| `TablePreferences.ColorNames` | `TABLE_COLOR_NAMES` |
| `TablePreferences.ColorValues` | `TABLE_COLOR_VALUES` |
| `TablePreferences.Clamp` | `clamp` |

## src/Client/Client/Table/TableTitle.cs

| C# | Original |
|---|---|
| `TableTitle` | `y.ycontrols.TableTitle` |
| `TableTitle._table` | `table` |
| `TableTitle._frame` | `frame` |
| `TableTitle.Frame` | `frame` |
| `TableTitle.SetTitle` | `setTitle` |
| `TableTitle.HandleCreateFrame` | `overlay only for y.po.YahooPoolTable / y.po2.YahooPoolTable` |

## src/Client/Client/Table/YahooGameBrought.cs

| C# | Original |
|---|---|
| `YahooGameBrought` | `y.ycontrols.YahooGameBrought` |
| `YahooGameBrought._url` | `ygb_a` |
| `YahooGameBrought._applet` | `ygb_b` |
| `YahooGameBrought._logo` | `ygb_c` |
| `YahooGameBrought.Applet` | `ygb_b` |

## src/Client/Client/Table/YahooTableFrame.cs

| C# | Original |
|---|---|
| `YahooTableFrame` | `y.ycontrols.YahooTableFrame` |
| `YahooTableFrame._table` | `table` |

## src/Client/Client/Toolkit/Arrow.cs

| C# | Original |
|---|---|
| `Arrow` | `y.utils.Arrow` |
| `Arrow.Create` | `Jy` |

## src/Client/Client/Toolkit/ArrowControl.cs

| C# | Original |
|---|---|
| `ArrowControl` | `y.controls.ArrowControl` |
| `ArrowControl._shape` | `arrow_a` |
| `ArrowControl._arrowWidth` | `arrow_left` |
| `ArrowControl._arrowHeight` | `arrow_top` |
| `ArrowControl._arrowVisible` | `arrow_visible` |

## src/Client/Client/Toolkit/AvatarList.cs

| C# | Original |
|---|---|
| `AvatarList` | `y.controls.AvatarList` |
| `AvatarList._entries` | `items` |
| `AvatarList._components` | `cm_b` |
| `AvatarList.List` | `cm_c` |
| `AvatarList._current` | `cm_d` |
| `AvatarList.Add` | `add` |
| `AvatarList.CurrentAvatar` | `Ku` |
| `AvatarList.Clear` | `Lu` |
| `AvatarList.RemoveAt` | `Nu` |
| `AvatarList.Select` | `Pu` |

## src/Client/Client/Toolkit/AvatarListEntry.cs

| C# | Original |
|---|---|
| `AvatarListEntry` | `_cls166` |
| `AvatarListEntry._owner` | `a166` |
| `AvatarListEntry._selected` | `h` |
| `AvatarListEntry.ApplyColors` | `Sy` |
| `AvatarListEntry.SetSelected` | `Ty` |
| `AvatarListEntry.SetEntryColors` | `Uy` |
| `AvatarListEntry._fore … _shadow` | `b166 … g166` |

## src/Client/Client/Toolkit/CanvasSurface.cs

| C# | Original |
|---|---|
| `CanvasSurface.SetSize` | `reshape` |
| `CanvasSurface` | `YahooCanvas (painting)` |

## src/Client/Client/Toolkit/ComboArrowButton.cs

| C# | Original |
|---|---|
| `ComboArrowButton` | `_cls113` |
| `ComboArrowButton.Combo` | `b113` |

## src/Client/Client/Toolkit/ComboDropDown.cs

| C# | Original |
|---|---|
| `ComboDropDown` | `_cls92` |
| `ComboDropDown.Combo` | `b92` |
| `ComboDropDown.ListWidth` | `c92` |
| `ComboDropDown.ListHeight` | `d92` |
| `ComboDropDown._metrics` | `e92` |
| `ComboDropDown._draggingScrollBar` | `f92` |
| `ComboDropDown.HighlightAt` | `cp` |

## src/Client/Client/Toolkit/ComponentList.cs

| C# | Original |
|---|---|
| `ComponentList` | `_cls126` |
| `ComponentList._contentWidth` | `a126` |
| `ComponentList._totalHeight` | `b126` |
| `ComponentList.Items` | `c126` |
| `ComponentList._canvasHeight` | `d126` |
| `ComponentList.CanvasMouseDown` | `canvasMouseDown` |
| `ComponentList.Append` | `ew` |
| `ComponentList.Insert` | `fw` |
| `ComponentList.RemoveAt` | `jw` |
| `ComponentList.Restack` | `kw` |
| `ComponentList.BaseComponentAt` | `lw` |
| `ComponentList.TotalHeight` | `b126` |

## src/Client/Client/Toolkit/Dialogs/IYesNoHandler.cs

| C# | Original |
|---|---|
| `IYesNoHandler` | `y.dialogs.YesNoDialogHandler` |

## src/Client/Client/Toolkit/Dialogs/OkDialog.cs

| C# | Original |
|---|---|
| `OkDialog` | `y.dialogs.OkDialog` |

## src/Client/Client/Toolkit/Dialogs/OkFrame.cs

| C# | Original |
|---|---|
| `OkFrame` | `y.dialogs.OkFrame` |

## src/Client/Client/Toolkit/Dialogs/YahooCustomDialog.cs

| C# | Original |
|---|---|
| `YahooCustomDialog` | `y.dialogs.YahooCustomDialog` |
| `YahooCustomDialog.Owner` | `container` |
| `YahooCustomDialog.DragStartX` | `ycd_b` |
| `YahooCustomDialog.DragStartX` | `ycd_c` |
| `YahooCustomDialog.DragStartX` | `ycd_d` |
| `YahooCustomDialog.Moved` | `e` |
| `YahooCustomDialog.Recentre` | `Rw` |

## src/Client/Client/Toolkit/Dialogs/YahooDialog.cs

| C# | Original |
|---|---|
| `YahooDialog` | `y.dialogs.YahooDialog` |
| `YahooDialog.Content` | `dlgContainer` |
| `YahooDialog.TitleLabel` | `lblText` |

## src/Client/Client/Toolkit/Dialogs/YesNoDialog.cs

| C# | Original |
|---|---|
| `YesNoDialog` | `y.dialogs.YesNoDialog` |
| `YesNoDialog.Tag` | `ynd_e` |

## src/Client/Client/Toolkit/EventOwner.cs

| C# | Original |
|---|---|
| `EventOwner.Action` | `action(Event, Object)` |
| `EventOwner` | `java.awt.Component (AWT 1.0 heavyweight)` |

## src/Client/Client/Toolkit/Formater.cs

| C# | Original |
|---|---|
| `Formater` | `y.utils.Formater` |

## src/Client/Client/Toolkit/ICanvasHost.cs

| C# | Original |
|---|---|
| `ICanvasHost.Repaint` | `canvas.repaint(x, y, w, h)` |
| `ICanvasHost.RequestFocus` | `canvas.requestFocus()` |
| `ICanvasHost.InvalidateLayout` | `canvas.invalidate()` |
| `ICanvasHost` | `YahooCanvas` |

## src/Client/Client/Toolkit/IEventOwner.cs

| C# | Original |
|---|---|
| `IEventOwner` | `java.awt.Container` |

## src/Client/Client/Toolkit/INativeWindow.cs

| C# | Original |
|---|---|
| `INativeWindow.SetCanvasSize` | `pack` |
| `INativeWindow.SetCanvasSize` | `setSize` |

## src/Client/Client/Toolkit/IProcessHandler.cs

| C# | Original |
|---|---|
| `IProcessHandler` | `y.controls.ProcessHandler` |

## src/Client/Client/Toolkit/IStringLookup.cs

| C# | Original |
|---|---|
| `IStringLookup` | `y.utils.StringLookuper` |
| `IStringLookup.LookupString` | `lookupString` |

## src/Client/Client/Toolkit/ITimerHandler.cs

| C# | Original |
|---|---|
| `ITimerHandler` | `y.utils.TimerHandler` |

## src/Client/Client/Toolkit/IWindowSystem.cs

| C# | Original |
|---|---|
| `IWindowSystem.ScreenSize` | `Toolkit.getScreenSize` |

## src/Client/Client/Toolkit/Id.cs

| C# | Original |
|---|---|
| `Id` | `y.utils.Id` |
| `Id.Provisional` | `YahooUtils.provisional` |
| `Id.GetAdminFlags` | `getAdminFlags` |
| `Id.RatingText` | `str` |
| `Id.IdListItem` | `idListItem` |
| `Id.InviteListItem` | `inviteListItem` |
| `Id.Tables` | `tables` |
| `Id.HasSentInvitation` | `hasSentInviation` |
| `Id.Avatar` | `avatar` |
| `Id.Tables` | `Vector<y.yutils.Table>` |

## src/Client/Client/Toolkit/ImageReader.cs (removed: the images are PNG files in src/Client/Client/Assets/Images now)

| C# | Original |
|---|---|
| `ImageReader` | `y.utils.ImageReader` |
| `ImageReader.GetHeight` | `getHeight` |
| `ImageReader.GetWidth` | `getWidth` |
| `ImageReader.GetImage` | `getImage(data, flag)` |
| `ImageReader.GetImagePixels` | `getImagePixels` |

## src/Client/Client/Toolkit/ListBoxView.cs

| C# | Original |
|---|---|
| `ListBoxView` | `_cls44` |
| `ListBoxView._listBox` | `listBox` |

## src/Client/Client/Toolkit/ListCanvas.cs

| C# | Original |
|---|---|
| `ListCanvas` | `_cls103` |
| `ListCanvas.List` | `a103` |

## src/Client/Client/Toolkit/ListItem.cs

| C# | Original |
|---|---|
| `ListItem` | `y.controls.ListItem` |
| `ListItem.Components` | `componentTable` |
| `ListItem.Cells` | `colls` |
| `ListItem.Data` | `obj` |
| `ListItem.HighlightStarts` | `g` |
| `ListItem.HighlightStarts` | `h` |
| `ListItem.HighlightStarts` | `colors` |
| `ListItem.List` | `list` |
| `ListItem.SortColumn` | `ay` |

## src/Client/Client/Toolkit/ListItemSort.cs

| C# | Original |
|---|---|
| `ListItemSort` | `y.utils.ListItemSort` |
| `ListItemSort.SetValue` | `setValue` |

## src/Client/Client/Toolkit/NameSort.cs

| C# | Original |
|---|---|
| `NameSort` | `y.utils.NameSort` |
| `NameSort` | `String.compareTo` |

## src/Client/Client/Toolkit/PanelTab.cs

| C# | Original |
|---|---|
| `PanelTab` | `_cls28` |

## src/Client/Client/Toolkit/ProcessPool.cs

| C# | Original |
|---|---|
| `ProcessPool` | `y.utils.ProcessPool` |

## src/Client/Client/Toolkit/Processor.cs

| C# | Original |
|---|---|
| `Processor` | `y.utils.Processor` |
| `Processor.Timers` | `timerHandler` |
| `Processor.DefaultContainer` | `defaultContainer` |
| `Processor.Container` | `container` |

## src/Client/Client/Toolkit/Sort.cs

| C# | Original |
|---|---|
| `Sort` | `y.utils.Sort` |
| `Sort.BinarySearch` | `binarySearch` |

## src/Client/Client/Toolkit/TimerEngine.cs

| C# | Original |
|---|---|
| `TimerEngine.Tick` | `process` |
| `TimerEngine` | `y.utils.TimerEngine` |

## src/Client/Client/Toolkit/TimerEntry.cs

| C# | Original |
|---|---|
| `TimerEntry` | `y.utils.TimerEntry` |
| `TimerEntry.ProcessedTime` | `processedTime` |
| `TimerEntry.NextDue` | `tempInterval` |

## src/Client/Client/Toolkit/YahooButton.cs

| C# | Original |
|---|---|
| `YahooButton` | `y.controls.YahooButton` |
| `YahooButton.DrawHatch` | `setGraphic` |
| `YahooButton.PressedLook` | `yb_c` |
| `YahooButton.MouseIsDown` | `yb_d` |
| `YahooButton._inner` | `i` |
| `YahooButton.HatchFace` | `Je` |
| `YahooButton.OnPressedChanged` | `Oe` |
| `YahooButton.UpdatePressed` | `Qe` |

## src/Client/Client/Toolkit/YahooCheckBox.cs

| C# | Original |
|---|---|
| `YahooCheckBox` | `y.controls.YahooCheckBox` |
| `YahooCheckBox.Indicator` | `group` |
| `YahooCheckBox.Caption` | `ycb_b` |
| `YahooCheckBox.NextInGroup` | `nextCheckBox` |
| `YahooCheckBox.PreviousInGroup` | `ycb_d` |
| `YahooCheckBox.Checked` | `checked` |
| `YahooCheckBox.Pressed` | `ycb_f` |
| `YahooCheckBox.Enabled` | `enabled` |
| `YahooCheckBox.RadioImage` | `h` |
| `YahooCheckBox.Click` | `zo` |

## src/Client/Client/Toolkit/YahooComboBox.cs

| C# | Original |
|---|---|
| `YahooComboBox` | `y.controls.YahooComboBox` |
| `YahooComboBox.Items` | `ycc_a` |
| `YahooComboBox.PickedIndex` | `ycc_b` |
| `YahooComboBox.ItemIndex` | `ycc_c` |
| `YahooComboBox.HighlightIndex` | `ycc_d` |
| `YahooComboBox.TopIndex` | `ycc_e` |
| `YahooComboBox.TextBox` | `e` |
| `YahooComboBox.ArrowButton` | `ycc_f` |
| `YahooComboBox._itemMetrics` | `ycc_g` |
| `YahooComboBox.DropDown` | `h` |
| `YahooComboBox.Disabled` | `i` |
| `YahooComboBox.ArrowPressed` | `j` |
| `YahooComboBox.DropDownShift` | `k` |
| `YahooComboBox.Separator` | `m` |
| `YahooComboBox.Inner` | `ycc_n` |
| `YahooComboBox.CloseDropDown` | `_n` |
| `YahooComboBox.CreateDropDown` | `an` |
| `YahooComboBox.ItemCount` | `cn` |
| `YahooComboBox.Select` | `fn` |
| `YahooComboBox.AddItem` | `setText` |
| `YahooComboBox.PickHighlighted` | `Zm` |
| `YahooComboBox.ItemMetrics` | `ycc_g` |

## src/Client/Client/Toolkit/YahooComponent.cs

| C# | Original |
|---|---|
| `YahooComponent` | `y.controls.YahooComponent` |
| `YahooComponent.Transparent` | `a` |
| `YahooComponent.Attached` | `invalidated` |
| `YahooComponent.HitTestDisabled` | `c` |
| `YahooComponent.TabTarget` | `d` |
| `YahooComponent.Align` | `n` |
| `YahooComponent.Fill` | `o` |
| `YahooComponent.RowSpan` | `rowCount` |
| `YahooComponent.Grow` | `x` |
| `YahooComponent.Absolute` | `useAbsoluteCoords` |
| `YahooComponent.Dirty` | `z` |
| `YahooComponent.PaintEnabled` | `A` |
| `YahooComponent.FaceColor` | `ante_bbbackground` |
| `YahooComponent.ShadowColor` | `ante_bbshadow` |
| `YahooComponent.LightColor` | `ante_bboutlinelight` |
| `YahooComponent.DarkColor` | `ante_bboutlinedark` |
| `YahooComponent.LayoutValid` | `H` |
| `YahooComponent.Clipped` | `visible` |
| `YahooComponent.Overlay` | `J` |
| `YahooComponent.PreferredWidth` | `width1` |
| `YahooComponent.PreferredWidth` | `height1` |
| `YahooComponent.OuterHeight` | `Bn` |
| `YahooComponent.OuterWidth` | `Cn` |
| `YahooComponent.ComponentAt` | `componentAtPos` |
| `YahooComponent.Intersects` | `containsLine` |
| `YahooComponent.MarkDirty` | `Dn` |
| `YahooComponent.Detach` | `En` |
| `YahooComponent.OnDragDrop` | `wn` |
| `YahooComponent.GetBackgroundProvider` | `getParentBackColor` |
| `YahooComponent.RequestFocus` | `Gn` |
| `YahooComponent.SetOverlay` | `Hn` |
| `YahooComponent.GetFaceColor` | `in` |
| `YahooComponent.GetDarkColor` | `jn` |
| `YahooComponent.GetLightColor` | `kn` |
| `YahooComponent.GetShadowColor` | `ln` |
| `YahooComponent.Invalidate` | `invalidate` |
| `YahooComponent.Layout` | `m` |
| `YahooComponent.SetColors` | `nc` |
| `YahooComponent.AddDirtyArea` | `notifyRemoveComponent` |
| `YahooComponent.PaintArea` | `paint(g, l, t, r, b)` |
| `YahooComponent.PaintBackground` | `paintTo` |
| `YahooComponent.SetPaintEnabled` | `Qn` |
| `YahooComponent.InvalidateLayout` | `rb` |
| `YahooComponent.Attach` | `realingChilds` |
| `YahooComponent.SetLocation` | `setCoords` |
| `YahooComponent.SetTransparent` | `Sn` |
| `YahooComponent.SetZOrder` | `Tn` |
| `YahooComponent.SetZOrder` | `Un` |
| `YahooComponent.RequestRepaint` | `vb` |
| `YahooComponent.StartDrag` | `Vg` |
| `YahooComponent.RequestUpdate` | `wb` |
| `YahooComponent.SetFocus` | `xb` |
| `YahooComponent.PaintOverlays` | `zn` |

## src/Client/Client/Toolkit/YahooContainer.cs

| C# | Original |
|---|---|
| `YahooContainer` | `y.controls.YahooContainer` |
| `YahooContainer.PaintBudgetPercent` | `yc_a` |
| `YahooContainer.PressedComponent` | `e` |
| `YahooContainer.FocusedComponent` | `yc_f` |
| `YahooContainer.HasFocus` | `yc_g` |
| `YahooContainer.FocusLostOnClickElsewhere` | `h` |
| `YahooContainer.Closed` | `j` |
| `YahooContainer.RepaintPending` | `invalidateOn` |
| `YahooContainer.PaintOnlyWhenFocused` | `yc_n` |
| `YahooContainer.ForceRepaint` | `yc_t` |
| `YahooContainer.HoverComponent` | `yc_u` |
| `YahooContainer.HoverComponent` | `yc_v` |
| `YahooContainer.HoverComponent` | `yc_w` |
| `YahooContainer.WakeUp` | `Bb` |
| `YahooContainer.GetPreferredSize` | `getDimension` |
| `YahooContainer.ScheduleRepaint` | `jb` |
| `YahooContainer.Close` | `nb` |
| `YahooContainer.FlushRepaint` | `ob` |
| `YahooContainer.PaintAll` | `setGraphics` |
| `YahooContainer.PaintOverlayArea` | `tb` |
| `YahooContainer.Resize` | `yb` |
| `YahooContainer.RunningAverage` | `_cls67` |

## src/Client/Client/Toolkit/YahooControl.cs

| C# | Original |
|---|---|
| `YahooControl` | `y.controls.YahooControl` |
| `YahooControl` | `O` |
| `YahooControl.ZSort` | `Q` |
| `YahooControl.BackgroundComponent` | `yctrl_u` |
| `YahooControl.Grid` | `componentLayout` |
| `YahooControl.DragImage` | `E` |
| `YahooControl.DragImage` | `F` |
| `YahooControl.DragImage` | `G` |
| `YahooControl.DragImage` | `yctrl_H` |
| `YahooControl.ControlsOverlayLast` | `I` |
| `YahooControl.BackgroundDirty` | `N` |
| `YahooControl.LayoutMode` | `O` |
| `YahooControl.Card` | `P` |
| `YahooControl.SetBackgroundComponent` | `_qo` |
| `YahooControl.Add` | `addChildObject` |
| `YahooControl.AddChild` | `super.addChildObject` |
| `YahooControl.BeginDrag` | `Ah` |
| `YahooControl.PlaceAbsolute` | `ho` |
| `YahooControl.ResetLayout` | `io` |
| `YahooControl.PlaceChildren` | `jo` |
| `YahooControl.PaintChild` | `ko` |
| `YahooControl.PaintChildren` | `lo` |
| `YahooControl.ShowCard` | `qo` |
| `YahooControl.Remove` | `removeChildObject` |
| `YahooControl.SortByZOrder` | `ro` |
| `YahooControl.Measure` | `so` |
| `YahooControl.Children` | `components` |
| `YahooControl.ColumnMin / RowMin` | `yctrl_w / yctrl_x` |
| `YahooControl.ColumnMinSum / RowMinSum` | `yctrl_y / yctrl_z` |
| `YahooControl.ColumnSize / RowSize / ColumnPosition / RowPosition` | `yctrl_A / B / C / D` |
| `YahooControl.ColumnGrows / RowGrows / GrowColumns / GrowRows` | `yctrl_J / K / L / M` |
| `YahooControl.Add (overloads)` | `addChildObject` |
| `YahooControl.ZOrderSort` | `Sort.quickSort with ComponentSort` |

## src/Client/Client/Toolkit/YahooFrame.cs

| C# | Original |
|---|---|
| `YahooFrame` | `y.controls.YahooFrame` |
| `YahooFrame.Pack` | `pack` |
| `YahooFrame.Close` | `close` |
| `YahooFrame.Dispose` | `dispose` |
| `YahooFrame.Pack (Container.Attach)` | `addNotify -> realingChilds` |

## src/Client/Client/Toolkit/YahooGraphics.cs

| C# | Original |
|---|---|
| `YahooGraphics` | `y.controls.YahooGraphics` |
| `YahooGraphics.DrawCharacters` | `drawChars` |
| `YahooGraphics.DrawCursor` | `drawCursor` |
| `YahooGraphics.DrawRoundedFrame` | `du` |
| `YahooGraphics.DrawBevel` | `eu` |
| `YahooGraphics.Fill3DRectangle` | `fill3DRect` |
| `YahooGraphics.MirrorCorners` | `iu` |
| `YahooGraphics.MirrorLine` | `ou` |
| `YahooGraphics.DrawOctagon` | `qu` |

## src/Client/Client/Toolkit/YahooHeader.cs

| C# | Original |
|---|---|
| `YahooHeader` | `y.controls.YahooHeader` |
| `YahooHeader.DefaultHeaderColor` | `defaultHeaderColor` |
| `YahooHeader.DefaultDarkerHeaderColor` | `defaultDarkerHeaderColor` |
| `YahooHeader._list` | `list` |
| `YahooHeader._fontMetrics` | `fontMetrics` |

## src/Client/Client/Toolkit/YahooImage.cs

| C# | Original |
|---|---|
| `YahooImage` | `y.utils.YahooImage` |
| `YahooImage._update` | `update` |
| `YahooImage (image observer)` | `ImageObserver.imageUpdate` |

## src/Client/Client/Toolkit/YahooImageList.cs

| C# | Original |
|---|---|
| `YahooImageList` | `y.utils.YahooImageList` |
| `YahooImageList.Image` | `image` |
| `YahooImageList.Flush` | `flush` |

## src/Client/Client/Toolkit/YahooLabel.cs

| C# | Original |
|---|---|
| `YahooLabel` | `y.controls.YahooLabel` |
| `YahooLabel.Padding` | `yl_a` |
| `YahooLabel.Padding` | `yl_b` |
| `YahooLabel.Padding` | `yl_c` |
| `YahooLabel.Padding` | `yl_d` |
| `YahooLabel.LabelEnabled` | `k` |
| `YahooLabel.SetFont` | `Oo` |

## src/Client/Client/Toolkit/YahooList.cs

| C# | Original |
|---|---|
| `YahooList` | `y.controls.YahooList` |
| `YahooList.FitText` | `getText` |
| `YahooList.VScrollBar` | `a123` |
| `YahooList.HScrollBar` | `b123` |
| `YahooList.Canvas` | `c123` |
| `YahooList.ScrollTop` | `d123` |
| `YahooList.ContentHeight` | `e123` |
| `YahooList.ScrollLeft` | `f123` |
| `YahooList.ViewHeight` | `g123` |
| `YahooList.ViewWidth` | `h` |
| `YahooList.ClampScroll` | `_v` |
| `YahooList.CanvasMouseDown` | `canvasMouseDown` |
| `YahooList.CanvasMouseUp` | `canvasMouseUp` |
| `YahooList.InsertSpace` | `cv` |
| `YahooList.CanvasHeight` | `Ds` |
| `YahooList.CanvasWidth` | `Es` |
| `YahooList.InvalidateRange` | `fv` |
| `YahooList.SetLineIncrement` | `gv` |
| `YahooList.ScrollToEnd` | `jv` |
| `YahooList.PaintArea` | `paint(g, l, t, r, b)` |
| `YahooList.ProcessEvent` | `processEvent` |
| `YahooList.OnViewResized` | `Us` |
| `YahooList.OnScrolled` | `Vs` |
| `YahooList.ClearContent` | `Xu` |
| `YahooList.UpdateScrollBar` | `Yu` |
| `YahooList.RemoveSpace` | `Zu` |

## src/Client/Client/Toolkit/YahooListBox.cs

| C# | Original |
|---|---|
| `YahooListBox` | `y.controls.YahooListBox` |
| `YahooListBox.LastClickTime` | `ylb_f` |
| `YahooListBox.VisibleRows` | `h` |
| `YahooListBox.ListWidth` | `i` |
| `YahooListBox.ColumnCount` | `listColCount` |
| `YahooListBox.HeaderCells` | `cells` |
| `YahooListBox.ColumnProportions` | `proportionalColLeft` |
| `YahooListBox.ColumnLeft` | `ylb_n` |
| `YahooListBox.ColumnRightAligned` | `ylb_o` |
| `YahooListBox.ProportionSum` | `ylb_p` |
| `YahooListBox.Selected` | `selected` |
| `YahooListBox.ClickedColumn` | `ylb_r` |
| `YahooListBox.SortColumn` | `ylb_s` |
| `YahooListBox.Selectable` | `ylb_t` |
| `YahooListBox.WrapLines` | `ylb_u` |
| `YahooListBox.CreatedItems` | `count` |
| `YahooListBox.ColumnsValid` | `ylb_A` |
| `YahooListBox.WrapWidth` | `ylb_B` |
| `YahooListBox.GridColor` | `color` |
| `YahooListBox.View` | `ylb_D` |
| `YahooListBox.BorderComponents` | `listBoxComponents` |
| `YahooListBox.ScrollLocked` | `ylb_F` |
| `YahooListBox` | `i1` |
| `YahooListBox` | `j1` |
| `YahooListBox` | `l1` |
| `YahooListBox` | `flag` |
| `YahooListBox` | `flag1` |
| `YahooListBox` | `flag2` |
| `YahooListBox.Add` | `add(ListItem)` |
| `YahooListBox.Append` | `append(Id, String)` |
| `YahooListBox.CanvasMouseDown` | `canvasMouseDown` |
| `YahooListBox.CanvasMouseUp` | `canvasMouseUp` |
| `YahooListBox.CanvasHeight` | `Ds` |
| `YahooListBox.CanvasWidth` | `Es` |
| `YahooListBox.ResumeAutoScroll` | `Hs` |
| `YahooListBox.SetWrapLines` | `ht` |
| `YahooListBox.IndexOf` | `indexOf` |
| `YahooListBox.Insert` | `insert(Id, String, int, Color)` |
| `YahooListBox.InsertAt` | `insert(ListItem, int)` |
| `YahooListBox.Find` | `insert(String, int)` |
| `YahooListBox.Insert` | `insert(String, int, Color)` |
| `YahooListBox.ComputeColumns` | `Is` |
| `YahooListBox.SetColumnRightAligned` | `it` |
| `YahooListBox.InvalidateRow` | `Km` |
| `YahooListBox.SetSortColumn` | `kt` |
| `YahooListBox.PaintArea` | `paint(g, l, t, r, b)` |
| `YahooListBox.ScrollToEnd` | `pt` |
| `YahooListBox.PutAvatarSquare` | `putAvatarSquare` |
| `YahooListBox.PutComponent` | `putComponent` |
| `YahooListBox.PutRatingSquare` | `putRatingSquare` |
| `YahooListBox.SetCell` | `setCell(int, String)` |
| `YahooListBox.SetCell` | `setCell(String, ListItem, int)` |
| `YahooListBox.SetColor` | `setColor` |
| `YahooListBox.SetColumnProportion` | `setProportionalColLeft` |
| `YahooListBox.InsertLine` | `ts` |
| `YahooListBox.PutRatingSquare` | `um` |
| `YahooListBox.Reposition` | `update(ListItem, int)` |
| `YahooListBox.Update` | `update(ListItem, int, Object)` |
| `YahooListBox.InsertLine` | `us` |
| `YahooListBox.OnViewResized` | `Us` |
| `YahooListBox.OnScrolled` | `Vs` |
| `YahooListBox.InsertWrapped` | `ys` |
| `YahooListBox.Items` | `items` |

## src/Client/Client/Toolkit/YahooNumericTextBox.cs

| C# | Original |
|---|---|
| `YahooNumericTextBox` | `y.controls.YahooNumericTextBox` |

## src/Client/Client/Toolkit/YahooPannel.cs

| C# | Original |
|---|---|
| `YahooPannel` | `y.controls.YahooPannel` |
| `YahooPannel.TabColor` | `yp_a` |
| `YahooPannel.TitleColor` | `yp_b` |
| `YahooPannel.Title` | `yp_c` |

## src/Client/Client/Toolkit/YahooRadioGroup.cs

| C# | Original |
|---|---|
| `YahooRadioGroup` | `y.controls.YahooRadioGroup` |
| `YahooRadioGroup.CheckBox` | `yrg_a` |

## src/Client/Client/Toolkit/YahooRatingSquare.cs

| C# | Original |
|---|---|
| `YahooRatingSquare` | `y.controls.YahooRatingSquare` |

## src/Client/Client/Toolkit/YahooScrollBar.cs

| C# | Original |
|---|---|
| `YahooScrollBar` | `_cls1` |
| `YahooScrollBar._value` | `e` |
| `YahooScrollBar._dragStartThumb` | `f1` |
| `YahooScrollBar._visible` | `g1` |
| `YahooScrollBar._minimum` | `h` |
| `YahooScrollBar._range` | `i` |
| `YahooScrollBar._orientation` | `j` |
| `YahooScrollBar._length` | `k` |
| `YahooScrollBar._trackLength` | `l` |
| `YahooScrollBar._thumbSize` | `m` |
| `YahooScrollBar._thumbPosition` | `n1` |
| `YahooScrollBar._dragDelta` | `o1` |
| `YahooScrollBar._lineIncrement` | `p1` |
| `YahooScrollBar._pressedArrow` | `q1` |
| `YahooScrollBar._dragStart` | `r1` |
| `YahooScrollBar.Clamp` | `a` |
| `YahooScrollBar.CreateScrollEvent` | `b` |
| `YahooScrollBar.PaintArrows` | `c` |
| `YahooScrollBar.DrawBox` | `d` |
| `YahooScrollBar.PaintButton` | `e` |
| `YahooScrollBar.PaintTrack` | `f` |
| `YahooScrollBar.Value` | `g` |
| `YahooScrollBar.PressAt` | `h` |
| `YahooScrollBar.DragTo` | `j` |
| `YahooScrollBar.SetLineIncrement` | `q` |
| `YahooScrollBar.SetValues` | `r` |

## src/Client/Client/Toolkit/YahooTextBox.cs

| C# | Original |
|---|---|
| `YahooTextBox` | `y.controls.YahooTextBox` |
| `YahooTextBox.Accents` | `acents` |
| `YahooTextBox.AccentedCharacters` | `acentueds` |
| `YahooTextBox.AccentRow` | `acceptAcent` |
| `YahooTextBox.ClipboardGet` | `Toolkit.getSystemClipboard().getData(stringFlavor)` |
| `YahooTextBox.ClipboardSet` | `Clipboard.setContents` |
| `YahooTextBox.TextBuffer` | `textBuf` |
| `YahooTextBox.Caret` | `selStart` |
| `YahooTextBox.SelectionAnchor` | `selEnd` |
| `YahooTextBox.TextLength` | `textLen` |
| `YahooTextBox.ScrollStart` | `selEnd1` |
| `YahooTextBox.TextWidth` | `ytb_left` |
| `YahooTextBox.Focused` | `focused` |
| `YahooTextBox.Enabled` | `enabled` |
| `YahooTextBox.CursorOn` | `cursorOn` |
| `YahooTextBox.PendingAccent` | `currAcentIndex` |
| `YahooTextBox.BlinkTimer` | `selfTimer` |
| `YahooTextBox.IndexOfAccent` | `indexOfAcent` |
| `YahooTextBox.IsDefined` | `Character.isDefined` |
| `YahooTextBox.Metrics` | `fontMetrics` |
| `YahooTextBox.ClearSelection` | `Vw` |
| `YahooTextBox.MoveCaretTo` | `Xw` |
| `YahooTextBox.ScrollToCaret` | `Yw` |
| `YahooTextBox.ClipboardSet (null)` | `StringSelection(null)` |
| `YahooTextBox.EchoChar` | `TextField.setEchoChar` |
| `YahooTextBox (Ctrl+D delete)` | `Event.META_MASK` |
| `YahooTextBox (delete copy length)` | `textLen - selStart + 1` |

## src/Common/Games/ByteArrayData.cs

| C# | Original |
|---|---|
| `ByteArrayData` | `common.utils.ByteArrayData` |

## src/Common/Games/Game.cs

| C# | Original |
|---|---|
| `Game` | `common.yutils.Game` |
| `Game.GetInRange` | `getInRange` |
| `Game.SetRunning` | `setRunning` |

## src/Common/Games/IGameHandler.cs

| C# | Original |
|---|---|
| `IGameHandler` | `common.yutils.GameHandler` |

## src/Common/Games/IntBuffer.cs

| C# | Original |
|---|---|
| `IntBuffer` | `common.utils.Buffer` |

## src/Common/Games/TurnRandom.cs

| C# | Original |
|---|---|
| `TurnRandom` | `common.yutils._cls159` |
| `TurnRandom.SetSeed` | `hy(long)` |
| `TurnRandom.Next` | `dy(int)` |
| `TurnRandom.NextInt` | `fy()` |
| `TurnRandom.NextIndex` | `cy(int)` |
| `TurnRandom.NextIndex` | `Random.nextInt(bound) (not used)` |

## src/Common/Numerics/Lcg48Random.cs

| C# | Original |
|---|---|
| `Lcg48Random` | `java.util.Random` |
| `Lcg48Random.NextInt(int)` | `nextInt(int bound)` |

## src/Common/Numerics/WrappingMath.cs

| C# | Original |
|---|---|
| `WrappingMath.Divide` | `int / int` |
| `WrappingMath.Divide` | `long / long` |
| `WrappingMath.Rem` | `int % int` |
| `WrappingMath.RoundHalfUp` | `Math.round(double)` |
| `WrappingMath.RoundHalfUp` | `Math.round(float)` |
| `WrappingMath.Abs` | `Math.abs` |
| `WrappingMath.RoundHalfUp` | `Math.round` |

## src/Common/Pool/EightBallSetup.cs

| C# | Original |
|---|---|
| `EightBallSetup` | `common.po.EightBallSetup` |
| `EightBallSetup.GroupOnTable` | `typePocketed` |

## src/Common/Pool/IPoolEngineHandler.cs

| C# | Original |
|---|---|
| `IPoolEngineHandler` | `common.po.PoolEngineHandler` |

## src/Common/Pool/IPoolHandler.cs

| C# | Original |
|---|---|
| `IPoolHandler` | `common.po.PoolHandler` |
| `IPoolHandler.OnTurnTimeElapsed` | `Ad` |
| `IPoolHandler.OnGroupsAssigned` | `Bd` |
| `IPoolHandler.HandleCollision` | `handleColl` |
| `IPoolHandler.HandleFirstContact` | `handleFirtsColl` |
| `IPoolHandler.HandleSetPosition` | `handleSetPos` |
| `IPoolHandler.OnChooseGroup` | `kd` |
| `IPoolHandler.OnGameOver` | `nd` |
| `IPoolHandler.OnBallPlaced` | `qd` |
| `IPoolHandler.OnStateLoaded` | `rd` |
| `IPoolHandler.OnGameStarted` | `Sc` |
| `IPoolHandler.OnPocketSelected` | `selectSlot` |
| `IPoolHandler.OnTableReset` | `td` |
| `IPoolHandler.GetSeatName` | `Xc` |
| `IPoolHandler.OnStrike` | `xd` |
| `IPoolHandler.OnTurnChanged` | `zd` |
| `IPoolHandler` | `getBounceArea, getLinearFriction (omitted getters)` |

## src/Common/Pool/IPoolParams.cs

| C# | Original |
|---|---|
| `IPoolParams` | `common.po.PoolParams` |
| `IPoolParams.GetBallsInPlayArea` | `getBallInPlayArea` |

## src/Common/Pool/ISetup.cs

| C# | Original |
|---|---|
| `ISetup` | `common.po.Setup` |
| `ISetup.IsNineBall` | `ap` |
| `ISetup.GetSlotIndex` | `getSlotIndex` |
| `ISetup.JudgeShot` | `getState` |
| `ISetup.IsFoul` | `isFaul` |
| `ISetup.RestrictsBreakPlacement` | `nl` |
| `ISetup.CanPlaceBall` | `ql` |
| `ISetup.OnStrike` | `So` |
| `ISetup.GetTargetBall` | `Uo` |
| `ISetup.GetWinFlag` | `Zo` |

## src/Common/Pool/NineBallSetup.cs

| C# | Original |
|---|---|
| `NineBallSetup` | `common.po.NineBallSetup` |
| `NineBallSetup.CreateRackPositions` | `createRackPos` |
| `NineBallSetup.TargetBall` | `e` |
| `NineBallSetup.Fouls0` | `f` |
| `NineBallSetup.Fouls0` | `g` |

## src/Common/Pool/NineBallTrainingSetup.cs

| C# | Original |
|---|---|
| `NineBallTrainingSetup` | `common.po.NineBallTrainingSetup` |

## src/Common/Pool/Obstacle.cs

| C# | Original |
|---|---|
| `Obstacle` | `common.po.Obstacle` |
| `Obstacle.Segment` | `pocket` |
| `Obstacle.Normal` | `c` |
| `Obstacle.NormalFor` | `Rl` |
| `Obstacle.TimeToHit` | `Ul` |
| `Obstacle.TimeToSegment` | `Wl` |

## src/Common/Pool/Pocket.cs

| C# | Original |
|---|---|
| `Pocket` | `common.po.Slot` |
| `Pocket.Radius` | `c` |
| `Pocket.AddPullTo` | `My` |
| `Pocket.IndexByte` | `Ny` |
| `Pocket.IsNear` | `Oy` |
| `Pocket.Captures` | `Py` |
| `Pocket.Captures` | `Qy` |

## src/Common/Pool/PoolBall.cs

| C# | Original |
|---|---|
| `PoolBall.BitMask` | `d` |
| `PoolBall.Group` | `type` |
| `PoolBall.Roll` | `wX` |
| `PoolBall.SpinState` | `h` |
| `PoolBall.Obstacle` | `obstacle` |
| `PoolBall.Unused` | `o` |
| `PoolBall.PocketIndex` | `m_inSlot` |
| `PoolBall.BallCollided` | `ballColided` |
| `PoolBall.NearCushion` | `K` |
| `PoolBall.OpeningBreak` | `L` |
| `PoolBall` | `PoolBall(int x, int y, int r)` |
| `PoolBall.SideSpin` | `Bv` |
| `PoolBall.CopyBall` | `Copy` |
| `PoolBall.IsStripe` | `Jv` |
| `PoolBall.Advance` | `Kv(int)` |
| `PoolBall.DropInto` | `Mv` |
| `PoolBall.NextPosition` | `nextPosition` |
| `PoolBall.ResolveBallCollision` | `ov(IBall, YIVector)` |
| `PoolBall.ResolveCushionCollision` | `pv` |
| `PoolBall.SetOpeningBreak` | `Pv` |
| `PoolBall.SetNull` | `setNull` |
| `PoolBall.SetRadius` | `setRadius` |
| `PoolBall.Start` | `start` |
| `PoolBall.TimeToBall` | `timeToBall` |
| `PoolBall.TimeToObstacle` | `timeToObstacle` |
| `PoolBall.RollStep` | `tz` |
| `PoolBall.Uncollide` | `uncolide` |
| `PoolBall.SlideStep` | `uz` |
| `PoolBall.ApplyCollisionSpin` | `zz` |
| `PoolBall` | `common.po.PoolBall, IBall` |
| `PoolBall._rollTransfer` | `u` |
| `PoolBall._velocityTransfer` | `v` |
| `PoolBall._workVector` | `w` |
| `PoolBall._x` | `x` |
| `PoolBall._velocityBeforeCollision` | `A` |
| `PoolBall._direction` | `C` |
| `PoolBall._contactPoint` | `D` |
| `PoolBall.SetBreakBoost` | `Az` |
| `PoolBall.Advance` | `vel.je().neg2().mul(1.2) (unused expression)` |

## src/Common/Pool/PoolContext.cs

| C# | Original |
|---|---|
| `PoolContext.NextObstacleNumber` | `Obstacle.m` |
| `PoolContext.EngineObstacles` | `PoolEngine.obstacles` |
| `PoolContext.BreakDirection` | `PoolBall.e1` |
| `PoolContext.BreakBoostCenter` | `PoolBall.N` |
| `PoolContext.BreakBoost` | `PoolBall.O` |
| `PoolContext.BreakBoostPending` | `PoolBall.P` |
| `PoolContext.PocketBoxes` | `PoolBall.slot[]` |
| `PoolContext.BallParametersLoaded` | `PoolBall.aa` |
| `PoolContext.MathRandom` | `Math.random()` |
| `PoolContext.EngineObstacles` | `PoolEngine.initialize` |

## src/Common/Pool/PoolEngine.cs

| C# | Original |
|---|---|
| `PoolEngine` | `common.po.PoolEngine` |
| `PoolEngine.RailBalls` | `q` |
| `PoolEngine.PendingRailBalls` | `r` |
| `PoolEngine.RollingRailBalls` | `s` |
| `PoolEngine.Moving` | `moving` |
| `PoolEngine.NotifyIfSettled` | `E` |
| `PoolEngine.HandleStop` | `handleStop()` |
| `PoolEngine.IteratePlayArea` | `iteratePlayArea` |
| `PoolEngine.IsFreeSpot` | `J` |
| `PoolEngine.QueueForRail` | `L` |
| `PoolEngine.PlaceAvoidingOverlap` | `M` |
| `PoolEngine.MovingExist` | `movingExist` |
| `PoolEngine.ReleaseNextToRail` | `N` |
| `PoolEngine.PackRail` | `S` |
| `PoolEngine.SyncRoot` | `synchronized(poolEngine)` |
| `PoolEngine` | `Vector (list handling)` |
| `PoolEngine.HandleTimer` | `handleTimer(long)` |

## src/Common/Pool/PoolGame.cs

| C# | Original |
|---|---|
| `PoolGame` | `common.po.Pool` |
| `PoolGame._seed` | `i` |
| `PoolGame._lastBreaker` | `q` |
| `PoolGame.Automatic` | `g` |
| `PoolGame.Turn` | `m_turn` |
| `PoolGame.TurnNumber` | `m_turnNum` |
| `PoolGame.GroupsJustAssigned` | `x` |
| `PoolGame.InitialAimState` | `m_aimStateInit` |
| `PoolGame.Phase` | `m_currentState` |
| `PoolGame.ActionReset` | `actionReset` |
| `PoolGame.CanPlaceBall` | `Aj` |
| `PoolGame.IsOpeningBreakForLastHint` | `Bj` |
| `PoolGame.DoNotifyTimeElapsed` | `doNotifyTELAPS` |
| `PoolGame.DoNotifyTStat` | `doNotifyTStat` |
| `PoolGame.DoSetSlot` | `doSetSlot` |
| `PoolGame.DoUpdatePlacedBall` | `doUpdatePB` |
| `PoolGame.CanUpdatePlacedBall` | `Fj` |
| `PoolGame.IsOnTable` | `isInSlot` |
| `PoolGame.SelectGroup` | `selectType` |
| `PoolGame.PlaceBallAvoidingOverlap` | `Sj` |
| `PoolGame.BuildShotResult` | `tj` |
| `PoolGame.OnWrongPocket` | `Vj` |
| `PoolGame.SetInitialAimState` | `Wj` |
| `PoolGame.IsWhiteBall` | `xj` |
| `PoolGame.AssignGroups` | `Xj` |
| `PoolGame.IsRackUntouched` | `yj` |
| `PoolGame.EndGame` | `Yj` |
| `PoolGame.SetSetup` | `Zj` |
| `PoolGame.EightBallBits` | `_d` |
| `PoolGame.EightBallTypes` | `_f` |
| `PoolGame.NineBallBits` | `nineBallD` |
| `PoolGame.NineBallTypes` | `nineBallF` |
| `PoolGame.DoNotifyTStat` | `O && z && flag (dead recompute branch)` |
| `PoolGame.DoStrike` | `if (!z)` |

## src/Common/Pool/PoolLayout.cs

| C# | Original |
|---|---|
| `PoolLayout.InitPoint` | `PoolConsts.initPoint` |
| `PoolLayout.AimBallInitial` | `PoolConsts.aimBallInitial` |
| `PoolLayout.T` | `PoolConsts.T` |
| `PoolLayout.AimBallInitPoint` | `PoolConsts.aimBallInitPoint` |
| `PoolLayout.AimBallFinalPoint` | `PoolConsts.aimBallFinalPoint` |
| `PoolLayout.Ta` | `PoolConsts.Ta` |
| `PoolLayout.Obstacle1` | `PoolConsts.obstacle1` |
| `PoolLayout.Obstacle2` | `PoolConsts.obstacle2` |
| `PoolLayout.Obstacle3` | `PoolConsts.obstacle3` |
| `PoolLayout.Obstacle4` | `PoolConsts.obstacle4` |
| `PoolLayout.Obstacle5` | `PoolConsts.obstacle5` |
| `PoolLayout.Obstacle6` | `PoolConsts.obstacle6` |
| `PoolLayout.Obstacle7` | `PoolConsts.obstacle7` |
| `PoolLayout.Obstacle8` | `PoolConsts.obstacle8` |
| `PoolLayout.Obstacle9` | `PoolConsts.obstacle9` |
| `PoolLayout.Obstacle10` | `PoolConsts.obstacle10` |
| `PoolLayout.Obstacle11` | `PoolConsts.obstacle11` |
| `PoolLayout.Obstacle12` | `PoolConsts.obstacle12` |
| `PoolLayout.Obstacle13` | `PoolConsts.obstacle13` |
| `PoolLayout.Obstacle14` | `PoolConsts.obstacle14` |
| `PoolLayout.Obstacle15` | `PoolConsts.obstacle15` |
| `PoolLayout.Obstacle16` | `PoolConsts.obstacle16` |
| `PoolLayout.Obstacle17` | `PoolConsts.obstacle17` |
| `PoolLayout.Obstacle18` | `PoolConsts.obstacle18` |
| `PoolLayout.Obstacle19` | `PoolConsts.obstacle19` |
| `PoolLayout.Obstacle20` | `PoolConsts.obstacle20` |
| `PoolLayout.Obstacle21` | `PoolConsts.obstacle21` |
| `PoolLayout.Obstacle22` | `PoolConsts.obstacle22` |
| `PoolLayout.Slot1` | `PoolConsts.slot1` |
| `PoolLayout.Slot2` | `PoolConsts.slot2` |
| `PoolLayout.Slot3` | `PoolConsts.slot3` |
| `PoolLayout.Slot4` | `PoolConsts.slot4` |
| `PoolLayout.Slot5` | `PoolConsts.slot5` |
| `PoolLayout.Slot6` | `PoolConsts.slot6` |
| `PoolLayout.Lb` | `PoolConsts.Lb` |
| `PoolLayout.Mb` | `PoolConsts.Mb` |
| `PoolLayout.Nb` | `PoolConsts.Nb` |
| `PoolLayout.Ob` | `PoolConsts.Ob` |
| `PoolLayout.Pb` | `PoolConsts.Pb` |
| `PoolLayout.Qb` | `PoolConsts.Qb` |
| `PoolLayout.Color` | `PoolConsts.color` |
| `PoolLayout.PocketBoxes` | `PoolBall.slot[]` |

## src/Common/Pool/PoolMath.Tables.cs

| C# | Original |
|---|---|
| `PoolMath.CosTable` | `i[]` |
| `PoolMath.TanTable` | `j[]` |
| `PoolMath.AcosTable` | `k[]` |
| `PoolMath` | `common.po.PoolMath` |

## src/Common/Pool/PoolSetup.cs

| C# | Original |
|---|---|
| `PoolSetup` | `common.po.PoolSetup` |
| `PoolSetup.WinFlag` | `b` |

## src/Common/Pool/ShotResult.cs

| C# | Original |
|---|---|
| `ShotResult` | `common.po.PoolData` |
| `ShotResult.SideCollided` | `c` |
| `ShotResult.CopyTo` | `Kw` |
| `ShotResult.Read` | `read(YIPoint[])` |
| `ShotResult.Read(WireReader)` | `read(DataInput)` |

## src/Common/Pool/TableGeometry.cs

| C# | Original |
|---|---|
| `TableGeometry` | `common.po.PoolSetup static initialiser (Hashtable)` |

## src/Common/Pool/TrainingSetup.cs

| C# | Original |
|---|---|
| `TrainingSetup` | `common.po.TrainingSetup` |
| `TrainingSetup.WhiteBallPocketed` | `turnPocketed.contains(whiteBall)` |

## src/Common/Pool/YLine.cs

| C# | Original |
|---|---|
| `YLine` | `common.po.YLine` |

## src/Common/Pool/YPoint.cs

| C# | Original |
|---|---|
| `YPoint` | `common.po.YPoint` |

## src/Common/Pool/YRectangle.cs

| C# | Original |
|---|---|
| `YRectangle` | `common.po.YRectangle` |

## src/Common/Pool/YVector.cs

| C# | Original |
|---|---|
| `YVector` | `common.po.YVector` |
| `YVector.Projection` | `Dt` |
| `YVector.Shorten` | `setAbs` |
| `YVector.AngleFrom` | `tt` |

## src/Common/Protocol/Keystream.cs

| C# | Original |
|---|---|
| `Keystream` | `common.yutils.Translater` |

## src/Common/Protocol/Wire/IWireSerializable.cs

| C# | Original |
|---|---|
| `IWireSerializable` | `common.io.YData` |

## src/Common/Protocol/Wire/WirePropertyOrder.cs

| C# | Original |
|---|---|
| `WirePropertyOrder.StringHash` | `String.hashCode` |
| `WirePropertyOrder` | `java.util.Hashtable<String, String> (Java 8)` |

## src/Common/Protocol/Wire/WireReader.cs

| C# | Original |
|---|---|
| `WireReader` | `java.io.DataInputStream` |
| `WireReader.ReadByte` | `readByte` |

## src/Common/Protocol/Wire/WireText.cs

| C# | Original |
|---|---|
| `WireText` | `DataOutput.writeUTF/DataInput.readUTF` |

## src/Common/Protocol/Wire/WireWriter.cs

| C# | Original |
|---|---|
| `WireWriter.WriteString` | `writeUTF` |
| `WireWriter` | `java.io.DataOutputStream` |
| `WireWriter.WriteByte` | `writeByte(int)` |
| `WireWriter.WriteShort` | `writeShort(int)` |

## src/Common/Protocol/YahooFrameCodec.cs

| C# | Original |
|---|---|
| `YahooFrameCodec` | `y.net.YahooSocket, server.net.YahooSocket` |
| `YahooFrameCodec.Parse` | `YahooBufferedOutputStream.writeInt` |

## src/Data/AccountResult.cs

| C# | Original |
|---|---|
|  | `login.Login` |

## src/Data/AccountService.cs

| C# | Original |
|---|---|
| `AccountService` | `login.Login` |
|  | `logout` |
|  | `newLoginDirect` |
|  | `login` |
|  | `changePassword` |
|  | `isValidCookie` |
|  | `isValidName` |

## src/Data/BanType.cs

| C# | Original |
|---|---|
|  | `IgnoredEntry` |

## src/Data/PlayerSnapshot.cs

| C# | Original |
|---|---|
|  | `YahooProfileId.updateValues` |

## src/Data/PoolStore.cs

| C# | Original |
|---|---|
|  | `incrementWins` |
|  | `incrementLosses` |
|  | `incrementDraws` |
|  | `notifyBan` |
|  | `notifyMute` |
|  | `YahooRoom.ban` |
|  | `assyncDelete("name", ...)` |
|  | `MySQLTable` |

## src/Server/Net/LegacyConnection.cs

| C# | Original |
|---|---|
| `LegacyConnection` | `server.net.YahooSocket + YahooServerConnection` |
| `LegacyConnection.WriteLoopAsync` | `YahooConnectionId.flush -> requestClose` |

## src/Server/Persistence/IPoolPersistence.cs

| C# | Original |
|---|---|
| `IPoolPersistence` | `assync* calls` |

## src/Server/Persistence/StorePersistence.cs

| C# | Original |
|---|---|
| `StorePersistence` | `MySQLAssync` |

## src/Server/Rooms/BanEntry.cs

| C# | Original |
|---|---|
|  | `IgnoredEntry` |

## src/Server/Rooms/ClientSession.cs

| C# | Original |
|---|---|
| `ClientSession` | `server.io.YahooConnectionId` |
|  | `close()` |

## src/Server/Rooms/CueState.cs

| C# | Original |
|---|---|
| `CueState` | `server.po.Cue` |

## src/Server/Rooms/EnglishState.cs

| C# | Original |
|---|---|
| `EnglishState` | `server.po.English` |

## src/Server/Rooms/FloodRecord.cs

| C# | Original |
|---|---|
| `FloodRecord` | `server.yutils.FloodRecord` |

## src/Server/Rooms/GameHistory.cs

| C# | Original |
|---|---|
| `GameHistory` | `common.yutils.GameHistory` |

## src/Server/Rooms/GameLoop.cs

| C# | Original |
|---|---|
| `GameLoop` | `ReverseClock (per-table timer)` |

## src/Server/Rooms/Lobby.cs

| C# | Original |
|---|---|
| `Lobby` | `server.net.YahooServer / YahooPoolServer, login half of YahooServerConnection` |
| `Lobby.FinishLogin` | `aquireProfileId` |
| `Lobby.FormatDate` | `Date.toString()` |
|  | `handleOpen` |
|  | `releaseProfileId` |

## src/Server/Rooms/Message.cs

| C# | Original |
|---|---|
| `Message.Table` | `YahooTable.writeHeader` |
| `Message.Hashtable` | `writeHashtable` |
| `Message.Vector` | `writeVector` |
| `Message` | `id.write(...) ... id.flush()` |

## src/Server/Rooms/PlayerProfile.cs

| C# | Original |
|---|---|
| `PlayerProfile` | `server.yutils.YahooProfileId` |
| `PlayerProfile` | `server.po.YahooPoolProfileId` |
|  | `getIgnoredEntry` |
|  | `YahooPoolProfileId.getProfile` |

## src/Server/Rooms/PoolTable.cs

| C# | Original |
|---|---|
| `PoolTable` | `server.po.YahooPoolTable` |
| `PoolTable.HandleStopMoving` | `doUpdateGame()` |
| `PoolTable.OnStateLoaded` | `rd` |
| `PoolTable.Tick` | `ReverseClock calling poolEngine.handleTimer` |

## src/Server/Rooms/Ratings.cs

| C# | Original |
|---|---|
| `Ratings.Provisional` | `YahooUtils.provisional` |
| `Ratings` | `YahooTable.computeRating` |

## src/Server/Rooms/Room.cs

| C# | Original |
|---|---|
| `Room` | `server.yutils.YahooRoom` |
| `Room` | `server.po.YahooPoolRoom` |
| `Room.ReadHashtable` | `YahooUtils.readHashtable` |
|  | `addId` |
|  | `parseData` |
|  | `doWatch` |
|  | `doExitId` |
|  | `doInformation` |
|  | `doInvite` |

## src/Server/Rooms/ServerOptions.cs

| C# | Original |
|---|---|
| `ServerOptions.Port` | `newyahoo.port.pool` |

## src/Server/Rooms/Table.cs

| C# | Original |
|---|---|
| `Table` | `server.yutils.YahooTable` |
|  | `leaveId` |
|  | `open` |
|  | `release` |
|  | `pruneStaleState` |
|  | `joinId` |
|  | `updateGame` |
|  | `parseData` |
|  | `handleStop` |
|  | `doSit` |

## tests/Client.Tests/FakeGamesTable.cs

| C# | Original |
|---|---|
| `FakeGamesTable.ProcessEvent` | `YahooGamesTable.processEvent` |
| `FakeGamesTable.HandleUpdateStatus` | `YahooGamesTable.handleUpdateStatus` |
| `FakeGamesTable.CreateSeat` | `Sz` |
| `FakeGamesTable.DoSit` | `doSit` |
| `FakeGamesTable.SetSit` | `setSit` |
| `FakeGamesTable.DoChangeHost` | `doChangeHost` |
| `FakeGamesTable.UpdateStartButton` | `hq` |
| `FakeGamesTable.UpdateStatus` | `Kq` |
| `FakeGamesTable.UpdateWaitingStatus` | `Jq` |
| `FakeGamesTable.SetStatus` | `Mq(i, s, false, false)` |
| `FakeGamesTable.ShowStatus` | `_r` |
| `EditorPlaceholder` | `y.po.TableColorEditor` |
| `EditorPlaceholder.HitTestDisabled` | `c` |
| `FakeGamesTable` | `YahooPoolTable` |
| `FakeGamesTable` | `YahooTable` |
| `FakeGamesTable` | `YahooGamesTable` |
| `FakeGamesTable..ctor` | `YahooPoolTable.rq` |
| `FakeGamesTable..ctor` | `YahooGamesTable.rq` |
| `FakeGamesTable..ctor` | `YahooPoolTable.createArea` |
| `FakeGamesTable..ctor` | `YahooGamesTable.createArea` |
| `FakeGamesTable..ctor` | `YahooTable.setup` |
| `FakeGamesTable..ctor` | `oA` |
| `FakeGamesTable.DoSit` | `deactivateControls` |
| `FakeGamesTable.DoSit` | `Rq` |

## tests/Client.Tests/GalleryListsTests.cs

| C# | Original |
|---|---|
| `GalleryListsTests.GalleryRatingSort` | `y.yutils.RatingSort` |

## tests/Client.Tests/Headless.cs

| C# | Original |
|---|---|
| `Headless.Show` | `pack/addNotify/reshape` |

## tests/Client.Tests/ImageReaderTests.cs (removed: the images are PNG files in src/Client/Client/Assets/Images now)

| C# | Original |
|---|---|
| `ImageReaderTests` | `PixelGrabber` |
| `ImageReaderTests` | `getImagePixels` |

## tests/Client.Tests/InputWidgetTests.cs

| C# | Original |
|---|---|
| `InputWidgetTests.ArrowPolygonsMatchJava` | `Arrow.Jy` |

## tests/Client.Tests/ListBehaviourTests.cs

| C# | Original |
|---|---|
| `ListBehaviourTests` | `y.utils.Sort.quickSort` |

## tests/Client.Tests/PageWindowSystemTests.cs

| C# | Original |
|---|---|
| `PageWindowSystemTests.TestFrame` | `WINDOW_DESTROY` |

## tests/Client.Tests/PoolTestTable.cs

| C# | Original |
|---|---|
| `PoolTestTable.MyTurn` | `Jd` |
| `PoolTestTable.NotMyTurn` | `Id` |
| `PoolTestTable.Start` | `pool.setup(); pool.setRunning(true)` |
| `PoolTestTable` | `YahooPoolTable` |
| `PoolTestTable..ctor` | `rackPos/initPos` |

## tests/Client.Tests/TestGame.cs

| C# | Original |
|---|---|
| `TestGame` | `common.yutils.Game` |

## tests/Common.Tests/Crc32.cs

| C# | Original |
|---|---|
| `Crc32` | `java.util.zip.CRC32` |

## tests/Common.Tests/PoolSim.cs

| C# | Original |
|---|---|
| `PoolSim` | `PoSim` |

## tests/Common.Tests/WireTextTests.cs

| C# | Original |
|---|---|
| `WireTextTests` | `writeUTF/readUTF` |

## tests/Data.Tests/DatabaseTests.cs

| C# | Original |
|---|---|
| `DatabaseTests` | `Login.hashPassword` |
