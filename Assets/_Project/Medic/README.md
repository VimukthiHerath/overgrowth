# Medic agent - Intelligent Systems

Branch: `agent/medic`, based on `dev`. The medic is a friendly utility-based agent, independent of the GV physics work.

## Run the demonstration

Open `Assets/_Project/Medic/Scenes/MedicDemo.unity` in Unity 6000.6.4f1 and press Play.
The medic approaches the injured blue ally and restores 25 HP per treatment with a 3-second cooldown.
Use the on-screen buttons to damage the ally, move it, introduce a red threat, or injure the medic.
The display exposes action scores, danger, navigation status and treatment count for the viva.
Restart Play mode to reset the demonstration, including deaths.

If assets are missing, select **Tools > Medic > Create demo assets**. This preserves an existing prefab and demo scene.
The demo builds its own small NavMesh at runtime; it does not depend on the main world's bake.

## Escort the player in Greybox

Open **Assets/_Project/Scenes/Greybox.unity** and press Play. The medic starts near PlayerSpawn and heals the same Health component that drives the player's HUD. Select Player and use **Health > Apply 25 Damage (Play Mode)** to try it.

- The medic tries to stay 2-4 m away using the baked NavMesh and checks its steps against solid colliders. If a closed door is the route to the player's side, it walks to the doorway, opens it, and waits for the physical panel to clear before crossing.
- Below 75% health, the medic equips the medical applicator and visibly treats the player for up to 25 HP per dose, stopping at 75%. Treatment requires clear sight and a 3-second cooldown.
- With 3 or more live drones within 12 m and player health at 35% or below, the medic can equip its pistol and fire at a visible drone. It can then switch to its applicator to heal the player. It stays with the player rather than pursuing drones.
- A medic hit deals at most 5 HP or 5% of the drone's maximum HP, whichever is lower. Medic damage is capped at 25% total per drone and cannot reduce the drone below half health.

### Test the drone rule

Greybox has no active drone encounter on this branch. Open **Assets/_Project/Medic/Scenes/MedicDemo.unity** and click **Try player support with three drones**. The demo brings the ally down to 20 HP and adds three drone targets. Watch the treatment and support-shot counters. The targets in this demo have health and a model.

The existing drone decision code and sandbox driver are present here. The three-drone encounter lives on **agent/drone-integration**. When integrating that encounter, add MedicDroneTarget and the shared combat Health to each active drone root, and have the pilot read that same health value. The SecurityDrone prefab under Assets/_Project/Prefabs already has these components. The encounter's custom bodies are assembled separately.

For another scene, select the player root with combat Health and use **Tools Ã¢â€ â€™ Medic Ã¢â€ â€™ Add companion for selected player**. The scene needs a baked NavMesh. The Medic prefab uses the existing MedicLabAssistant model and keeps its capsule collider for gameplay.

## Legacy triage demo decision model

`MedicUtility` is a pure scoring model. `MedicAgent` senses the scene, chooses a scored action, then executes it through NavMeshAgent.
Scores are reconsidered every 0.25 seconds rather than every rendered frame.

For each living, active ally within 25 metres and with a complete path:

```
need = 1 - healthFraction
proximity = 1 / (1 + pathDistance / 10)
Heal = (0.25 + 0.75 * need^2) * proximity * (1 - 0.65 * dangerAtPatient)
Follow = 0                         if within followDistance
         0.12 + 0.23 * clamp01((pathDistance - followDistance) / 15) otherwise
Retreat = dangerAtMedic * (0.65 + 0.35 * (1 - medicHealthFraction))
danger = 1 - product(1 - individualThreatContribution)
individualThreatContribution = strength * clamp01(1 - distance / radius)
```

Dead/full patients and all treatments during cooldown have zero heal utility. Self-treatment is eligible.
The highest score wins; idle is the zero-score fallback. A 0.06 switching margin reduces rapid changes between
actions/patients, but an invalid current action is released immediately. Equal patient scores retain registry order.
The quadratic injury curve gives critical patients extra priority, while route length and danger can make a safer
patient preferable. The weights are tunable design defaults, not experimentally optimized values.

Retreat evaluates 12 radial destinations on the NavMesh and minimizes endpoint danger plus a small route-length
penalty. It holds position if none improves safety. This evaluates endpoint safety, not danger over the entire route;
it is not the drone's threat-weighted A* algorithm. No visual cover or enemy visibility model is claimed.

Healing requires range, clear visibility and an expired cooldown. Missing/partial paths are rejected; dead or disabled
patients are excluded. A dead medic stops navigation and treatment. Missing navigation produces a diagnostic status
instead of repeated invalid-agent API calls. A wall can block healing even when the target is close.

## Validation

An isolated Unity 6000.6.4f1 Play Mode check on Greybox confirmed the medic finds the real player, uses baked navigation, returns to the escort band after the player moves, and caps the player's combat health at 75%. With three SecurityDrone prefab targets, it withheld fire at healthy player HP, then dealt one 5 HP hit and healed the player when health fell to 20%. The live patrol encounter remains a separate integration check.


The original general triage implementation passed 7 Edit Mode and 4 Play Mode tests in Unity 6000.6.4f1.
Unity also generated the prefab and demo scene successfully. Visual Play mode review is still required.

Edit Mode tests cover triage, distance/danger tradeoffs, ineligible patients, retreat priority, hysteresis and health bounds.
Play Mode tests exercise actual NavMesh approach/healing, cooldown, retreat movement, medic death, enemy exclusion,
unreachable patients and obstruction. Run them through Window > General > Test Runner, filtering for Medic.

Manually verify the demo's buttons and readable display, then test the medic with the actual player, enemy damage,
stairs, narrow passages and the team's full scene. Headless tests cannot establish visual quality or full-team integration.

## Suggested milestones

Commit real, tested steps as development continues: utility decision model; navigation and treatment;
demo and regression tests; combat integration; full-world tuning. Do not manufacture historical commits.
