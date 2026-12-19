# MERIDIAN / Recovered Works

Wall bays in the tower now contain three recovered departmental installations. Ceramic, brushed brass and graphite are mostly matte. No coloured beams, point lights, external textures or imported models.

| Exhibit | Shape and movement | First seen |
|---|---|---|
| Epoch Anchor | Separated ceramic strata with milled seams and the open sweep of nonconcentric bronze races | Rotunda or Dynamo |
| Record Stack | A hanging continuous archive: open twin helical rails, stacked tray edges and a train of bent paper leaves stopped outside the mechanism | Archive or Exchange |
| Pause Register | Chipped structural backing, exposed wiring and off-axis split flaps. The intact face reads the current floor number | Intake, Vault or Hearing |

The designs are deliberately off-centre. Existing signs, door lanes and signals continue to dominate the field of play. Small labels are modelled, not rasterized; the digit faces are built from the current route node's floor.

## Runtime contract

- Call `InstallObjects()` immediately after `Distinguish()` in `MeridianHall.Assemble`. It uses the existing `Glazed(int bay,int side,int count)` helper and the 4 m external lightcourt, with `Surface.Skyline` on the far plane. It must not be used behind a solid inboard Skyline backdrop.
- Up to two works occupy separate window bays. No exhibit is placed in the first/last span. The preferred span follows the room district, not the gameplay random stream.
- All positions stay between **0.40 m and 3.60 m outside** the marked wall, from y=.95 m to **0.18 m below the header**, and .70 m clear of the ends. Section pivot bounds include the maximum rotation and translation before room scale is applied.
- The opaque exhibit pass clips the actual camera ray through the intended window, with the current room's matrix and the four aperture sides. Looking from outside, from a neighbouring room, through the side of a door, or through the next pane cannot reveal a work. No clip quads, one-off render cameras or additional volumes.
- Mesh instances share the original meshes and one material. No colliders, lights, occlusion masks, audio, interaction triggers, shadows, lights in probes, pickups or timeline snapshots are attached. Rewind and bullet time read only the existing world timeline; reduced-motion mode shows the neutral poses. Missing art or unsupported shader leaves the original route unchanged.
- Expected maximum cost for a room is six opaque mesh passes plus two small digit meshes, mostly frustum-culled. Authoring totals: 6,960 / 16,754 / 4,376 triangles across the three meshes, including independently moving layers. Resources are generated, not downloaded.

## Edit in Blender or regenerate the geometric baseline

Source is in `ArtSource/MeridianExhibits`. `exhibits.py` is an editable geometric master; `desk.py` converts the installed assets to a native editing scene. Use a separate background session and only fresh output paths. These scripts do not start a render, touch the live editor or write assets over a running instance.

```powershell
$desk = "ArtSource/MeridianExhibits"
blender --background --factory-startup --disable-autoexec --python-exit-code 1 --python "$desk/desk.py" -- make Assets/Resources/MeridianObjects Temp/Meridian-Exhibits.blend
# Open/edit the new .blend and save as appropriate. Then:
blender --background --factory-startup --disable-autoexec Temp/Meridian-Exhibits.blend --python-exit-code 1 --python "$desk/desk.py" -- export Temp/ExhibitExport
python -B "$desk/verify.py" Temp/ExhibitExport
```

Keep the three roots' **Exhibit** properties, mesh layers' **Role** properties, and material **Slot** properties. Room clipping works from the installation contract, not from Blender's studio camera. Glass faces, rail interpenetration and registration labels should be reviewed in-game after authoring changes. Don't use new geometry in the live project until the updated files pass the volume check and have been reviewed from each side of the glass.

To rebuild the reproducible geometry directly, no Blender installation is needed:

```powershell
python -B "$desk/exhibits.py" Temp/ExhibitBaseline
python -B "$desk/verify.py" Temp/ExhibitBaseline Assets/Resources/MeridianObjects
```

The second optional argument compares triangle positions, winding, pose pivot and palette assignments with shipped files. Omit it for deliberate artwork changes. The verifier rejects degenerate faces after quantization and analytically bounds all independent motion angles. The Unity `MeridianExhibitsTests` check imported assets in three rotated instances, exact room-local transforms, no colliders/lights, actual floor digits, and valid and invalid aperture rays. A model-space contact sheet is not evidence that Unity lighting or clipping was validated.

## Game-view QA

Compare an occupied bay from the room centre and from close to the nearest mullion. From inside a neighbour or at an angle through the next bay, the same art must be hidden. Try floor/sidewall/ceiling gravity; the collision and hallway are unchanged. In Archive, use World-only rewind on the loose receipts and verify their motion runs backwards independently of the player. The Reduce Motion setting should hold all works in their rest poses, without relighting the room.
