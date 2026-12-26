# Beast Cannon — Unity Scenes Wiring Guide

Open `/home/slalglel/game/projects/beast-cannon/UnityClient` in **Unity 6 LTS / 2022 LTS (URP 2D)** on Windows Unity Hub and create 3 scenes:

1. **`Boot.unity`**
   - Loads `SharedData/robots.json`, `SharedData/animations.json`, and `Assets/_Game/Art/atlas/rig_manifest.json`.
   - Initializes `AudioCueBridge` and persistent `WebSocketClient`, then transitions to `Lobby`.
2. **`Lobby.unity`**
   - Attaches `LanRoomBrowser` (UDP broadcast port `47777` + QR URI parser `beastcannon://join?host=...&port=...&room=...`).
   - Supports 2–8 player slots (FFA, 2/3/4 teams, asymmetric) + AI difficulty selector.
3. **`Battle.unity`**
   - **World**: `TerrainChunkRenderer` (256×256 dirty-rect chunks), `WaterSurfaceView` (1D height-field waves + electric conduction), `SmartCameraController` (follow + pinch zoom + tremor shake), pooled `RobotRigView` prefabs (`AnimalGaitController` + `AnimalRoarEmoteController` + `BleedBadgeView`), `WolfPupView`, `RollingBoulderView`, `TreeObjectView`, `BushObjectView`.
   - **HUD Canvas** (respects `SafeArea`, 16:9–20:9 landscape):
     - Top: `TopTurnBarView` (8-player round-robin queue, `15s` timer, wind gauge, weather forecast).
     - Bottom-Left: `GearDPadController` (brass gear wheel, aim acceleration, species context center button).
     - Bottom-Center Top: `ArcPowerGaugeView` (orange primary needle + green previous-shot marker).
     - Bottom-Center Low: `ActionSlotBarView` (6 metallic slots).
     - Bottom-Right: `DualChamberOrbView` (vertical brass divider splitting Left **HP** liquid wave & Right **FUEL** liquid wave; **bloodless** amber/brass `BleedAlert` pulsing rim & icon — ZERO red blood!).
