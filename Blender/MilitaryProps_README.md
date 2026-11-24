# Military crate and wall security camera

Two extra custom graphics models for Member C, matching the military drone and robot dog. Both are saved in **MilitaryProps.blend**, in separate scenes. The Blender starter scene is preserved.

## Files and sizes

| Asset | Blender scene / model collection | Unity FBX | Size at scale 1 (width × height × depth) | Triangles |
|---|---|---|---|---|
| Equipment crate | `OVERGROWTH - Military Crate` / `MilitaryCrate_Model` | `Assets/_Project/Models/MilitaryCrate.fbx` | 1.268 × 0.645 × 0.753 m, including handles | 1,528 |
| Wall camera | `OVERGROWTH - Security Camera` / `SecurityCamera_Model` | `Assets/_Project/Models/SecurityCamera.fbx` | 0.261 × 0.3835 × 0.605 m | 1,024 |

`MilitaryCrate_Preview.png` and `SecurityCamera_Preview.png` show the Blender appearance. Each model uses plain olive, dark metal and rubber materials; the camera also uses dark lens glass. All 54 mesh parts have UV maps. Small single-segment bevels are applied to the manufactured edges.

The crate is hollow: its bottom and four walls are real geometry. It has corner guards, handles, latches, ribs and an unlettered label plate. The camera has a wall plate, support arm, pan motor, tilt yoke, housing, rain hood and lens. The mounting bolts and bracket stay fixed when its head moves.

## Moving parts

- **Crate:** `Lid_Hinge` at the rear edge controls the lid, seal, lid ribs and latch plates. Rotate local **X** from 0 to approximately **-100 degrees** to open it. Handles and crate walls remain fixed. The crate root is at ground level.
- **Camera:** `Camera_Pan` rotates local **Z**, and its child `Camera_Tilt` rotates local **X**. These are the Blender axes retained in the imported hierarchy; the FBX root converts them to Unity's orientation. The camera's root is at the center of its wall mount, so place this root at the desired mounting height. It faces Blender -Y / Unity +Z in its rest pose. The mounting wall sits behind the root.

The Blender checks rotate each pivot, confirm the intended mesh moves, and confirm fixed parts stay still. These are animation-ready transforms. There are no animation clips, camera detection scripts, opening interactions or gameplay physics attached.

## Unity and re-export

Use **Tools > OVERGROWTH > Show Military Props** to import/remap URP materials, validate dimensions, UVs and independent pivots, and create missing prefabs and a preview scene. The preview shows a closed crate, an open crate, a mounted camera and a static 1.8 m capsule. Existing prefab, material and preview scene files are preserved on subsequent runs. Import check reports are written under the ignored `Temp/MilitaryPropsChecks` folder.

Current validation: both FBX files were reimported into temporary Blender scenes and passed checks for dimensions, triangle counts, UVs and independent pivots. The Unity preview script compiles against the installed Unity assemblies. Unity's background import stopped with **No valid Unity Editor license found**, so Unity import checks, generated URP materials, prefabs and the preview scene are still pending. After opening the project in a licensed Unity editor, run the menu command above to finish these steps.

To re-export from Blender, select only the relevant `*_Model` collection's objects. Export Mesh + Empty, Selected Objects, unit scale 1, FBX Units Scale, **-Z Forward / Y Up**, **Apply Transform off**, and no baked animation. Exclude the `*_Preview_Only` collections. Keep each FBX's `.meta` file so Unity references and material remaps remain stable.

For the viva, explain cubes and cylinders, bevels, the crate's hollow construction, separate pivots for moving parts, UV mapping, and the difference between a ground origin and a wall-mount origin. Integration into the team's final level remains a team task.
