# Member C drone level

Open **Tools > OVERGROWTH > Open Three Drone Level** to use the copied environment at `Assets/_Project/Scenes/MemberC_DroneIntegration.unity`.

## Three floor assignments

| Drone | Patrol area | Height above sampled floor |
| --- | --- | --- |
| 1 | Entrance tunnels and ground-floor atrium | Up to 3.5 m, about 2.6 m under 3 m ceilings |
| 2 | Upstairs lab hallway and rooms | Up to 3.5 m, about 2.6 m under 3 m ceilings |
| 3 | Basement corridors, kennel and reactor | Up to 3.5 m, about 2.6 m under 3 m ceilings |

Each drone has its own NavGrid, ThreatMap and patrol route. Floor sampling starts close to the assigned floor elevation so an overhead catwalk cannot replace the ground beneath a drone. The player activates the patrols at the airlock. Each drone spots and shadows the player within its own floor, checks the last seen position briefly after losing sight, then resumes patrol. Other floors continue their patrols.

The configured flight speed is 6.5 m/s against the player's 5 m/s walking speed. Observation distance is 3 m for these narrow corridors. The movement adapter consumes its full movement budget across short grid segments, checks physical clearance with a flat box matching the aircraft, and applies ceiling-aware hover height once. Static ceiling samples are cached per grid cell. Navigation rebuilds invalidate those samples. The visibility map samples the same flight heights. Drones descend before entering a lower opening and climb once clear of it. The existing drone animation controller drives a visual child.

Move individual start markers under `MemberC_ThreeDroneEncounter/Drone_Start_Markers` and the matching `PatrolRoute_1`, `_2` or `_3` points with Play stopped. Keep them on clear cells in that drone's floor map. The encounter group and floor navigation centres are authored in world coordinates.

## Verification

**Tools > OVERGROWTH > Verify Drone Following** (Ctrl+Shift+F10) walks the actual player's Rigidbody through the short entrance tunnel bend, along the upper lab hallway, and around the basement corridor bend. The check places the player at the start of each floor, then uses walking velocity within that floor. It checks actual travel, alerts, proximity, and exactly one local tracking drone at each endpoint. It does not verify traversal between floors.

The latest Unity test passed all three walks, checked eye-height and physical ceiling clearance, and verified the entrance drone climbed above 3.2 m in the atrium. Results are written to `Temp/IntegrationChecks/play-result.txt` and `drone-positions.txt`. The existing decision checks passed 98 assertions and the A* checks passed 248 route comparisons.

**Play Drone Tracking** (Ctrl+Shift+F9) starts normal player controls at the airlock and leaves Play running. Click Game and use WASD. Stop Play to return to saved placements.

## Integration boundaries

These drones patrol separate floors. They do not change storeys through ramps. The shared guard sound connection remains pending. Alerts are exposed through `DroneEncounter.AlertEmitted`. Robot dog AI belongs to Member A. Model placements are still editable.

All integration work is local on `agent/drone-integration`. The shared Greybox remains the source environment. Existing unrelated local edits and the saved stash require their own review before any future commit.
