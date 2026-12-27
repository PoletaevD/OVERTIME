# THE AUDITOR · A01

An isolated, playable art stage. In Unity select **Tools → OVERTIME → Prototypes → Play The Auditor (A01)**, or open `Assets/Scenes/A01 - Audit Hall.unity`. Use the usual movement, gravity and weapon controls. The campaign and its second boss are untouched. This stage does not contain a damageable encounter, attacks or a phase machine.

The reference pose is the assembled inspection machine. In the prefab the four objects named `Pivot - …` have their origins at the actual side bearings. Animate each relative to its authored rest pose; do not zero the imported child transforms. The separate prism and mask can be posed without deforming the ceramic shells.

- Editable source: `The Auditor V2.blend`, Blender 4.4.3. Source and FBX use metres.
- Deterministic modelling recipe: `build-auditor.py`. Running it regenerates **both** the .blend and the FBX, replacing hand edits; use version control to preserve them first.
- Gameplay-facing prefab: `Assets/Prefabs/Security/The Auditor V2.prefab`.
- Hall: 32 × 24 m lower floor, 4 m gallery, independent west/east inclines. The rear upper passage and lower entrance are open vestibules. The glass wall has continuous collision; the city beyond is visual only.
- Stage recipe: `AuditorHallBuilder`, menu **Rebake The Auditor art stage (A01)**. Re-baking regenerates only the A01 stage/prefab/material/mesh assets. Close the A01 scene before re-baking it.
- Focused Unity PlayMode tests: `AuditorHallPlayTests`.