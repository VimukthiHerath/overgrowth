# Member C drone handoff

## Implemented

`DroneBrain` implements the handbook's `IAgentBrain.Decide(in Percept)` contract. It is plain C# with no scene lookups, component access, animation, physics or time API calls. Its inputs are the percept, patrol positions, grid view, grid dimensions/cell size, settings and a shared `WatchPointClaims` object.

The types in `Assets/_Project/Scripts/Core/Contracts.cs` and `IGridView.cs` follow the uploaded handbook. They were absent in this checkout. Keep one agreed copy when integrating other members' branches; do not create duplicate definitions or silently change the data contract.

- Patrol: cycles reachable route points and computes ground routes with A*.
- Spotting: sends Broadcast on first sight, then no more than once every 3 seconds while sight remains clear.
- Shadow: samples 16 preferred watch points plus alternative distances for tight corridors, scored by angle behind the player (0.5), visibility (0.3) and proximity (0.2). It tries candidates in score order until a reachable route is found.
- Coordination: observation destinations reserve a 2.4 m radius against other drones' destinations. A drone waits and retries when every reachable sample is reserved. Claims release on patrol, retreat, disabling or disposal.
- Routing: uses A* with step length * (1 + 8 * Threat). Tracking first searches routes that retain line of sight, then allows an occluded fallback when a clear route is unavailable. Refreshes at 1 s intervals. Moving over 3 m, newly facing the drone, or an invalidated route triggers an immediate replan. Holding the same aim keeps replanning bounded.
- Lost sight: plans toward the last observed player position for up to 5 seconds without accessing live player position, facing or threat data, then returns to patrol. An already invalid route returns to patrol sooner.
- Damage: below 30% health, retreats to the first patrol point. Zero health produces a disabled idle. Unreachable targets produce a clear idle result with an empty path.

The main-level watch-distance default is 12 m. The small 20 m sandbox uses 6 m so there is room for points behind the reference player.

## Sandbox demonstration

Use **Tools > OVERGROWTH > Show Drone Decisions**, then Play. SecurityDrone gets `DroneSandboxDriver`, which thinks every 0.25 s. A debug panel shows the decision, visibility, health, alert count and waypoint count. The proposed flight path/target is drawn in magenta in Scene view. Stop Play before saving or using setup commands.

The orange capsule is the player stand-in. The sandbox senses clear line-of-sight within 20 m, using the same environment occlusion checks as ThreatMap. This spotter test has omnidirectional sensing; the player's view cone separately determines threat.

For an edge-case demo in Play mode, select SecurityDrone and use its Driver Inspector: Force Lost Sight tests the loss timer; Health below 0.3 requests retreat; Health = 0 disables decisions. Stop Play to discard test-only Inspector changes.

`DroneSandboxDriver` does **not** move the drone. It presents the resulting actions and emits `AlertEmitted(SoundEvent)` plus a generated beep. No guard AI or SoundBus exists in this checkout, so sandbox alerts do not yet cause guards to investigate.

## Member D / shared-system integration

1. Use `new DroneGridView(navGrid, threatMap)` as the brain's `IGridView` and pass patrol positions as plain data. The eventual installer assigns the constructed `DroneBrain` to `AgentBody.Brain`.
2. Supply a truthful Percept, including SelfHealth01, current self position, CanSeePlayer and TimeNow. Live PlayerPosition/PlayerForward are only valid when CanSeePlayer is true.
3. Let AgentBody pass the returned AgentAction to AgentMotor. Path and Target are **ground positions**. Add the drone hover offset once in the body/motor, not again in the brain.
4. On `Broadcast`, the shared body/motor emits SoundBus at the visible player's position with Loudness 1, SoundKind.Alert, Team.Security. The sandbox `AlertEmitted` event carries the same data for testing; do not emit through both routes or alerts will duplicate.
5. Guards should hear security-team Alert events; filtering allied **gunshots** must not filter drone alerts.
6. Share one WatchPointClaims per active drone group. Dispose the brain when its body is removed. The sandbox driver resets its claims between Play sessions, including when domain reload is disabled.
7. Replace/disable DroneSandboxDriver when the real AgentBody/PerceptionSensor/AgentMotor is attached so the brain is not ticked twice. Use the final player's eye transform in ThreatMap, with the correct eye offset.

### Model rotor transforms

The updated SecurityDrone FBX retains its existing asset GUID and has four independent `Rotor_LF`, `Rotor_LB`, `Rotor_RF`, and `Rotor_RB` pivots, each with one propeller child. Static arms/motor housings stay in the four material-group body meshes. There are eight meshes total and 1,336 triangles after removing collapsed bevel faces from the propeller export meshes. The export now uses the correct source world positions, fixing offsets from the previous combined version. The sandbox's scale 0.5 still gives a width of about 1.35 m.

The verified spin axis is each imported pivot's **local Z** (not local Y); FBX axis conversion makes that axis vertical relative to the drone. A motor can rotate a pivot with `pivot.Rotate(0, 0, degrees, Space.Self)`. Alternate the sign for diagonal pairs LF/RB and RF/LB. Whole-body banking/hover still applies to the drone root.

Run **Tools > OVERGROWTH > Check Drone Rotors** to verify the updated import and read each pivot's local spin axis in `Temp/DroneRotorFix/unity-check.json`. The check rotates one propeller at a time in an isolated preview scene and confirms that the other rotors/body stay still. It also checks that the saved sandbox's model/driver references and scale are intact. All of these checks passed after reimport. Attach rotor animation through the shared movement system; no production motor or automatic spinning script is added by the model update.

Before main-level integration, check drone radius/flight clearance, dynamic doors and the level's Ground/obstacle settings. The current NavGrid is a conservative ground map, not full 3D flight navigation.

## Validation

`Tests/Navigation/Run-DroneChecks.ps1` checks patrol, choosing a point behind the player, separate two-drone claims, alert cooldown, no live data after loss, return to patrol, low-health retreat, zero-health disabling, missing patrols, blocked paths, throttled no-route retries and fallback when no watch sample is visible.

The Unity Play-mode check confirmed first and repeated alerts with intervals of at least 3 s. A* and ThreatMap also have separate route and Unity-physics checks.
