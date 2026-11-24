# Member C: drone sandbox

Open `Sandbox_MemberC.unity` from this folder, or use Unity's **Tools > OVERGROWTH > Open Member C Sandbox** menu. The menu creates the scene only if it does not exist; it preserves later sandbox edits. It also adds or rebuilds NavGrid in this sandbox and shows it from above. Stop Play mode before using the menu.

## What is in the scene

- A 20 m by 20 m floor. Its top is at Y = 0.
- A tall wall, a low crate and a tall pillar for future navigation and visibility checks.
- The imported SecurityDrone at (0, 3.5, 0), with uniform scale 0.5 (about 1.35 m across).
- An orange capsule, 1.8 m tall, as a human-size reference. It is a static target, not a playable character.
- Four empty patrol markers at Y = 3.5, ready for later tests.
- A camera and a directional light, so Play mode shows the test area.

## First check

1. Select SecurityDrone in the Hierarchy and press F with the pointer over the Scene view to focus it.
2. Inspect its size, facing direction and materials against the capsule and floor.
3. Press Play to see the area through the fixed camera. The drone is static at this stage.
4. Stop Play before making edits you want to keep. Save with Ctrl+S.

## Later stages

NavGrid, A*, ThreatMap, drone watch-point decisions and sandbox alert events are implemented. Member D's shared movement system will execute the resulting paths. Movement and the guards' shared SoundBus are not connected yet. See `Docs/DroneIntegration.md` at the project root for the handoff.

## NavGrid check

1. Stop Play and use **Tools > OVERGROWTH > Open Member C Sandbox** after Unity finishes compiling. The tool saves and reopens this scene before adding the grid.
2. Look for NavGrid in the Hierarchy and green/red squares in the Scene view. Green is clear floor; red is blocked or has no ground. The 20 x 20 map uses 1 m cells.
3. Move an obstacle in Edit mode, select NavGrid, then click **Rebuild Grid** in its Inspector. The occupancy should change. Moving objects does not automatically rebuild the grid.
4. The floor uses the existing Ground layer. Obstacles are colliders under Environment; the orange capsule is deliberately excluded as a moving-player stand-in.

The map represents ground routes for the shared movement system, including robot dogs. ToWorld returns a cell centre at floor height; Member D adds the drone hover offset. ToCell does not clamp positions outside the map, and Walkable returns false outside the map. The map is world-aligned: keep its object rotation at zero and scale at one. The current clearance is a ground-map test volume; check the agent's dimensions and flight clearance during movement integration.

## A* route preview

Use **Tools > OVERGROWTH > Show A-Star Path** with Play stopped. This opens the sandbox, adds AStar_PathDemo if needed, computes a route and saves the scene. Cyan is the start, orange is the destination, and the yellow line joins cell centres along the route around the wall. These are Scene-view gizmos, not a rendered Game-view line.

Select AStar_PathDemo to see route cost and explored-cell count in the Inspector. Its Start_Cyan and Goal_Orange children can be moved; routes update when the endpoints move. After moving obstacles, use **Rebuild Grid and Find Path**. An invalid/blocked endpoint or an unreachable destination clears the old line and shows a status message. Reopening the sandbox preserves existing endpoints and obstacle edits.

The pathfinder searches eight neighbours, uses octile distance, and prohibits diagonal corner cutting. Straight steps cost one cell length; diagonals cost sqrt(2) cell lengths. With ThreatMap enabled, each step is multiplied by 1 + 8 * Threat(destinationCell). It returns ground-level grid cells; use NavGrid.ToWorld to obtain world waypoints for the movement system. The visible preview does not fly the drone.

Repeatable algorithm checks are in `Tests/Navigation/Run-AStarChecks.ps1` at the project root. They test the actual C# algorithm against Dijkstra on 248 weighted/unweighted route cases, plus invalid-cost and blocked/out-of-map endpoint cases. Their build output stays under the ignored Temp folder.

## ThreatMap

Use **Tools > OVERGROWTH > Show Threat Map** with Play stopped. The orange reference capsule stands in for the player: its forward direction is the centre of the orange view-cone outline. Rotate it to change the threat direction. In Play mode the map refreshes every 0.5 seconds; Edit mode updates when the scene changes. Moving static obstacles still requires rebuilding NavGrid.

- Orange cell fill: visible and within the player's 90-degree view cone (threat = 1).
- Blue fill: visible but outside the view cone (threat = 0).
- No fill: occluded, outside the 30 m range or not walkable.
- Yellow line: selected route using exposure costs; grey line: shortest route without exposure costs.

Visibility rays go from the capsule's eye position to each ground cell plus 3.5 m drone height. Only Environment colliders occlude the sandbox rays. Blocked cells are excluded. Select AStar_PathDemo and toggle Avoid Threat off to compare the unweighted route, or change Threat Weight. Threat is a cost, not an impassable wall, so the route may still cross some exposed cells when that is the lowest total cost.

**Tools > OVERGROWTH > Check Threat Map** runs temporary Unity physics checks for front/behind classification, wall occlusion, blocked/out-of-bounds cells, rotation, a moved wall and range. It does not move saved sandbox objects.

During integration, assign the actual player's facing/eye transform as Observer (use Eye Offset = 0 when it is already a camera/eye transform), and configure the level's obstacle layers/root. The static capsule is not yet a playable character.

## Drone decisions and alerts

Use **Tools > OVERGROWTH > Show Drone Decisions**, then Play. A panel shows the decision and alert count. When the drone sees the orange reference capsule, it selects an observation point and emits a sandbox alert/beep no more than once every 3 seconds. Switch to Scene view to see its proposed route and watch point in magenta. The fixed cyan/orange A* comparison is hidden in this mode; use Show A-Star Path to show it again.

The drone remains stationary until Member D's movement code is connected. The alert event is ready for the shared sound system; guards do not react yet because those systems are absent from this checkout.

Select SecurityDrone to inspect its Driver. Force Lost Sight and Health are test controls in Play mode. Below 30% health it requests retreat; with no sight it follows its cached plan for up to 5 seconds then requests patrol. These are decisions, not physical movement yet. The sandbox uses 6 m watch distance; the brain's main-level default is 12 m.

Use this personal scene for experiments. Coordinate changes to the shared level with the World Builder.
