# YPool

YPool brings back **Yahoo! Pool**, the online pool game from Yahoo! Games, as a modern .NET application. It has a
desktop client for Windows, macOS and Linux, a browser client, and a server you can host yourself. It looks and plays like the
original: the same lobby, rooms, tables and physics, drawn pixel for pixel like the original Java applet but sharp
at any screen size or DPI.

- **Games:** 8-ball, 9-ball, and training modes for both, rated or unrated, with an optional shot clock.
- **Lobby:** 277 classic rooms (15 listed in the room browser), room and table chat, private messages, invitations,
  player information, avatars, ignores, and ratings with win/loss records and streaks.
- **Moderation:** admins can mute and ban players, table hosts can boot them, and the server has flood protection.
- **Client:** Windows, macOS and Linux (Avalonia), 50 languages, crisp scaling plus optional smooth motion.
- **In the browser:** the same client compiled to WebAssembly. The server can host it at `/play/`, or you can put
  its files on any static web host (see [Playing in a browser](#playing-in-a-browser)).
- **Shot recorder:** every shot at your tables is recorded exactly, so you can step back through them, replay them
  and export them to a file for diagnosing physics problems (see [Shot recorder](#shot-recorder)).
- **Server:** one process that runs the game protocol (over TCP, and over a WebSocket for browsers), the account
  endpoints and, optionally, the browser client's files. It's backed by PostgreSQL, SQL Server or SQLite. It creates and upgrades its database by itself.
- **Faithful to the original:** it plays, looks and behaves as the original did, over a compact protocol of its own
  (see [The game protocol](#the-game-protocol)), optionally inside TLS. The original Java applet's protocol is gone:
  the applet can't connect any more.

## Quick start

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download) and its WebAssembly build tools (for the browser
client, which the server builds and hosts): `dotnet workload install wasm-tools`. This uses SQLite, so there's
nothing else to install.

```sh
# 1. Start the server (game protocol on TCP 11998, accounts and the browser client on http://localhost:5080)
dotnet run --project src/Server -- --Database:Provider Sqlite
# to play in a browser, open http://localhost:5080/play/

# 2. In another terminal, start the client
dotnet run --project src/Client/Client.Desktop
```

In the client's sign-in window choose **Register** to create an account, and you're in the Beginner Lounge. Start
a second client and register another player to play against yourself, or create a **training** table to practise.

To use PostgreSQL instead, which is the server's default: `docker compose up -d` starts one that matches the
default connection string. Then run the server without `--Database:Provider` (see
[Configuring the server](#configuring-the-server)).

## How it fits together

```
 YPool client ──HTTP──▶ ┌──────────── YPool.Server ─────────────┐
 (desktop app)          │  account endpoints  (HTTP, 5080)      │
       │                │  game server        (TCP, 11998)      │──▶ database
       └──────TCP──────▶│  rooms · tables · physics · ratings   │    (PostgreSQL / SQL Server / SQLite)
                        │                                       │
 YPool client ──HTTP──▶ │  /game: the game protocol over a      │
 (browser)    ──WS────▶ │  WebSocket · /play/: the client files │
                        └───────────────────────────────────────┘
```

1. The client signs in (or registers) over HTTP and gets back a session token.
2. It connects to the game server (TCP from the desktop; a WebSocket to `/game` from a browser, which carries the
   same bytes), opens a room and presents the token.
3. From then on everything is the game protocol: room state, chat, tables, and the shots. The client sends each
   strike; the server and every client at the table play it with the same fixed-point physics, and only the server
   judges it. It also updates the ratings and records the game.

## Repository layout

| Path | What it is |
|---|---|
| `src/Common` (`YPool.Common`) | Shared by client and server: the pool physics (`Pool/Kernel`: 16.16 fixed point, and proved, see [`proofs/`](proofs/README.md)), the rules for each game type, game state and its serialisation, and the game protocol (`Protocol/`: its encoding, frames and messages). No I/O and no threads. |
| `src/Data` (`YPool.Data`) | The database layer (Entity Framework Core): accounts and passwords (`AccountService`), pool profiles, bans, rooms and game records (`PoolStore`), provider selection and the room seed. |
| `src/Data.PostgreSql`, `src/Data.SqlServer`, `src/Data.Sqlite` | The database migrations, one project per provider. |
| `src/Server` (`YPool.Server`) | The server (ASP.NET Core). `GameServerService` and `Net/` accept game connections; `Rooms/` holds the lobby, rooms, tables, pool tables, ratings and the single game-loop thread; `Persistence/` queues database work off that thread; `Http/` has the account endpoints. Settings are in `appsettings.json`. |
| `src/Client/Client.Core` (`YPool.Client.Core`) | The client minus the UI: the connection and transports (`Protocol/`, `Transport/`), the room and table protocol (`Room/`, `Pool/`), local physics, shot clock, account requests (`Accounts/`) and the strings in 50 languages (`Text/`). |
| `src/Client/Client` (`YPool.Client`) | The client UI on Avalonia: a drawing layer that reproduces the applet's rendering (`Awt/`), the Yahoo widget toolkit (`Toolkit/`), the lobby (`Room/`), the table window (`Table/`), pool drawing (`Pool/`), audio, and the embedded fonts, sounds and images (`Assets/`). |
| `src/Client/Client.Desktop` (`YPool.Client.Desktop`) | The desktop app (the `YPool` executable). |
| `src/Client/Client.Browser` (`YPool.Client.Browser`) | The browser app (WebAssembly): the page (`wwwroot/`: `index.html`, `ypool.json`, `ypool.js` for sound, storage and downloads) and the platform glue. The frames are windows on the page (`Hosting/PageWindowSystem` in `YPool.Client`). |
| `tests/` | xUnit tests for each project (see [Tests](#tests)). `tests/Original` isn't one: it is the original's physics, as first ported, kept for the recordings to be played on. |
| `proofs/` | The proofs of the physics and the rules: theorems that hold for every shot, checked by a program. |
| `tools/YPool.Bot` | A scripted player that signs in and chats, creates tables, sits and starts games, driven from stdin. |
| `tools/CodeStyle` | The code-style rules (a Roslyn analyzer the build runs) and the tool that fixes them (see [Code style](#code-style)). |
| `tools/YPool.FontAtlas` | Writes the glyph atlas (`src/Client/Client/Assets/Fonts/glyphs.bin`): the bundled fonts' metrics, advances and glyphs as FreeType gives them, so text measures and draws the same, and as the original did, on every platform, plus the hand fixes in its `Fixes/` (BDF files, editable in bitmap font editors: see its README) to glyphs Liberation's hinting rounds badly. Rerun it if the fonts, its sizes or the fixes change. |
| `tools/YPool.ShotTool` | Reads shot recorder exports and replays their shots from the saved state (see [Shot recorder](#shot-recorder)). |
| `tools/YPool.ProofTranslator` | Turns the physics' C# into Dafny, the language it is proved in (see [`proofs/`](proofs/README.md)). |
| `tools/YPool.PhysicsFuzz` | Fuzzes the physics: millions of made-up shots, every tick checked against rules every shot must keep; failures saved as shot recorder files (see [Fuzzing the physics](#fuzzing-the-physics)). |
| `tools/YPool.ProtocolBench` | Times the game protocol: the real server and clients over loopback TCP, or the server's work alone (see [The game protocol](#the-game-protocol)). |
| `tools/ui-reference` | The reference rig that screenshots the original applet for pixel comparisons (Linux, Xvfb). |
| `baselines/` | Reference data recorded from the original Java code (physics traces, protocol sessions, UI screenshots) that the tests check against. See its README. |
| `docs/` | `name-map.md` (original Java names → these names, code and database), `divergences.md` (every deliberate difference from the original) and `later-applet.md` (how the later 2009 Yahoo! applet differs: the status line in the banner, its physics). |

## The game protocol

The client and server speak a compact binary protocol of their own (`src/Common/Protocol`; the full description
is in [docs/protocol.md](docs/protocol.md)):

- **Handshake:** the client sends `YPNET` and its protocol version; the server accepts it or says which version it
  speaks.
- **Frames:** a length and a channel (variable-length integers, so a room message costs 2–3 bytes of framing), then
  the payload. Channel 0 opens and closes rooms; each open room has a channel of its own.
- **Messages:** one byte saying which, then the fields: integers zig-zag encoded as variable-length integers, text
  as UTF-8. Every client message is a typed record (`ClientMessage`) that the server decodes and checks as it
  arrives, off the game loop; the server builds each message once, into pooled buffers, and sends the same bytes to
  everyone it concerns. Entering a room is one snapshot instead of a burst of messages per player and table.
- **Tables:** a screen asks (to sit, to start, to strike), the server answers by the proved rules
  (`src/Common/Pool/Kernel`), and everyone there is sent the table as it is after the change. No screen judges a shot or
  keeps a game of its own, so none can disagree with the server.
- **No encryption of its own:** TLS when the server has a certificate (see [Configuring the server](#configuring-the-server)).

`tools/YPool.ProtocolBench` times it: `dotnet run -c Release --project tools/YPool.ProtocolBench -- 150 2 300 100`
runs 150 tables of four players on the real server over loopback TCP; `-- loop` times the server's work alone, on
one thread (set `DOTNET_TieredCompilation=0` for steady numbers from a run that short); `-- codec` times the
encoding's hot paths.

## Configuring the server

The settings are in `src/Server/appsettings.json`. Any of them can be overridden on the command line
(`--Server:Port 12000`) or with an environment variable (`Server__Port=12000`).

| Setting | Default | Notes |
|---|---|---|
| `Database:Provider` | `PostgreSql` | `PostgreSql`, `SqlServer` or `Sqlite` (case-insensitive; `postgres` and `mssql` work too) |
| `ConnectionStrings:PostgreSql`, `:SqlServer`, `:Sqlite` | the provider's default (below) | one per provider, so changing `Database:Provider` is enough to switch |
| `ConnectionStrings:YPool` | not set | if set, used whatever the provider |
| `Server:Port` / `Server:BindAddress` | `11998` / `0.0.0.0` | the game protocol (TCP) |
| `Server:CertificatePath` | empty | the game port's TLS certificate: a `.pfx`/`.p12` (with `Server:CertificatePassword`) or a PEM certificate (with `Server:CertificateKeyPath`, and the password if its key is encrypted). Empty: the web side's `Kestrel:Certificates:Default`, if set. With neither, the game port is plain TCP. Desktop clients then need `--tls true`. |
| `Https:Enabled` | `false` | HTTPS on the web side, and TLS on the game port (see [HTTPS](#https)) |
| `Https:Port` | `443` | the HTTPS port. On Linux a port below 1024 needs a permission |
| `Https:Name` | empty | the domain or public IP address that players connect to. Empty: the router's public address, if UPnP is on |
| `Https:AcceptLetsEncryptTerms` | `false` | `true`: you agree to Let's Encrypt's terms, and the server gets its certificates there |
| `Https:Folder` | empty | where the keys and certificates are kept. Empty: `YPool/https` in the user's application data |
| `Https:Directory` | Let's Encrypt | where certificates are ordered (an ACME directory) |
| `Urls` | `http://0.0.0.0:5080` | the account endpoints (HTTP); also `--urls` |
| `Server:RequiredClientHash` | empty (off) | a SHA-256 the client must report in its agent string |
| `Server:MaxConnections` | `1000` | how many game connections may be open at once, one for each player's screen; `0`: no limit. The web port takes five times as many |
| `Server:MaxConnectionsPerAddress` | `200` | how many of them from one address, and how many new ones from it a minute; `0`: no limit. A school or an office is one address. So is a reverse proxy on another computer: use `0` behind one (one on this computer isn't limited) |
| `Server:MaxWrongPasswordsPerAddress` | `100` | how many wrong passwords may come from one address in an hour, for all accounts together; `0`: no limit (for a reverse proxy on another computer, as above) |
| `Server:MaxNewAccountsPerAddress` | `30` | how many accounts one address may make in an hour; `0`: no limit |
| `WebClient:Enabled` | `true` | serve the browser client (when its files are in `WebClient:Folder`) |
| `WebClient:Path` | `/play` | where it's served; `/` serves it at the site's root (the status line moves to `/status`) |
| `WebClient:Folder` | `webclient` | the client's files (put there by the server's build); relative to the server's folder |
| `Upnp:Enabled` | `false` | forward the server's ports on the router automatically (see [Players outside your network](#players-outside-your-network)) |
| `Upnp:ForwardWebPort` | `true` | forward the web port too (sign-in, the browser client), not just the game port |
| `Upnp:LeaseMinutes` | `60` | how long the router keeps each forwarding; a week (`10080`) at most; renewed at half that. `0`: until the server removes it |
| `Upnp:SearchAddress` | `239.255.255.250:1900` | where to look for the router: the UPnP multicast address (searched from every network adapter, and sent to each adapter's gateway), or one router's address (e.g. `192.168.1.1:1900`) |
| `Upnp:DescriptionAddress` | empty | the router's UPnP description (e.g. `http://192.168.1.1:5000/rootDesc.xml`), to skip the search |
| `WebClient:AllowedOrigins` | not set (any) | the sites whose pages may use the account endpoints and the game socket, e.g. `--WebClient:AllowedOrigins:0 https://pool.example.com`. The server's own pages are always allowed, and so are clients that aren't browsers. |

On startup the server **creates the database if it doesn't exist**, applies any new migrations and adds the rooms.
Requests are only served once the database is ready.

| Provider | Default connection string | Other examples |
|---|---|---|
| PostgreSQL | `Host=localhost;Port=5432;Database=ypool;Username=postgres;Password=postgres` | |
| SQL Server | `Server=localhost;Database=ypool;Integrated Security=True;TrustServerCertificate=True` (Windows login) | LocalDB: `Server=(localdb)\MSSQLLocalDB;Database=ypool;Integrated Security=True`; SQL login: `Server=host,1433;Database=ypool;User Id=ypool;Password=...;TrustServerCertificate=True` |
| SQLite | `Data Source=<local app data>/YPool/ypool.db` (`%LOCALAPPDATA%\YPool\ypool.db` on Windows, `~/.local/share/YPool/ypool.db` on Linux) | `Data Source=C:\YPool\ypool.db` (relative paths are relative to the working directory) |

- **PostgreSQL:** `docker compose up -d` starts PostgreSQL with the default login. `docker compose --profile
  sqlserver up -d` adds a SQL Server too; `docker-compose.yml` shows its connection string.
- **SQL Server:** the login needs permission to create the database on first start, or you can create an empty
  `ypool` database for it. Names compare exactly (case-sensitive), as on the other providers.
- **SQLite:** the folder and file are created as needed. Good for trying it out and small servers; use PostgreSQL
  or SQL Server for anything busier.
- Each provider starts with an empty database (apart from the rooms). There is no tool to copy data between them.

**Admins.** An account is an admin when its `flags` include 4, for example
`UPDATE accounts SET flags = flags | 4 WHERE name = 'alice';`. Admins get the moderation panel in player information.

**Accounts over HTTP.** The client calls `POST /applet/login`, `/applet/register`, `/applet/change-password`
and `/applet/reset-password`.
The original Java applet's sign-in works against them when its `login_url`, `register_url` and `change_password_url`
parameters point at them (as `tools/ui-reference` does). `GET /` shows a status line.

**Passwords.**

- A new password has 8 to 128 characters, and isn't one of the well-known ones or the account's name. Older ones still work.
- After ten wrong passwords for an account, an address gets one more try every three minutes. An account takes a hundred wrong ones an
  hour from everywhere; its player can still sign in where they last did.
- The database keeps passwords as salted hashes (PBKDF2), and sign-ins as hashes too.
- Changing the password signs the player's other screens out, and takes them out of the rooms.
- **A recovery code** resets a forgotten password ("Forgot Password" when signing in). The game shows it once, when the account is made, or at the
  next sign-in for an older account. Resetting or changing the password gives a new one. The server only keeps a hash of it and has no e-mail
  addresses, so without the code there is no way back into the account.
- Without HTTPS anybody on the way can read a password. Use it for players on the internet (see [HTTPS](#https)). The log says so when a
  password comes in over the internet without it.
- Behind a reverse proxy the server sees the proxy's address for everybody. The environment variable
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` has it take the player's from the `X-Forwarded-For` header. Set it only if nobody can reach the
  web port except through the proxy: anyone who can may write what they like in that header.

**Game socket.** `/game` is a WebSocket that carries the game protocol, byte for byte as on the TCP port, for the
browser client. Behind a reverse proxy, forward WebSocket upgrades for it; on an `https` site the client uses `wss`.

**Your own certificate.** The settings `Server:CertificatePath` or `Kestrel:Certificates:Default` put the game port under TLS (1.2 or 1.3).
Desktop clients then need `--tls true`. For the web side as well, set `Https:Enabled`, use Kestrel's own settings, or put a reverse proxy in
front. The next part is about certificates that the server gets or makes itself.

### HTTPS

HTTPS is off at first. Without it everything is unencrypted, which is fine on a home network but not over the internet. With `Https:Enabled` the
server listens for HTTPS on port 443 as well, and the game port speaks TLS too, so **desktop clients must then use TLS** (`--tls true`, or
`--server https://...`).

**With a domain** that points at the server:

```sh
dotnet run --project src/Server -- --Https:Enabled true --Https:Name pool.example.com --Https:AcceptLetsEncryptTerms true
```

**With only a public IP address** (leave the name out if UPnP is on: the router says it):

```sh
dotnet run --project src/Server -- --Https:Enabled true --Https:Name 203.0.113.7 --Https:AcceptLetsEncryptTerms true
```

- Either way the server gets a certificate from [Let's Encrypt](https://letsencrypt.org/), free, that browsers and the desktop client trust, and
  renews it while it runs. The ones for an address last six days, so a server that was off for a week gets a new one when it starts.
- `Https:AcceptLetsEncryptTerms` says that you agree to [its subscriber agreement](https://letsencrypt.org/repository/). Nothing is sent to it
  without that. Certificates are listed publicly, with the name or address.
- **Let's Encrypt must reach the server on port 80** of that name or address. With `Upnp:Enabled` the router is asked to forward port 80 to the
  web port. Otherwise forward it by hand, from port 80 outside to `5080` here, and `443` to `443`.
- If it fails, the log says why and when the next try is, and the server's own certificate is used until then.
- To try it out without using up Let's Encrypt's limits, use its staging service. Browsers don't trust those certificates:
  `--Https:Directory https://acme-staging-v02.api.letsencrypt.org/directory`.

**Encryption only, without Let's Encrypt** (a home network, port 80 can't be opened, or you just don't want it):

```sh
dotnet run --project src/Server -- --Https:Enabled true
```

The server makes a certificate itself. It encrypts just as well, but nobody vouches that the server is the right one:

- Browsers show a warning, which each player has to click through. Some phones may refuse the game's connection even then.
- The desktop client refuses it, unless it's told the certificate's fingerprint, which is in the server's log. Give it to your players some safe
  way. With it they can be as sure of the server as with a trusted certificate:
  `--server https://203.0.113.7/ --fingerprint <fingerprint>`.
- `--fingerprint remember` needs nothing from you: the client trusts the server it finds the first time and refuses any other at that address from
  then on, as SSH does. If you give the server a new key on purpose, players delete its line in `known-servers.txt`, next to the client's
  `settings.json`.
- `--fingerprint any` takes whatever certificate the server shows. Nobody can listen in, but somebody in between could pass for the server.
- The fingerprint is of the server's key and stays the same, whichever certificate it has, as long as the files in `Https:Folder` are kept.
  Whoever has those files can pass for the server.

Players who come over the internet to the plain web port are sent on to HTTPS, and no password is taken there. On this computer and on the
same network the plain port goes on working. The status page (`GET /`) shows which certificate is in use and until when.

### Players outside your network

Players on other networks need the router to forward two TCP ports to the server: the game port (`11998`) and the
web port (`5080`, for signing in and the browser client). The server can ask the router to do it (UPnP):

```sh
dotnet run --project src/Server -- --Upnp:Enabled true
```

Once the server is listening it finds the router, forwards both ports to this computer, and logs the router's
public address, which is what players outside connect to (`--host <address>` on the desktop, or
`http://<address>:5080/play/` in a browser). The forwardings are renewed while the server runs and removed when it
stops. Whatever fails is tried again every minute, so the router can be restarted, or have UPnP turned on, at any time.
The status page (`GET /`) shows how it went.

- The router must have UPnP turned on (often called "UPnP" or "UPnP IGD" in its settings).
- The search goes out of every network adapter (so virtual adapters from Hyper-V, WSL or Docker don't get in the
  way) and straight to each adapter's gateway. If nothing answers, the server tries where common routers keep their
  UPnP description (miniupnpd's `:5000/rootDesc.xml`, FRITZ!Box's `:49000/igddesc.xml`) on each gateway.
- If it still isn't found, the log lists the adapters it searched from and what answered. Point it at the router with
  `--Upnp:SearchAddress 192.168.1.1:1900`, or at its description with `--Upnp:DescriptionAddress <address>` (UPnP
  tools such as `upnpc -l` show it), or forward the ports by hand. The server carries on either way.
- If the router already forwards a port to another computer, that port is left alone and the server says so.
- Only ports open to other computers are forwarded: a web server listening on `localhost` only isn't.
- It's IPv4 UPnP (the `WANIPConnection` and `WANPPPConnection` services). NAT-PMP/PCP-only routers aren't
  supported, and a provider's carrier-grade NAT can't be opened from home at all.

## Running the client

```sh
dotnet run --project src/Client/Client.Desktop -- --host games.example.com --web https://games.example.com/
```

| Option | Default | Notes |
|---|---|---|
| `--host` / `--port` | `127.0.0.1` / `11998` | the game server (env `YPOOL_HOST`, `YPOOL_PORT`) |
| `--tls` | off | `true` when the game server has a certificate (env `YPOOL_TLS`) |
| `--server` | none | one address instead of `--host`, `--web` and `--tls`, e.g. `https://games.example.com/` (env `YPOOL_SERVER`) |
| `--fingerprint` | none | for a server with a certificate of its own making: the fingerprint from its log, `remember` to trust the first server there and no other after it, or `any` to encrypt without checking who the server is (see [HTTPS](#https)). Turns TLS on (env `YPOOL_FINGERPRINT`) |
| `--web` | `http://127.0.0.1:5080/` | the server's HTTP address, used to sign in, register and change password |
| `--intl_code` | `us` | the language (any of the 50 dictionary codes, e.g. `de`, `fr`, `es`) |
| `--smooth on` / `off` | the saved setting (off) | smooth motion: moving balls are drawn between engine steps. **Ctrl+M** (Cmd+M on macOS) toggles it in the game; the choice is saved in `settings.json` in the user's application-data folder (`%APPDATA%\YPool` on Windows). Env `YPOOL_SMOOTH`. |
| `YPOOL_ZOOM` | `1` | extra zoom on top of the screen's scaling |
| `--composition` / `--rendering` | Avalonia's choice | Windows only: how frames are presented (`winui`, `dcomp`, `dxgi`, `redirect`) and the renderer (`angle`, `wgl`, `software`, `vulkan`). Env `YPOOL_COMPOSITION`, `YPOOL_RENDERING`. |
| `YPOOL_FRAMESTATS=1`, `YPOOL_MOTIONTRACE=1` | off | frame-rate and motion diagnostics, written to `ypool-diagnostics.log` in the working directory (`YPOOL_DIAGLOG` to change it) |

Any original applet parameter also works as `--name value` or `YPOOL_<NAME>`.

From the lobby, pick a room, then create a table (game type, rated or not, shot clock) or join one from the table
list and take a seat.

## Playing in a browser

The browser client is the same client, compiled to WebAssembly: the same lobby, tables, physics, sounds and shot
recorder. Each window (the room, tables, private chats, the shot recorder) is a window on the page that you can
drag by its title bar. It needs the `wasm-tools` workload to build:

```sh
dotnet workload install wasm-tools
```

**Hosted by the game server.** The client is part of the server: building, running or publishing the server
builds the client too and serves it at `/play/`, so there's nothing extra to do:

```sh
dotnet run --project src/Server -- --Database:Provider Sqlite
# then open http://localhost:5080/play/

dotnet publish src/Server -c Release -o out/server   # the client is in out/server/webclient/
```

This works the same from Visual Studio or Rider: debugging the server builds the client, and the launch profile
opens the browser at `/play/`. The client is only rebuilt when its code or page changes (a few seconds otherwise),
and `-p:WebClient=false` leaves it out. The client's files go to `webclient/` next to the server
(`WebClient:Folder`; `WebClient:Path` changes the address). The server sends the precompressed copies (Brotli or
gzip), so the download is about 7 MB.

**Hosted anywhere else.** Publish the client on its own and copy its `wwwroot` folder to any static web host:

```sh
dotnet publish src/Client/Client.Browser -c Release -o out/browser
# upload out/browser/wwwroot/
```

Then edit `ypool.json` in that folder to point at the game server:

```json
{
  "server": "https://games.example.com/",
  "parameters": { "room": "beginner_lounge", "yport": "beginner_lounge", "label": "Beginner Lounge", "intl_code": "us" }
}
```

- `server` is the game server's web address: the account endpoints and `/game` are under it. Empty (the default)
  means the site the page came from, which is right when the game server hosts the client.
- `parameters` are the applet parameters, as on the desktop (`--name value`).
- The page's query string overrides both: `index.html?room=advanced_lounge&label=Advanced+Lounge&intl_code=de`, or
  `?server=http://10.0.0.5:5080/`. `zoom` (e.g. `?zoom=1.5`) scales every window.
- The host must serve `.wasm` files as `application/wasm`. Serving the `.br` or `.gz` copies with the matching
  `Content-Encoding` makes the download much smaller.
- The game server lets pages from any site sign in and connect unless `WebClient:AllowedOrigins` lists the sites
  allowed (see [Configuring the server](#configuring-the-server)).

**What's different in a browser.** Settings (smooth motion, recording shots) are kept in the browser's storage.
The shot recorder's **Export** downloads the file, and **Open** uses the browser's file picker. Sounds start after
your first click or key press, as browsers require. Closing the room, or **Exit Games**, shows a page with a button
to enter the room again.

**On a phone or tablet.** A touch screen gets screens of its own, in the original's colours, letters and buttons.
Signing in fills the screen, with a **Show password** box, and a **Copy** button for a new recovery code. The
room has three tabs (Tables, Players, Chat), with **Play Now** and **Create Table** always at the bottom; the
dialogs open as panels.

At a table, slide a finger round the cue ball to aim, pull the power bar down and let go to shoot, or drag the cue
itself. The arrows turn the cue finely, drag on the **English** ball to place the spin, or tap it for a large one. On its side, the phone
gives the table the whole height, with the chat behind a button that counts what you haven't read; upright, the
controls and the chat are under the table. The **☰** has the table's other buttons, with **Resign** and **Quit** apart
from the rest. **Back to the room** leaves the table open.

Where the browser allows it, the page goes full screen at the first tap and turns a table sideways, the phone buzzes
when it's your turn, and the screen stays on during a game (over https only). **Full screen** in the menu brings it
back, and **Leave full screen** stops it. On an iPhone, which has no buzzing and no full screen for pages, **Add to
Home Screen** opens it full screen. `?mobile=1` gives a desktop browser this layout, and `?mobile=0` turns it off.

For phones, run the server's Release build (`dotnet run -c Release --project src/Server -- --Database:Provider Sqlite`,
or publish it). Release builds of the browser client are compiled ahead of time to WebAssembly, which takes a few
minutes and makes the download about 7 MB bigger, and they run several times faster than the interpreted Debug build:
a phone needs it to keep up.

**Rendering.** Every window is drawn on the graphics card (WebGL in a browser, the platform's graphics API on the
desktop): the client records what each frame paints, the parts that changed, as drawing commands, and the
render thread plays them into the window's buffers on the graphics card. The pixels are the same as drawing in
memory, which is what happens when there's no graphics card to use (the tests, or a browser without WebGL; a touch
screen then paints at no more than twice the page's size).

At the table, with your finger:

- **Aim:** drag anywhere on the cloth. The cue turns round the cue ball as your finger goes round it, so it doesn't
  jump to your finger, and the further from the ball you drag, the finer it turns. Dragging across the cue turns it
  too. The **⟲** and **⟳** buttons in the bottom corners turn it a little at a time (faster while held), as the
  arrow keys do.
- **Shoot:** drag the cue back along its length, or drag down the power bar, and let go. Slide back to where you
  started to take the shot back.
- **Ball in hand:** drag the cue ball; it's held just off your finger, so you can see where it goes.
- **English (spin):** drag anywhere on the English ball. The mark moves half as far as your finger, from wherever it
  was, so it's easy to place and never under your finger; double-tap the ball to put it back in the middle. With a
  mouse, the mark follows the pointer, and stops at the edge of its circle rather than ignoring the drag.
- **Call a pocket:** tap, as you'd click.

A mouse keeps the original's controls everywhere, touch screen or not.

## Shot recorder

The shot recorder keeps every shot played at the tables you're at, yours and other players', so you can look at a
shot again, replay it exactly, and save it to a file. It's there to diagnose physics problems: balls that jump
("teleport"), go through each other, or end up somewhere a shot couldn't have sent them.

Open it with **Options** in a table window (the button above Help and Quit). It opens on the latest shot.

### What a recorded shot holds

- **The exact state before the strike:** every ball's position and the rules (turn, groups, called pocket, ball in
  hand, how the break varies). Restoring it and playing the shot again gives the same result, bit for bit.
- **The shot itself:** which ball, the cue's angle (degrees; 0 points right along the table, 90 down the screen),
  power, English (where the cue tip met the ball), the ball ahead, and who shot. (Files made before the break's
  extra power moved into the physics still load.)
- **What came of it:** where every ball ended and what was pocketed, both in your client's own simulation and in
  the server's result (which is authoritative), and where the two differ.

### Using the window

| Control | What it does |
|---|---|
| `\|<` `< Previous` `Next >` `>\|` | Steps through the recorded shots (oldest to newest). While you're on the newest, new shots are shown as they're played. |
| **Before** | The table just before the shot, with the cue line, the aim line, the power and the English. |
| **After** | The table when the balls stopped. |
| **Server** | The table as the server's result left it. If your own table ended differently, switching between After and Server shows the jump you saw when the result arrived (the "teleport"). |
| **Replay** / **Pause** | Plays the shot again on the window's own table, from its exact starting state. Your game isn't affected. |
| **Step** | Plays one engine step (15 ms) at a time; the step number is shown. |
| **Slow** | Replays at a quarter of the speed. |
| **Record shots** | Recording on or off (on by default; the choice is remembered). Shots already recorded are kept. |
| **Export shot...** | Saves the shown shot, with every ball's position on every engine step. |
| **Export all...** | Saves every recorded shot. |
| **Open...** | Imports the shots from an exported file (yours or someone else's) in place of the recorded ones. See [Viewing someone else's shots](#viewing-someone-elses-shots). |
| **Clear** | Forgets every recorded shot. |

The list under the buttons describes the shot: who took it, the angle, power and English, what was hit and
pocketed, whether the server agreed, and every collision, cushion and pocket, by engine step. Lines marked **!** are
worth a look:

- **`jump`**: a ball moved further in one step than any ball's speed allows.
- **Balls moved here after the server's last result**: between the previous shot's result and this shot, a ball
  moved on your table without a shot or ball in hand, so your table and the server's no longer all agree. Your next
  shots can then end with balls jumping to the server's positions.
- **The server's result differs**: your client's simulation ended differently from the server's (the balls are
  moved to the server's positions when its result arrives).

### Memory and files

A recorded shot takes about 3 to 6 KB of memory. The recorder keeps the last 1,000 shots (about 5 MB); after that
each new shot replaces the oldest. Recorded shots live only in memory: close YPool and they're gone, unless you
export them.

Exports are JSON (`ypool-shot-<n>-<date>.json` or `ypool-shots-<date>.json`), readable in any text editor. Each
shot has a readable part (time, table, game, shooter, the strike, both outcomes and their differences, what a
replay found, every event) and `stateBefore`, the exact state by name (values not listed are zero). Positions are
table pixels; the raw 16.16 fixed-point values (65,536 = 1 pixel) are kept as well. A shot is about 40 KB, or about
180 KB with every engine step's positions (**Export shot...**). Exporting replays each shot to report what it
found (about 10 ms a shot), so **Export all** with a full window takes about 10 seconds; the client keeps running
meanwhile.

To look at a file without the app, use `tools/YPool.ShotTool`:

```sh
dotnet run --project tools/YPool.ShotTool -- shots.json                                # every shot: summary and findings
dotnet run --project tools/YPool.ShotTool -- shots.json --shot 12                      # one shot, every event
dotnet run --project tools/YPool.ShotTool -- shots.json --shot 12 --csv positions.csv  # ...and positions per step
```

It replays each shot from its saved state and exits with 1 if anything looks wrong (a suspicious move, or a replay
or server disagreement).

### Viewing someone else's shots

**Open...** imports an exported file into the recorder so you can step through, replay and compare its shots
exactly as if you had recorded them.

- Importing **replaces** the shots in the recorder. If there are any, a dialog asks "Importing clears the *n*
  recorded shot(s). Clear them and import?": **Yes** goes on to pick the file, then clears the recorder and imports
  the file's shots; **No** cancels and leaves everything as it was. Export first if you want to keep your own.
- If the recorder is empty, there's nothing to lose, so it doesn't ask.
- Nothing is cleared if you cancel the file picker or the file can't be read (the details list says why).
- The window opens on the file's newest shot. Each shot keeps its original number, time, table and shooter; "you" is
  whoever recorded the file.
- If **Record shots** is on, shots you play afterwards are added after the imported ones, and the oldest are dropped
  past 1,000 as usual. Turn it off to keep the imported set unchanged while you look at it.
- The window is reached from **Options** in a table window, so you need to be at a table (any table, even
  watching) to open it.

### Issue found with it (fixed)

The recorder found a desync in the original game. When a shot ended with two balls overlapping, the server sent its
result before its engine separated them ("shift from intersect"), and every client's engine separated them at a
different moment. The shooter's table could end up tens of pixels out of step with the server's, and later shots
from that position ended with balls jumping to the server's positions (the "teleporting" balls).

Now every engine separates overlapping balls just before it reports that the balls stopped, so the server's result
includes the separation and every table agrees (docs/divergences.md, row 39). Shots recorded before the fix still
show the jump: open one whose details say "The server's result differs" and switch between **After** (where that
player's table put the balls) and **Server** (where the server's result moved them).

## Development

### Build and test

```sh
dotnet workload install wasm-tools   # once: the browser client needs it
dotnet build
dotnet test
```

The browser client isn't built by the solution itself but by the server project, which hosts it (see
[Playing in a browser](#playing-in-a-browser)).

The database tests run the same tests on each provider, each test class on its own throw-away database. A provider
whose server isn't reachable is skipped:

| Provider | Server the tests use |
|---|---|
| PostgreSQL | `YPOOL_TEST_POSTGRES` (a connection string to an existing database such as `postgres`), or `localhost:5432` with user and password `postgres` |
| SQL Server | `YPOOL_TEST_SQLSERVER` (a connection string to the server), or on Windows LocalDB (`(localdb)\MSSQLLocalDB`, installed with Visual Studio) |
| SQLite | always runs, in the temp folder |

### Code style

The build enforces the code style: braces on every block, `var`, file-scoped namespaces, explicit usings,
strings built with interpolation, one type per file, blank lines around blocks, and names made of full words.
A violation is a build error. Most are fixed automatically:

```sh
dotnet run --project tools/CodeStyle/YPool.CodeStyle -- fix     # fix what can be fixed
dotnet run --project tools/CodeStyle/YPool.CodeStyle -- check   # list what's left
```

The rules are in `.editorconfig` (the .NET ones) and `tools/CodeStyle` (the repository's own, YP0001-YP0006, as a
Roslyn analyzer). [tools/CodeStyle/README.md](tools/CodeStyle/README.md) lists every rule, the tool's commands
(including renaming safely from a reviewed list) and how to change the rules.

### Changing the database schema

Edit the entities in `src/Data`, then add the migration **for every provider** (`DatabaseProviderTests` fails if
one is missing):

```sh
dotnet tool restore
dotnet ef migrations add <Name> --project src/Data.PostgreSql --output-dir Migrations
dotnet ef migrations add <Name> --project src/Data.SqlServer --output-dir Migrations
dotnet ef migrations add <Name> --project src/Data.Sqlite --output-dir Migrations
```

Provider differences in the model (identity columns, the "now" default, collation, UTC timestamps) are in
`YPoolDbContext`, behind `Database.IsNpgsql()` / `IsSqlServer()` / `IsSqlite()`.

### Using the client core

`YPool.Client.Core` is the whole client without the UI, which makes it handy for bots and tests:

```csharp
var accounts = AccountClient.ForBase(http, new Uri("http://127.0.0.1:5080/"));
AccountResponse login = await accounts.LoginAsync(user, password);
GameClient game = await GameClient.ConnectAsync(new TcpTransportFactory(), "127.0.0.1", 11998, "beginner_lounge", login.Credentials!);
game.Room.JoinedTable += table => { /* open a table window; subscribe to its events */ };
// On a ~15 ms UI timer:
game.Poll(Environment.TickCount64);
```

- Only the transport is asynchronous. It queues what arrives, and `Poll` handles it on the caller's thread, then
  runs the timers (the physics engine's 15 ms tick, the aim relay, the shot clock). Every event fires on the
  calling (UI) thread, so no client state needs locking.
- Each table runs its own copy of the physics, as the server does. The UI animates from `BallMoved` /
  `BallsStopped`; the server's shot result is authoritative.
- The core has no threads, timers or blocking calls, is trimmable and AOT-compatible, and keeps its strings as
  embedded resources. A browser (WebAssembly) client only needs a WebSocket `ITransport`.

`tools/YPool.Bot` is a small example: `dotnet run --project tools/YPool.Bot -- <name> <password> --port 11998`,
then commands on stdin (`chat`, `create`, `sit`, `start`, `leave`, ...; see the top of its `Program.cs`).

### Tools that use the original Java code

`tools/ui-reference` and the scripts in `baselines/` run the original applet or Java code. They need the legacy Java
repo (`ygames`): set `YPOOL_LEGACY_REPO` to its folder, or put it next to this one (`..\ygames`).

- `baselines/java-harness/run-traces.sh` (or `.ps1`) regenerates the golden physics traces.
- `tools/ui-reference` screenshots the applet for the pixel comparisons (its README has the setup).

(The tools that ran the original applet against this server and recorded sessions went with the legacy protocol;
the recordings they made stay in `baselines/protocol/` and are still replayed.)

### Tests

The tests check the code against the original wherever there's a reference to check against:

- **Physics (`PhysicsMistakeTests`, `ServerPhysicsTests`):** each mistake of the original's physics that proving it
  turned up, as a small shot that shows it, and thousands of played shots whose every tick must stay as it is. What
  holds for every shot is proved instead (see [`proofs/`](proofs/README.md)).
- **The original's physics (`TraceReplayTests`, `RecordedSessionTests`):** 24 golden traces from the original (303
  shots, 54,901 ticks) must match `tests/Original` bit for bit, every tick, including hidden vector caches, plus the
  rules outcome after every shot. So must every shot of the recorded sessions.
- **Scoring (`RulesTests`):** 16,000 made-up games are played through the original's scoring and the game's own, and
  after every move the two agree but for the four agreed changes (docs/divergences.md rows 83 to 86). What a player may
  ask of a table, and when, is proved, and tested on the real server (`TableRequestTests`, `RoomTablesTests`).
- **Java's numbers and text (`NumericsBaselineTests`, `GameStateTests`, `JavaModifiedUtf8Tests`):** 4,000 fixed-point
  maths samples, float casts, serialised state and modified UTF-8, against the Java runtime.
- **Protocol (`ProtocolScenarioTests`):** seven scripted sessions of several players (the room, logins,
  moderation, tables, rated 8-ball, 9-ball and training, a game to the end) record every event the clients raise,
  with its arguments and timing, the clients' final state and the database's writes, and must come out as in
  `baselines/protocol/transcripts` (recorded again when the physics' and the rules' mistakes were fixed). The codec,
  frames and every message are tested on their own too, malformed and truncated input included (`WireCodecTests`,
  `ClientMessageTests`, `TableWireTests`, `FrameCodecTests`, `ConnectionTests`, `TlsTests`).
- **Server (`CaptureReplayTests`, `LobbyTests`, `TcpServerTests`):** a recorded two-player session against the
  original server is replayed into this one: about the room, everything it sends back must mean what the original sent,
  message by message; at the tables, the players do the same by the proved rules. Logins, bans, floods, permissions,
  ratings, and the real TCP listener.
- **Accounts and the whole server (`AccountEndpointTests`):** the HTTP endpoints, and signing in over HTTP then
  joining a room over TCP on the same server, on each database provider.
- **Database (`DatabaseTests`, `DatabaseProviderTests`):** creation and seeding, accounts and passwords, profiles,
  results, bans, preferences, exact name comparison, UTC timestamps on every provider; settings, and migrations
  that match the model.
- **Client core (`RoomClientTests`, `EndToEndTests`, `TcpEndToEndTests`, `TlsEndToEndTests`, `RandomPlayTests`):** two
  clients play against the real server, in process, over TCP and over TLS, and their physics must agree with it on every
  shot. Players who do anything at any moment, on lines of up to 3.5 seconds, must all end up seeing what the server has.
  The server must refuse the strikes no player can make (`RefusedStrikeTests`).
- **Client UI (`YPool.Client.Tests`):** every widget, dialog, lobby and table scene is compared pixel for pixel
  with screenshots of the original applet, and headless clients play against the real server: what the windows say,
  offer and ask, and what the mouse, the fingers and the keys do. Every text is there in all 50 languages, with its
  names and numbers (`TranslationTests`).
- **Physics fuzzing (`PhysicsFuzzTests`):** the fuzzer's shots and checks (each rule's check finds a break planted in
  a real shot's ticks), and a short run of it: 20,000 made-up shots, none of which hangs, goes on for ever, leaves the
  table or plays differently twice (see [Fuzzing the physics](#fuzzing-the-physics)).
- **Shot recorder (`TraceReplayTests`, `ShotReplayTests`, `ShotRecorderTests`, `ShotRecorderWindowTests`):** the
  golden traces still match bit for bit when the original's game is captured and restored into a fresh one before
  every shot and mid-shot, and replaying each shot from its captured state ends exactly as in the original.
  Recording at both players' tables, the sliding window, export and import, files of earlier versions, and the
  window itself (Options button, before/after, replay, step, export, open, clear).


### Fuzzing the physics

The physics is proved now (see [`proofs/`](proofs/README.md)), which says more than any number of shots can. The fuzzer
came first, and still checks from the outside that the game plays what was proved.

There are far too many possible shots to try them all, but the physics' bugs aren't spread evenly among them: they
live where the code takes rare turns (a ball on a cushion and another hitting it in the same tick, two balls
touching, a ball by a pocket's jaw). `tools/YPool.PhysicsFuzz` plays three kinds of shot:

- **made up**, weighted towards those turns: balls lying against the cushions, touching clusters, the pockets'
  mouths, racks anywhere, shots that only just catch a ball, very soft shots and very hard ones (up to 41 pixels a
  tick, what a boosted opening break makes), with and without spin;
- **real games' shots** (one in eight): the 116 shots in `baselines/fuzz/real-shots.txt`, taken from the recorded
  sessions and shot recorder exports, as they were or varied a little (balls moved up to 5 pixels, the aim, power and
  spin changed a little), so what it tries looks like what players do;
- **near misses varied by a hair** (one in four): the shots that came nearest each limit so far (the closest two
  balls came, the furthest a ball moved for its speed, the fastest a ball went for the strike) changed by between
  1/10,000 of a pixel and a pixel. Bugs sit at edges, and a shot near one is where to look; at most three of one
  shot's line are kept for each limit, so one can't crowd out the rest.

Every tick of every shot is checked against rules any shot must keep:

- no ball moves further in a tick than its speed could carry it (no teleports);
- no two balls on the table overlap;
- no ball on the table is past the cushions (outside a pocket's mouth);
- no ball goes much faster than the strike made anything go;
- every shot stops, and the same shot always plays the same.

```sh
dotnet run --project tools/YPool.PhysicsFuzz -c Release -- --shots 10000000 --out fuzz-failures
dotnet run --project tools/YPool.PhysicsFuzz -c Release -- --minutes 30 --seed 42   # a new seed tries new shots
dotnet run --project tools/YPool.PhysicsFuzz -c Release -- --seed 1 --first 29051 --shots 1 --steer 0   # one shot again
```

A made-up or real game's shot is made from the run's seed and its own number alone, so it can be played again by
itself. A varied near miss depends on the shots that came before it, so a failing one is saved whole: give `--out`.
A shot that breaks a rule is shrunk (balls taken off the table while it still breaks it) and saved, with `--out`,
as a shot recorder file to open in the app or `tools/YPool.ShotTool`. A shot that never finishes (the engine looping
for ever) is named and the run stops. The report says how often each of the engine's rarer paths ran (collisions,
cushions, pockets), and how close the physics came to each rule's limit.

It found, and these are fixed (docs/divergences.md rows 54 to 62): balls jumping through each other as the table
settled and when knocked into a cushion, balls passing through one another, balls flying over pockets, balls going
through pockets' jaws and through the point where a jaw meets the pocket's side, a slow sliding ball gaining speed
from nothing, a stretch of a pocket's jaw the table took to be off the table, and a table that could hang the
server. Over 8 million shots now (two seeds, a quarter of them near
misses varied) no ball jumps, overlaps, leaves the table, speeds up or keeps moving, and every shot plays the same
twice.

To add real games' shots, export them from the table window's Options > Export and remake the corpus (the recorded
sessions' shots come from `YPOOL_SESSION_SHOTS=<file.json> dotnet test tests/Client.Core.Tests --filter RecordedSessionShots`):

```sh
dotnet run --project tools/YPool.PhysicsFuzz -c Release -- corpus baselines/fuzz/real-shots.txt sessions.json baselines/shots my-exports/
```

**The spin model is intended design, not real physics, and is kept as it is.** The game's English and follow give
more speed than a real ball's spin could. A real cue ball with topspin can end up at most about 7% faster than it was
struck (a sliding solid ball settles at (5 × speed + 2 × spin) / 7). Here a hard shot with full follow or side spin
can end up about 1.4 times as fast within a few ticks: the strike puts on up to about twice as much roll as speed (a
real cue miscues past about 1.25), side spin is turned into speed along a cushion (`CushionSpinFactor`), and after a
collision roll and speed are traded evenly (`SpinTransferFactor`). The engine's sliding itself is real physics
(`SlideFrictionFactor` 0.4 is a solid ball's 2/5), so the extra speed is the strike's tuned constants: an arcade feel
the original was played with, and changing it would change how every spin shot plays. The fuzzer allows for it (a
ball may go as fast as the strike's speed, rolling speed or roll, plus its side spin). In 2 million shots, 36 end up
more than 1.5 times as fast as they were struck, the most 1.8 times (a soft shot, 0.22 to 0.40 pixels a tick).
(Before row 60's fix, a very soft spin shot could come back 8 times as fast: that was a bug, not the design.)

The rules can't see a shot that is wrong but plausible: a bounce a few degrees off, a ball that should have dropped
and didn't. For that, `tests/Common.Tests/Reference` is the model of the original's physics (`tests/Original`) again in
double precision, with exact trigonometry (`ReferenceTable`): the same steps, branches and constants, the 16.16 arithmetic and lookup tables
gone. Each tick starts both from the engine's own state, so what differs is that tick's alone, and is classified by
what caused it:

```sh
dotnet run --project tools/YPool.PhysicsFuzz -c Release -- reference 30000 5   # shots, seed
```

Over 30,000 shots (5.8 million ticks), 96.7% of ticks agree to the last bit of position and 99.9% to 0.11 pixels.
What's left is 16.16 at work on the model, not bugs in it: the trigonometry tables (0.7 degree steps) turn a cushion
bounce up to half a pixel a tick off (the most common); a 16.16 rounding tips a friction or rolling threshold the
other way; a vector under a quarter of a pixel gets its direction from too few bits, so the sliding step can treat
roll and velocity as apart when they aren't (a nearly stopped ball with heavy backspin can be sent off at 2 pixels a
tick where the model stops it); the 1/256 pixel square root puts a slow collision due at the very end of a tick at
the start of the next, and a ball dropping into a pocket a tick sooner or later. It found the pocket box of row 62.
(One more, from the arithmetic: the time two balls meet squares a 64-bit value that wraps round for a pair 460
pixels apart closing at 50 pixels a tick; both terms wrap alike, and where they don't, the pair is 9 ticks from
meeting, so the answer, not this tick, is still right.)

It runs on every core, about 28,000 shots (5.5 million ticks) a second on an 8-core desktop: each thread plays its
shots into its own preallocated columns (every ball's position, velocity and slot, one row a tick), and checks them
once a cache-sized batch is full, eight balls an instruction (SIMD), allocating nothing per tick. A clean run of N
shots means each rule is broken by fewer than about 3 in N shots of its mix (with 95% confidence).

## License

MIT. See [LICENSE](LICENSE).
