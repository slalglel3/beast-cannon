# BeastCannon.Server

Authoritative PC local room server for **Beast Cannon**, built on **.NET 8** sharing 100% of simulation logic with `BeastCannon.Core`.

## Features
- **Lightweight HTTP + RFC 6455 WebSocket host** (`TcpListener` + `System.Net.WebSockets.WebSocket.CreateFromStream`) — zero ASP.NET Core bloat, zero Windows URL ACL requirements, clean SIGINT/SIGTERM shutdown.
- **Endpoints**:
  - `GET /health` — JSON health check (uptime, active rooms, connected clients, memory MB)
  - `GET /rooms` — JSON summary of open/active rooms
  - `GET /ws` — WebSocket gameplay & lobby endpoint
- **Room Management**: create, join, leave, ready toggle, start match, 2–8 players (FFA, 2/3/4 teams, asymmetric), AI slot fill with `TacticalAI` difficulty (`Easy`, `Normal`, `Tactical`, `Master`).
- **Authoritative Turn Loop**: 15s fixed turn timer, round-robin team interleaving, wind & weather cycle broadcasts, command validation against `BeastCannon.Core`, live event broadcasts (`RoarEvent`, `GaitStepEvent`, `GroundTremorEvent`, `ExplosionEvent`, damage, status, weather).
- **Ultra-Lightweight Terrain Sync**: sends initial `mapSeed` + cumulative `ExplosionEvent[]` log only (never bitmaps).
- **Deterministic Reconnect**: reconnect token restores `mapSeed` + full cumulative `ExplosionEvent[]` + current entity snapshot.
- **Tactical Pings & Mini Emotes**: relayed across room clients during waiting turns.
- **UDP LAN Discovery** (default port `47777`): answers `BEAST_CANNON_DISCOVER` probes and broadcasts periodic `BEAST_CANNON_ROOM` JSON beacons.
- **Startup QR Code**: zero-dependency Unicode half-block QR renderer displaying the LAN `ws://<ip>:<port>/ws` URL.

## Build & Run

```bash
export DOTNET_ROOT="$HOME/.dotnet"
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1   # required if libicu is not installed

cd /home/slalglel/game/projects/beast-cannon
dotnet build src/BeastCannon.Server/BeastCannon.Server.csproj
dotnet run --project src/BeastCannon.Server/BeastCannon.Server.csproj -- --port 8088 --udp-port 47777
```

## CLI Options
- `--port, -p <port>` — WebSocket/HTTP listen port (default: `8088`)
- `--udp-port <port>` — UDP LAN discovery port (default: `47777`)
- `--bind <ip>` — Bind address (default: `0.0.0.0`)
- `--data-dir <path>` — Path to `SharedData` directory
- `--name <name>` — Server display name for LAN discovery
- `--max-rooms <n>` — Maximum concurrent rooms (default: `16`)
- `--turn-seconds <sec>` — Turn timer seconds (default: `15`)
- `--headless` — Suppress console banner and QR code
- `--no-qr` — Disable startup QR rendering
- `--no-discovery` — Disable UDP LAN discovery
- `--selftest` / `--smoke` — Run built-in smoke verification and exit
