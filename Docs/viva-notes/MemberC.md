# Member C: current implementation

## NavGrid

The sandbox floor is divided into 20 x 20 one-metre cells. Each cell samples ground and checks an obstacle-clearance volume. Missing ground or an obstacle makes the cell blocked. The orange reference capsule is excluded by restricting obstacle detection to Environment. Rebuild after moving level obstacles.

## Basic A*

Files: `Assets/_Project/Scripts/Shared/AStarPathfinder.cs`, `NavGrid.cs` and `GridPathPreview.cs`.

"NavGrid describes where an agent can travel. A* selects the route with the smallest travel cost."

- g is the travel cost already paid; h estimates the distance still to travel; f = g + h.
- Straight steps cost 1 metre and diagonal steps cost sqrt(2) metres on this grid.
- The heuristic is octile distance: max(dx,dz) + (sqrt(2)-1) * min(dx,dz), multiplied by cell size.
- Octile distance is exact in an empty eight-direction grid. Obstacles can only lengthen the route, so this heuristic never overestimates the cheapest route.
- Diagonal movement requires both adjacent straight cells to be clear, preventing corner cutting.
- A binary min-heap selects the next candidate with the lowest f, breaking ties with h.
- Invalid starts/goals and unreachable destinations return distinct statuses and an empty path.
- The algorithm is a plain C# class; NavGrid supplies walkability. It does not read the scene or move objects.

Demonstration: open Sandbox_MemberC, select AStar_PathDemo, and show the yellow detour around the wall. Its endpoints are cyan and orange.

Validation: 248 weighted/unweighted route cases matched an independent Dijkstra implementation, including deterministic random maps, safe detours, unreachable goals, corner blocking and different cell sizes. Separate checks cover invalid costs, blocked and out-of-bounds endpoints.

## ThreatMap and custom cost

"My drone can use a longer route to avoid the places the player is looking at."

- Every 0.5 seconds in Play mode, raycast from the player's eyes to walkable cells at drone height (3.5 m), within 30 m.
- Visible = clear line to that cell. Threat = visible AND inside the player's 90-degree view cone.
- A step costs geometric step length * (1 + 8 * Threat). An exposed straight one-metre step costs 9; a safe one costs 1.
- Weight 8 means paying up to eight additional safe metres can be worthwhile to avoid one exposed metre, depending on the complete route cost.
- The octile heuristic is still admissible because every multiplier is at least one. The algorithm rejects smaller, infinite or NaN multipliers.
- Threatened cells remain traversable: sometimes the cheapest route still includes exposure. Walls and unavailable floor remain blocked.
- ThreatMap only samples the world; it does not decide watch points, broadcast alerts or move the drone.

Demo: the yellow route uses threat costs, while grey shows the baseline. Turn the orange reference capsule to change which cells are threatened. Orange fill is visible/in-cone, blue fill is visible/out-of-cone, and hidden/out-of-range cells are unfilled. Samples are at flight height even though the overlay is on the floor.

Unity physics checks passed for front/behind cells, wall occlusion, blocked and out-of-bounds cells, turning, moving an occluder and leaving range.

## Drone decisions and alerts

"My drone is a spotter: it selects a position behind the player and sends location alerts instead of attacking."

The plain C# DroneBrain receives a Percept and returns an AgentAction. It scores 16 preferred candidate watch points, with alternative distances for corridors, using 0.5 * behind-angle/180 + 0.3 * visibility + 0.2 * proximity. Destinations within 2.4 m of another drone's claim are reserved. Alternative observation distances provide goals in narrow corridors. It tries reachable points in score order and sends the selected threat-weighted ground path to the motor.

It requests a new tracking plan once per second (or immediately if a route becomes invalid). Alerts are at least 3 seconds apart and only happen on clear sight. After losing sight, it investigates the last observed position for up to 5 seconds, without reading the live player position/facing or current ThreatMap; then it returns to patrol. Below 30% health it retreats. At zero health it disables decisions.

The sandbox's 6 m observation ring fits its 20 m floor. The main-level default remains 12 m. This is a playtest tuning choice, separate from the algorithm.

Validation: 98 drone decision assertions passed, including alert timing, lost-sight information isolation, separate two-drone claims, patrol and health/no-route cases. The actual Unity Play-mode test emitted repeated sandbox alerts at least 3 seconds apart.

## Integration still needed

Connect the existing decisions to Member D's shared body/motor and the shared SoundBus so the model moves and guards react. DroneSandboxDriver currently shows decisions, draws a magenta proposed path and emits an event/beep. It does not implement the team's production motor. Check clearance and add hover height exactly once.

## Second Blender model: robot dog

`Blender/RobotDog.blend` is the editable military utility dog. Cubes form the body, battery cover, angular legs and feet; low-sided cylinders form the motors and camera. Small bevels soften the edges. The model has 1,276 triangles, four materials and UVs on all 29 meshes.

At Unity scale 1 it is 0.705 m wide, 1.262 m long and 0.86 m tall. The feet meet the ground and the prefab faces +Z. Twelve named leg pivots and a head pivot keep parts ready for later rigid-part animation; there is no walk cycle or armature yet.

The source, FBX, Unity URP materials, reusable prefab and human-scale preview scene are saved. **Tools > OVERGROWTH > Show Robot Dog** opens the preview and checks imported dimensions, UVs, pivots and facing. These checks passed and the model was visually inspected beside a static 1.8 m capsule.

"I used a ground-level origin and metre scale so the model imports at a predictable size. Named hip and knee pivots allow the movement owner to articulate each leg without changing the geometry. UVs allow textures later; this first version uses plain military colors."

Member C has now created both model prototypes: security drone and robot dog. The robot dog's AI belongs to Member A; shared movement and animation integration belongs to Member D. Review the models with the team before final integration.

## Drone model: separate moving rotors

The drone export now keeps four centered `Rotor_LF/LB/RF/RB` pivots, each controlling one propeller mesh. Only the stationary body parts are combined by material. There are eight exported meshes, four materials and 1,336 triangles after removing collapsed propeller-bevel faces. The geometry matches the editable source's world positions, correcting offsets in the old combined export.

"I can group stationary geometry to reduce object count, but moving parts need independent transforms or a rig. Each propeller now spins around its own center without turning the arms or other blades. The imported pivots use local Z after FBX axis conversion; the whole drone can still move and hover through its root."

Blender and Unity checks passed for independent rotation. Unity also confirmed UVs, dimensions, centered pivots and the saved sandbox's model/driver references. No rotor animation clip or production motor is attached yet; the transforms are ready for Member D's animation work.

## Two extra graphics models

`Blender/MilitaryProps.blend` contains two separate scenes: a military equipment crate and a wall-mounted security camera. Both use simple olive armor and dark metal parts that match the agents.

The crate is built from a bottom and four walls, giving it a real hollow interior. It has handles, corner guards, feet, ribs, latches and a separate lid under `Lid_Hinge`. The lid opens around local X (approximately -100 degrees). Its full size including handles is 1.268 m wide, 0.753 m deep and 0.645 m tall. There are 1,528 triangles.

The security camera has a bracket, mounting bolts, yoke, hood and lens. `Camera_Pan` rotates around local Z; `Camera_Tilt` rotates around local X. Its mounting bracket stays fixed. It is 0.261 m wide, 0.605 m deep and 0.3835 m tall, with 1,024 triangles. Its origin is at the wall plate so it can be placed at a mounting height.

All mesh parts have UVs. Blender checks confirmed that each pivot moves only its intended parts. Blender renders were visually inspected, including the open crate interior. Both FBX files and rendered previews are saved. The Unity import/preview command is `Tools > OVERGROWTH > Show Military Props`; its script compiled against the installed Unity assemblies. Its first background import attempt stopped at a Unity license error, so final Unity import verification is pending.

"The crate's lid and the camera's moving head need their own pivots. I preserve those objects in the FBX hierarchy so another developer can animate them. I use different origins for a floor prop and a wall prop to make placement predictable."
