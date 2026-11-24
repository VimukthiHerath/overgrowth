# OVERGROWTH undercover army medic
The medic wears a worn off-white lab coat over an olive scrub shirt, muted work trousers and combat boots. A clinical ID, stethoscope, small sleeve patch and treatment satchel establish his medical role. Cargo pockets and practical boots provide subtle field-service details. The continuous neck extends beneath a fitted neckline with blended chest, neck and head weights. Preview lighting takes its green spill from the Greybox fungus lights.

## Files
- `MedicLabAssistant.blend` contains the editable character in the collection `Medic_Realistic_Model`.
- `MedicLabAssistant_Portrait.png` and `MedicLabAssistant_Preview.png` show the face and the full character.
- `../Assets/_Project/Models/MedicLabAssistant.fbx` is the game mesh. Its existing Unity asset GUID is preserved.
- `../Assets/_Project/Models/MedicTextures/` contains the character image maps and corresponding Unity materials. The FBX importer links them by name and GUID. Hair and brows use double-sided alpha clipping.

## Art sources
The lab coat, lapels, ID, stethoscope, pockets, boot shafts, kit, sling, insignia and garment graphics were made or adapted for this character. The head, hands, young male shape, skin, eyes, brows, hair and shoe base are adapted from MakeHuman's CC0 assets. Source assets include hm08, caucasian-male-young, young_caucasian_male2, low-poly eyes with the brown texture, eyebrow001, short01 and shoes01. The shoes were recolored and the head, hands, shoes and accessories were fitted and weighted to the medic's existing skeleton.

[MakeHuman asset license](https://github.com/makehumancommunity/makehuman/blob/master/LICENSE.md) · [MakeHuman system asset catalog](https://www.makehumancommunity.org/assets/assetpacks/makehuman_system_assets.html)

## Export and checks
Select the current character collection and export its meshes, armature and root empty. Use FBX Units Scale, -Z forward, Y up, with leaf bones and animation baking off. The preview cameras, floor, lights and older hidden collection stay outside the export.

Reimporting the saved FBX into a fresh Blender scene yielded 54 meshes, 30,478 triangles, 19 bones and a height of 1.647 m. Checks verified UVs, normalized skin weights, armature links and valid evaluated meshes with the head turned. Hands follow the hand bones. The Unity importer uses a Generic rig. Appearance under the actual Unity level lighting and Humanoid retargeting still need an in-editor check.
