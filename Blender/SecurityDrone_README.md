# Security Drone: first model

This is the first custom model for OVERGROWTH's Core Developer role. It is a spotter drone for the corridors and atrium. The front camera makes its direction of view clear to the player, while the guarded rotors and landing rails give it a compact industrial silhouette.

## Files

- `SecurityDrone.blend` is the editable Blender source. Open the scene named `OVERGROWTH - Security Drone`. The `SecurityDrone_GameModel` collection has the individually named parts; the `SecurityDrone_UnityExport` collection is a hidden, optimized copy.
- `SecurityDrone_Preview.png` shows the intended shape and colors.
- `../Assets/_Project/Models/SecurityDrone.fbx` is the model imported by Unity. Keep its `.meta` file with it so scene and prefab references stay stable.

The model uses six materials: dark armor, brushed steel, rubber, lime signal lights, cyan camera glass, and safety yellow. The Unity export combines 69 editable parts into six meshes, with about 11,600 triangles and UV maps on all six meshes. The source stays separate so individual parts remain easy to change.

## What to do next

1. In Unity's Project panel, find `Assets/_Project/Models/SecurityDrone.fbx` and drag it into a personal sandbox scene to check size, direction, and appearance.
2. Create Unity URP materials for the six material slots. The Blender preview's glow and metal finish will not necessarily transfer through FBX.
3. After changing the Blender model, update the export copy and re-export the FBX. Check the result in Unity before committing changes.

For the graphics viva, be ready to explain why the rotors have guards, how the camera communicates the drone's facing direction, why the game export uses fewer meshes, and how UV maps would support detailed textures later. This is a first pass; review its scale and materials with the World Builder before treating it as final.
