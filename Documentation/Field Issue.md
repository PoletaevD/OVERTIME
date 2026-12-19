# MERIDIAN / Field issue

These are fictional, cosmetic scene props for OVERTIME. The five ARC art studies use the user's existing concept sheets as silhouette and palette references. No new imported models, fonts or third-party textures are required. The authored shapes and `.blend` live outside `Assets` so artists can work on them without triggering Unity imports.

| Profile | Read from the side / first person | Animated cue |
|---|---|---|
| 04 Micromanagement | Compact stepped ivory panels, illuminated square, short graphite crest | Rapid top shutter, bright cell |
| 06 Restructuring | Long bridge over a suspended induction spool | Spool drops out on refill; outer phase marks advance |
| 07 Chain of Command | Open jaw, light filaments and a bank of cyan wells | Wavering filaments, split indicator and rotating pulse |
| 09 Severance | Three shielded, warm time discs with discontinuous indices | Disc indices roll under the shield |
| 13 Overtime | Aperture with five glass time slices and a floating company mark | Reverse bezel, delayed-looking shutter and a light wave |

The same per-model sections are shared by the reward stand and first-person model. The `_viewmodel` field on these five definitions is intentionally empty: `ArcFieldArt.Display` chooses the cached presentation by ID, and `ArcFieldArt.BuildPickup` uses the same authored mesh data in a centred world frame. Field forms have no colliders, are not children of the physics actors, and never own inventory or rewind state. Their palette uses graphite, warm bone ceramic, orange service marks and limited cyan light. `MERIDIAN/Field Issue` shares one opaque and one film material across the whole set. Vertex paint identifies the material slot; element tint, pulse and motion use property blocks. The reduced-motion toggle removes rotor and filament motion and extra light response.

## Player-facing constraints

- Standard equipment keeps the four authored launch models' existing optics. New field prototypes have a small open display by default. Reflex, Prism and Relay Scope can replace the display where the loot rules permit. An original display is restored when the kit changes. Dynamic optics and seals stay beside, not inside, the viewmodel's cached scope renderer set.
- Reflex uses a broken cyan ring; Prism uses an amber peak. Relay Scope uses the shared full-screen glass. Standard Deadline still opens its native scope; Deadline with a non-full-screen optic does not. The projected mark is driven by the presented sight axis. The graphic never accepts UI input.
- All 18 affixes have a matched relief and a comparison glyph. Thermic, Stasis, Arc, Phase and Echo add different physical enamel carriers. The reverse side of a pickup also displays the seals. The numeric readout moves outboard from the projected left edge of the fitted seals.
- `Readout film` is one extra view-only transparent pass, drawn immediately behind the world-space TMP glyphs. It follows the actual bounds of the text, including a second line during charging and reload. The thin gauge tracks the current amount (cyan; amber when low), temporarily switching to timed progress (gold). Full-screen scopes hide the digits and backing together. In reduced motion there is no size pulse.
- The pickup slip shows one unconditional base volley or the peak of a delayed charge. It does not add possible links, banks, echo, last-round bonuses or status damage. The line below describes the special behavior. The TAB inspection uses each instance's aim profile and displays all nine reserve pools. Firing behavior and compatibility live in the gameplay modules, not the presentation.

## Editing the art

Open [MERIDIAN-Field.blend](../ArtSource/ArcField/MERIDIAN-Field.blend) in Blender 5.2. Collections 01–03 contain the five field shells, four optical displays and five element carriers. Collection 04 holds the inspection lights and orthographic camera. With Material Preview enabled, color names match the runtime palette; the film and emission deliberately use an offline approximation. Only the game shader performs time-based shading.

Each assembly root has a **Field ID**. Mesh objects have a **Role** property (0 body, 1 response shutter, 2 cell, 3 phase rotor, 4 film). The export includes only meshes with these roles, in root-local space. Keep the root, role, scale convention and palette slot properties. Moving a root to improve the layout of the sheet does not alter game geometry. Triangulate only if you need to control diagonals explicitly. Modifier results are read through Blender's evaluated graph.

From the project directory, author into a fresh output location before replacing any installed asset. Use a separate background process, not the open Blender session. Substitute your Blender executable as needed:

```powershell
$desk = "ArtSource/ArcField"
blender --background --factory-startup --disable-autoexec "$desk/MERIDIAN-Field.blend" --python-exit-code 1 --python "$desk/art_desk.py" -- export Temp/FieldExport
python -B "$desk/verify_field.py" Temp/FieldExport
```

For a faithful round trip with no artist edits, check the exported positions, winding, triangle counts, color assignments and animated sections against the shipped assets:

```powershell
python -B "$desk/verify_field.py" Assets/Resources/ArcField Temp/FieldExport
```

The reproducible baseline is [field_shapes.py](../ArtSource/ArcField/field_shapes.py). It uses the Python standard library. If you have edited the `.blend`, do not regenerate over that artwork. These commands create an independent new baseline and inspection scene:

```powershell
python -B "$desk/field_shapes.py" Temp/FieldBaseline
python -B "$desk/verify_field.py" Temp/FieldBaseline
blender --background --factory-startup --python-exit-code 1 --python "$desk/art_desk.py" -- make Temp/FieldBaseline Temp/FieldStudy.blend
```

The compact **MRD2** data consists of a 4-byte signature, byte section count and one record per role: a byte role, 32-bit little-endian vertex and index counts, ten bytes per vertex (signed 16-bit XYZ, signed 8-bit normal XYZ, 8-bit paint slot), then 16-bit little-endian indices. The frame uses 32,000 steps per scene unit. No editor import callback or runtime file-system access is needed. Each section fits a 16-bit mesh. The baseline has 80,156 triangles across all 14 resources, not per displayed instrument.

## Regression checks

Run the Play Mode suite in `Stage05CPresentationTests`. The expanded coverage includes:

- `FieldModelsShareTheSameMeshesInHandAndOnTheStand`: every field body on both layers, matching mesh identity, independent animation parts and return to Directive.
- `FieldOpticsFollowCompatibleLoadoutsAndReleaseTheOldScope`: all nine model IDs, compatible optical families, in-world mark versus full-screen behavior, and original Deadline display restoration.
- `EveryElementHasItsOwnCarrierAndItsRealTradeoff`: five different visible carriers and actual direct-output reductions.
- `PresentationAssetsResolveAfterImport`: every printed/embossed glyph, authored legacy modules, new field resources and shared finishes.

When editing `Ballistic Metals`, keep its emissive map and `BakedEmissive` flag together. URP's material validator checks `AnyEmissive` and will silently remove `_EMISSION` at import if the GI flags are zero. The game uses a property block to tint transient, non-static projectiles and never starts a lighting bake for them.

For frame review, compare 16:9 and 4:3 at hip, while aiming and during exchange. Check stock digits on Directive with three seals and test the transition from a Relay Scope to an open display. Offline mesh or Blender previews are not a substitute for an actual Game-view capture.
