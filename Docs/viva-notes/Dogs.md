# Robot Dogs: design notes

Agent: Robot Dogs (SE3062). Topic: local search (hill climbing on a fading scent trail).

## Decisions to record as I make them

- Why a grid for the scent map
- Scent decay rate
- Neighbourhood size and how it expands
- Local-maximum escape and random restart
- How water (Flooded cells) breaks the trail
- Why hill climbing instead of A*
