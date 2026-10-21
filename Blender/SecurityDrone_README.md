# Security Drone: simple military scout

This is a simple spotter drone for OVERGROWTH's corridors and atrium. It uses a flat angular body, four exposed rotors, plain landing rails, and a small forward camera. The matte olive and dark metal colors fit a military scout without bright lights or decorative details.

## Files

- `SecurityDrone.blend` is the editable Blender source. Open the scene named `OVERGROWTH - Military Drone`. The `MilitaryDrone_Source` collection has the individually named parts; the `MilitaryDrone_UnityExport` collection is a hidden, optimized copy.
- `SecurityDrone_Preview.png` shows the intended shape and colors.
- `../Assets/_Project/Models/SecurityDrone.fbx` is the model imported by Unity. Keep its `.meta` file with it so scene and prefab references stay stable.

The model is built from basic cubes and cylinders with four materials: matte olive, black, dark metal, and dark camera glass. The Unity export combines 30 editable parts into four meshes, with about 1,400 triangles and UV maps on all four meshes. The source stays separate so individual parts remain easy to change and explain.

## What to do next

1. In Unity's Project panel, find `Assets/_Project/Models/SecurityDrone.fbx` and drag it into a personal sandbox scene to check size, direction, and appearance.
2. Check the four imported materials in Unity. Blender's exact shading might not transfer through FBX, so create Unity URP materials if the model looks too pale or glossy.
3. After changing the Blender model, update the export copy and re-export the FBX. Check the result in Unity before committing changes.

For the graphics viva, be ready to explain how the drone was made from cubes and cylinders, why the camera communicates its facing direction, why the game export uses fewer meshes, and how UV maps would support textures later. This is a first pass; review its scale and materials with the World Builder before treating it as final.
