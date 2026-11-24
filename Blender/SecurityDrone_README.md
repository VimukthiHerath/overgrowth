# Security Drone: simple military scout

This is a simple spotter drone for OVERGROWTH's corridors and atrium. It uses a flat angular body, four exposed rotors, plain landing rails, and a small forward camera. The matte olive and dark metal colors fit a military scout without bright lights or decorative details.

## Files

- `SecurityDrone.blend` is the editable Blender source. Open the scene named `OVERGROWTH - Military Drone`. The `MilitaryDrone_Source` collection has the individually named parts and four `Source_Rotor_*` pivots; the `MilitaryDrone_UnityExport` collection is a hidden export copy with separate moving rotors.
- `SecurityDrone_Preview.png` shows the intended shape and colors.
- `../Assets/_Project/Models/SecurityDrone.fbx` is the model imported by Unity. Keep its `.meta` file with it so scene and prefab references stay stable.

The model is built from basic cubes and cylinders with four materials: matte olive, black, dark metal, and dark camera glass. The Unity export has **eight meshes and 1,336 triangles**, with UVs on every mesh. The stationary parts are grouped into four material meshes; each propeller remains a separate mesh under its own centered pivot. The source keeps all 30 original editable mesh parts. Collapsed propeller-bevel faces were removed from the export without changing its shape.

The export geometry now matches the source's world positions. This also corrects offsets introduced when the older material groups were combined. At scale 1 it is approximately 2.706 m wide, 2.366 m long and 0.843 m tall; the existing sandbox uses scale 0.5, about 1.35 m across.

## Rotor animation handoff

The Unity model has `Rotor_LF`, `Rotor_LB`, `Rotor_RF` and `Rotor_RB`. Each pivot controls only its matching `Propeller_*` child. LF/RF are the front rotors; LB/RB are the rear rotors. The motor housings and arms are stationary. Opposite diagonal pairs can turn in opposite directions.

In Blender, select `Source_Rotor_*` and rotate its local Z axis. The Unity import was also verified to spin around each `Rotor_*` pivot's **local Z**, which points vertically relative to the drone after the FBX axis conversion. Do not assume local Y is its spin axis. **Tools > OVERGROWTH > Check Drone Rotors** verifies independent rotation, centered pivots, geometry, UVs, size and the existing sandbox model/driver references. Its report in the ignored `Temp/DroneRotorFix/unity-check.json` records the imported local spin axis for each pivot. All four rotation checks and the sandbox reference check passed.

There are no baked animation clips or automatic rotor scripts attached. Member D can animate these transforms or drive them from the shared motor. Whole-body movement, turning and hover still act on the drone root.

## What to do next

1. In Unity's Project panel, find `Assets/_Project/Models/SecurityDrone.fbx` and drag it into a personal sandbox scene to check size, direction, and appearance.
2. Check the four imported materials in Unity. Blender's exact shading might not transfer through FBX, so create Unity URP materials if the model looks too pale or glossy.
3. After changing the Blender model, update the export copy from evaluated world-space geometry, preserving UVs and the separate rotor pivots. Export only `MilitaryDrone_UnityExport`, using Mesh + Empty, -Z Forward / Y Up, unit scale 1, FBX Units Scale, no animation baking, and Apply Transform off. Keep the FBX `.meta` file and check the result in Unity before committing changes.

For the graphics viva, be ready to explain how the drone was made from cubes and cylinders, why the camera communicates its facing direction, why static parts can be grouped while moving rotors stay separate, and how UV maps would support textures later. Review its scale and materials with the World Builder before treating it as final.
