# Robot Dogs: design notes

Agent: Robot Dogs (SE3062). Topic: local search (hill climbing on a fading scent trail).

Files: `ScentGrid.cs` (plain C# field), `ScentMap.cs` (Unity wrapper and heat-map), `DogBrain.cs` (plain C# decisions), `DogBody.cs` (senses, NavMeshAgent, animator, bite, bark), `Editor/DogBrainChecks.cs` (checks).

## Decisions

**Why a grid for the scent map.** Scent is a value per place, and hill climbing needs "which neighbour is stronger", which a grid gives in constant time. A 1 m cell matches the NavMesh width of the corridors. Only cells that sample onto the NavMesh are walkable, so scent never lands inside walls. A graph over waypoints would be coarser and make "neighbour" ambiguous.

**Scent decay.** Exponential with a half-life of 8 s, so strength halves every 8 s and is cut to zero below 0.01. Old trail fades, which gives the gradient its direction: fresher cells are stronger, so climbing leads toward where the player is now. Deposits take the maximum, not a sum, so standing still does not build a hill that would trap the dog.

**Laying scent.** The player writes 1.0 into their cell and 0.5 into the four neighbours every 0.25 s, so a diagonal or fast crossing leaves no gaps. Only when the player is on the dogs' floor (within 2.5 m of its height).

**Neighbourhood size and expansion.** The dog first checks the 8 neighbours (radius 1). If none is stronger than its own cell it widens one ring at a time up to radius 4, taking the strongest cell inside the ring. This jumps small gaps in the trail. Ties go to the nearer cell.

**Local-maximum escape and random restart.** If no cell within radius 4 is stronger, the dog is at a local maximum: it sniffs for 1.5 s (a short pause lets the trail refresh if the player is near), then does a random restart to a random walkable cell within 12 m and resumes climbing. Restarts are biased: 70% of the time they land within 8 m of the player's last known position (if seen in the last 30 s), otherwise of where the trail ended, so a lost dog searches where the player probably went. The other 30% are uniformly random, which keeps the restart a true random restart. Restarts are counted. If the dog has been lost for 6 s it also barks once, published as an Alert sound on the SoundBus, so guards can react.

**How water breaks the trail.** Flooded-tagged colliders wipe every cell under them to zero, hold them at zero for 4 s after the water is last seen, and reject deposits. Crossing water leaves a hole in the trail. The dog sees this as a local maximum at the water edge, widens its radius to try to jump the hole, and falls back to sniff and random restart if the far bank is out of range.

**Close-range sense.** Inside 3 m (and within 2.2 m vertically) the dog notices the player from any direction, still needing a clear line, so it cannot be ignored when the player is right behind it. Beyond 3 m it needs the 160 degree sight cone.

**Committing to a jump (a bug the simulation found).** A widening jump targets a cell on the far side of a gap. Without commitment, the first step landed on wiped scent, the plain climb then saw stronger scent behind the dog and walked back, and the dog dithered at the water edge (89 widenings, 55 s to cross 3 cells). Now a widening sets a jump target and the dog keeps going to it until it arrives or a timer (1 s plus 1 s per cell of radius) runs out. The simulation now crosses in 15.5 s with 1 widening, and a regression check fails if the dog dithers again. Good viva story: the counters exposed the bug, and a commitment (as in the usual local-search literature on plateaus) fixed it.

**Why hill climbing and not A\*.** A\* needs a known goal and a map of costs. The dog does not know where the player is, only the trail the player left. Hill climbing needs only local information (the neighbours' scent), is cheap per think tick, and its failure modes (local maxima, plateaus) are real and give the expanding neighbourhood and random restart something to fix. Seeing the player switches to a direct chase through the NavMesh.

## How it is split

Brain is plain C#: no scene lookups. It gets a percept (the shared `Percept`) plus the scent grid and two cell/world converters, and returns an `AgentAction`. Body thinks about 4 times a second, builds the percept, executes the action with the NavMeshAgent, sets `isWalking` and `isSniffing`, and bites within 1.6 m (6 damage every 1.3 s per dog, 100 health).

## Checks

`Tools/Dogs - Run Brain Checks` verifies decay, no-stacking deposits, flooded cells, climbing, widening across a gap, sniff then restart, bark once, and chase on sight.

**Following the trail between floors.** The grid is still one 2D field (hill climbing needs only "which neighbour is stronger"), but each cell now remembers the height of the floor it sits on. A cell is walkable if the NavMesh has a surface at any of five sample heights (the dogs' floor, ground floor, labs, and two steps between them so ramps are covered). The player lays scent on any of these floors, and `ToWorld` returns the cell's own height so the NavMeshAgent is sent to the right storey. Tested by walking the player up the real ramp to the labs while the dogs were blind (nose only): both dogs followed the trail to within a metre of the end.

**Unreachable neighbours.** On a grid, a stronger cell on the far side of a wall is still a neighbour. After each target the body checks the NavMeshAgent's path: if the path is incomplete or runs more than 3x the straight line plus 3 m, it tells the brain, which skips that cell for 6 s (`RejectTarget`). Local search on a grid needs this check, because the grid knows nothing about walls.

**Body details that mattered.** The prefab's dynamic Rigidbody (gravity on) fought the NavMeshAgent, with its downward velocity reaching 49 m/s while the agent held the dog in place, so dogs stalled. It is now kinematic. Auto-braking is off, because the brain hands over a new nearby target every 0.25 s and braking before each hop made the dog crawl at about 1 m/s.

## Known limits

- Water wider than the search radius (Water_1 is 4 m deep, wider than the 3-cell reach) really does break the trail. Dogs recover by sniffing, then a restart biased toward the last known spot, and are slow to cross.
- Dogs sleep until the player is within 0.5 m of the kennel floor height (halfway down the ramp), tuned by `wakeHeightAbove`.
- Percept is not fully used: only position, sight and player data matter to the dog.
- Water wipe is a horizontal bounds test per cell, so tilted water volumes are approximated.
