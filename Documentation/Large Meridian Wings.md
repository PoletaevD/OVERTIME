# V02 • two large, playable departments

| Programme | Floor cells before → now | Unfurnished cells before → now | Envelope |
| --- | --- | --- | --- |
| Training Theatre (deck 1) | 102 → 229 (2.25×) | 83 → 199 (2.40×) | 68 × 72 m |
| Late Dispatch (deck 2) | 95 → 229 (2.41×) | 85 → 203 (2.39×) | 68 × 68 m |

Area is measured on the **occupied floor mask**, not the bounding box. One bay is 4 × 4 m. Furniture cells count as floor but not as clear circulation. The upper bridge is a bonus and is not included in either calculation.

**Theatre.** Approach from the entrance foyer, turn along the west promenade, then turn again into the auditorium. Seat banks form two audience rows with a centre aisle; the intervening stage wall is outside the playable footprint, not an obstacle placed in a rectangular shell.

**Dispatch.** A closed service core splits the court into two ground routes. The east intake lane also climbs a 2.8 m gantry, with a ramp at each end. If the selected wave already contains a guard, one uses the flat middle of the deck and its protected patrol points. The ramps are never spawn locations. There is no extra guard or alteration to the wave size.

**Authoring another wing.** In `MeridianVariantData`, use `Wings(columns,rows,bays,stations)` to join rectangular floor bays. A bay is `(x,z,width,depth)`; omitted cells have no floor or ceiling and the shared department builder closes their boundary. Add furniture as `(x,z,"strip")`, with dots for spacing and the existing catalogue letters/quarter-turn convention. The actual stations reserve spawn/circulation cells. Keep the two centre approach rows clear at both ends and two independent routes between the doors. For a raised route, supply a straight `MeridianUpperAnchor` with its two aligned access cells. The cold wing finish is independent of the Forum’s daylight and inlaid lobby floor.

**Preview** (live shift, Editor console): `room theatre` or `room dispatch`. `room forum` remains unchanged. Smaller programmes and the existing programme bag, room count, reward, enemy roster, and rewind remain unchanged.

**Focused checks:** PlayMode filter `LargeWing` covers area/turns, real-prefab floor routes and spawns, upper slopes and headroom, and live encounters. For Game View PNGs, create `Temp/LargeWingCapture.flag` before running; images go to `Builds/Forum-QA/V02`. A separate full regression is intentionally not part of this iteration.
