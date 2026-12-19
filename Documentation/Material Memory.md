# MERIDIAN / Material memory and transit

## Runtime

- Optical laminate and non-structural enamel are direct-impact, world-timeline objects. Each fixture has ten cached contours; at most five per fixture are drawn in Reduced Motion. Fragments are analytic decorations with no collision, damage, loot or progress events. Rewind reads recorded material state and re-evaluates the trajectory and contact; no new meshes spawn when a pane breaks.
- Recall leaves WORLD material and built infrastructure untouched. Override and Reset can restore the laminate and replay fragment positions. The pane waits to reseal if there is an overlap with a character; the structural barrier never waits. A player can back away safely.
- Central Atrium and Transfer Spool use two secured observation bays. There is deliberately **no playable exterior, shortcut or return hatch**. Each bay has eleven static steel fins; the baked shapes coincide with their colliders, and the maximum clear gap is 0.223 m. The outer shelf is scenery only. Normal rooms without a compatible load wall keep ordinary non-traversable optical props. Firing while jumping into a shattered pane cannot cross the fixed enclosure.
- The authored shared two-car tram is a mesh model, not an emissive strip. The Blender source and generator are in `ArtSource/MeridianTram`. Unity consumes `Assets/Resources/Meridian Tram.json`, the same part recipe used by the Blender generator. World time moves the train; reverse moves it the other way. Reduced Motion holds it.
- Security halls add bronze relief, overhead structure and signage; Records Annex adds the moving register/spool motifs. Arena responses are local to the two boss phases. Projectile families and payloads have local trail/glyph profiles; short pooled contact prints and reversible fragments remain separate from hazard warnings and EDGE.
- Thirteen original spatial WAVs add plenum, shaft, tram direct/reflected and material accents. Train reflection is a second filtered source, not a Unity room impulse measurement. World material clocks drive contact and reverse cues; warnings duck music and noncritical bed gain. Samples and propagation are synthetic (`ArtSource/Audio/BuildingAcoustics.py`). Effects and Reduce Motion settings remain independent.

## QA artifacts

`Builds/FX-QA` contains Game View screenshots, matching comparison stills, captures and test logs. `OVERTIME-Window-Safety.mp4` supersedes the earlier service-gallery traversal prototype. The current clip is continuous QA Play Mode with stock motor/projectile traces and actual Unity listener audio, not a standalone performance benchmark. QA uses a chosen room and invulnerability to isolate the mechanic. The standalone Win64 player was not rebuilt in this pass.
