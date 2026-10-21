# Medic agent - Intelligent Systems

Branch: `agent/medic`, based on `dev`. The medic is a friendly utility-based agent, independent of the GV physics work.

## Run the demonstration

Open `Assets/_Project/Medic/Scenes/MedicDemo.unity` in Unity 6000.6.4f1 and press Play.
The green medic approaches the injured blue ally and restores 25 HP per treatment with a 3-second cooldown.
Use the on-screen buttons to damage the ally, move it, introduce a red threat, or injure the medic.
The display exposes action scores, danger, navigation status and treatment count for the viva.
Restart Play mode to reset the demonstration, including deaths.

If assets are missing, select **Tools > Medic > Create demo assets**. This preserves an existing prefab and demo scene.
The demo builds its own small NavMesh at runtime; it does not depend on the main world's bake.

## Add to the existing world

1. Open the team's gameplay scene and ensure its NavMesh is baked for the default agent type.
2. Select the player root, then choose **Tools > Medic > Add companion for selected player**.
   This adds MedicHealth if absent and creates a linked medic prefab instance nearby. Save the scene.
3. Inspect the placement; the medic must stand on reachable walkable ground. The tool warns when no nearby NavMesh exists.
4. Add MedicHealth to other friendly roots with the same team ID (default 0).
5. Add MedicThreat to each enemy root, with its enemy team ID (default 1). If the enemy also uses MedicHealth, keep both team IDs consistent.
6. Integrate combat by calling `MedicHealth.Damage(amount)`. No combat/health system existed on dev at implementation time.
   When another member introduces one, bridge it to this component or replace this adapter; do not run two independent health totals.
7. Configure the medic's Obstruction Mask to include solid world geometry. Triggers are ignored; the medic and patient's own colliders are ignored.

The existing shared scenes, player prefab, input configuration and other agents are not modified by this feature.
The supplied character is a capsule placeholder, ready for a model/animation child from the graphics team.
Navigation uses Unity's existing AI Navigation package; no new dependency is installed.

## Decision architecture and justification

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

Verified in Unity 6000.6.4f1: 7/7 Edit Mode tests and 4/4 Play Mode tests passed in headless batch runs.
Unity also generated the prefab and demo scene successfully. Visual Play mode review is still required.

Edit Mode tests cover triage, distance/danger tradeoffs, ineligible patients, retreat priority, hysteresis and health bounds.
Play Mode tests exercise actual NavMesh approach/healing, cooldown, retreat movement, medic death, enemy exclusion,
unreachable patients and obstruction. Run them through Window > General > Test Runner, filtering for Medic.

Manually verify the demo's buttons and readable display, then test the medic with the actual player, enemy damage,
stairs, narrow passages and the team's full scene. Headless tests cannot establish visual quality or full-team integration.

## Suggested milestones

Commit real, tested steps as development continues: utility decision model; navigation and treatment;
demo and regression tests; combat integration; full-world tuning. Do not manufacture historical commits.
