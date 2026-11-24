# Member B executed plan and play guide

## What changed

- **Lab door.** The Door prefab remains installed in the upper labs at (14, 4.5, 44). Aim at the panel within 3 metres and hold E to open or close it.
- **Pushable barricades.** Walking into Cover_Crate_1 or Cover_Crate_2 now applies a controlled push while the player holds a movement key into the side of the crate. The player does not have to move an 18 kg crate by collision impulse alone.
- **Throwable crates.** The four original crates use the EnvironmentalProp component. Cover_Crate_3 and Cover_Crate_4 are carryable. Aiming down selects the crate. Once held, it follows at camera height while you walk and lifts before moving forward if a step blocks it. The crate collider still collides with the level. Release still restores gravity and damping.
- **Player physics.** Space queues a jump for the next physics step. The grounding probe checks for a supporting surface below the feet, including static floors on the Default layer. It ignores triggers and dynamic props and rejects wall contacts. Movement still preserves the Rigidbody's vertical velocity.

## How to play

1. Stop Play if Unity is running the level. Let Unity compile and reload any externally changed files. Open **Assets → _Project → Scenes → Greybox**, press **Play**, then click the Game view.
2. Use **WASD** to walk and the **mouse** to look. Press **Space** on the starting floor to jump.
3. Go to the atrium. Aim at **Cover_Crate_1** or **Cover_Crate_2** for the push prompt. Face a side of the crate and hold **W** while touching it. Move it toward open floor.
4. Aim at **Cover_Crate_3** or **Cover_Crate_4** from within **3 metres** and hold **E** until the crate lifts. Release E. **Left-click** to throw, or **hold E again** to put it down. Use WASD while holding the crate and face the centre of the stairs or ramp. If a wall or railing blocks the crate, it stays held where it was blocked. Step back and line up with the opening. Hold E again if you want to drop it.
5. In the upper labs, aim at the door and **hold E**. If you are carrying a crate, drop or throw it first.
6. To find an object, search its name in the Hierarchy and press **F** over the Scene view with it selected.

| Object | Location in Greybox (X, Y, Z) |
|---|---|
| Cover_Crate_1 | (20, 0.6, 28) |
| Cover_Crate_2 | (30, 0.6, 28) |
| Cover_Crate_3 | (25, 0.6, 34) |
| Cover_Crate_4 | (20, 0.6, 22) |
| Door | (14, 4.5, 44), upper labs |

The floor and room layout are unchanged. The two throwable crates are smaller to fit the narrow ramp. They are on the same floor spots as before.

## Verification

An isolated Unity Play mode run invoked the player action handlers directly. It confirmed that the player jumped from the spawn floor, movement into a barricade displaced it, the crosshair selected and lifted a throwable crate, and throwing restored gravity and gave the crate forward velocity. The crate also stayed held while walking on flat ground and after pickup while walking uphill on both Greybox ramps. An added test wall stopped the crate while the player moved farther away, and the crate stayed held. The run bypassed physical keyboard and mouse delivery. Use the steps above to check the actual keys in the Game view.
