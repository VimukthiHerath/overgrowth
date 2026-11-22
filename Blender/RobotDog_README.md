# Robot dog: military utility model

Member C's second custom Blender model for OVERGROWTH. It matches the drone's simple olive/dark-metal style: a box body, removable battery cover, four mechanical legs, rubber feet, and a compact camera head. It has no weapons or decorative lights.

## Files and preview

- `RobotDog.blend`: editable source. The active scene is `OVERGROWTH - Robot Dog`. The original Blender starter scene was preserved separately.
- `RobotDog_Preview.png`: rendered Blender preview.
- `../Assets/_Project/Models/RobotDog.fbx`: Unity model with its stable `.meta` file.
- `../Assets/_Project/Prefabs/RobotDog.prefab`: reusable Unity model prefab with a ground-level root and the imported joint hierarchy.
- `../Assets/_Project/Scenes/RobotDog_Preview.unity`: scale preview beside a static 1.8 m human capsule. Open it with **Tools > OVERGROWTH > Show Robot Dog**.

## Model details

- Size at Unity scale 1: approximately **0.705 m wide, 1.262 m long, 0.86 m tall**. Feet rest on Y = 0 in Unity.
- **1,276 triangles**, 29 mesh parts, four model materials; all meshes have UVs.
- Cubes form the armor, legs, and feet; 12-sided cylinders form the hip/knee motors and camera lens. Small one-segment bevels soften manufactured edges. These bevels are applied to keep export geometry stable.
- Blender collection `RobotDog_Model` contains the asset. `RobotDog_Preview_Only` contains the floor, lights and camera and must not be exported.
- Twelve leg pivots are named `RD_L/R_Front/Rear_Hip`, `_Knee`, and `_Foot`. There is also `RD_Head_Pivot`. Meshes are parented to these pivots so the motor owner can add rigid-part animation later. There is no armature or walk animation yet.
- The source faces Blender **-Y**; the Unity prefab faces **+Z**. The root origin is at ground level between the feet.

## Editing and export

1. Open `RobotDog.blend` and edit the named mesh parts. Keep hip/knee/foot pivots intact if another team member has started animating them.
2. Select only the objects in `RobotDog_Model` and export FBX to the existing `RobotDog.fbx` path. Use selected objects, Mesh + Empty, scale 1, apply unit scale, **-Z Forward / Y Up**, no animation, and **Apply Transform off**. Space baking is unsuitable for this empty-pivot hierarchy.
3. Keep the FBX `.meta` file. It stores the Unity material remaps. The four URP materials are in `Assets/_Project/Materials/RobotDog`.
4. Run **Tools > OVERGROWTH > Show Robot Dog** to check the updated import. It checks height, ground contact, +Z facing, UVs and the twelve leg pivots; details are written to the ignored `Temp/RobotDogChecks/import.json` file. Existing materials, prefab and preview-scene edits are preserved.

## Handoff and viva

This is a static graphics asset. Member A owns robot dog AI; Member D owns the shared movement/animation system. Attach those systems to the prefab root while retaining the imported child transforms. Rotating its named pivots can articulate the legs, but the current model has no automatic gait.

Explain how the body and legs were built from cubes, how cylinders represent motors, why separate pivots allow movement, why the ground-level origin and metre scale help Unity integration, and why UVs are useful even with flat materials. Unity import validation passed for all of these geometry checks; visual scale and material appearance were also inspected beside the 1.8 m reference.
