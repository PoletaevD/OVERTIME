# MERIDIAN: base look

Security uses porcelain panels, graphite aggregate and navy frames in neutral daylight; the Annex carries a cooler steel cast. Keep white light sources brighter than the materials they illuminate. The boss grades and the transparent HUD remain separately authored.

The office shader contributes opaque depth/normals to the desktop renderer and applies SSAO to its ambient light, not to the fluorescent faces. The terrazzo keeps reflections of actual fixture positions; steel has a stronger view-dependent highlight than the upholstered and enamel surfaces. Glazing is clear head-on, with a blue reflection at grazing angles. No camera blur, DOF, new render feature, texture dependency or real-time reflection camera is required.

The two base assets live in Resources/Post Processing. Security/Annex bloom (intensity, threshold, scatter): **0.32 / 1.16 / 0.29** and **0.30 / 1.14 / 0.31**. Unlike non-emissive porcelain, the light panels can clear that threshold. The existing volume mixer retains its ordered weights and pause behavior. At 60 Hz a new destination reaches about 95% in 0.75 seconds; retargeting starts from the current mix, not from either endpoint. Time-ability color offsets remain in their separate upper layer.

## Repeat the visual check

Use the already-open Editor. EditMode filter: `MeridianVolumeMixTests`. PlayMode category: `MeridianBaseLook`. For captures, create the empty local sentinel `Temp/MeridianLookCapture.flag` before PlayMode; remove it afterward. The live floor tests save the complete Game View (including player and HUD) under `Builds/Forum-QA/V05/after`. The Executor encounter saves its entry frames under `transition`, named by sequence, actual rendered frame, and the live boss profile weight. Normal tests do not save images.

## Time abilities

The existing URP colour pass adds a separate shadow/highlight pair above the current room mix. Reset uses cyan/ice, Override violet/orchid, Recall copper/honey and Bullet Time jade/straw. Thin stationary perimeter marks also differ in shape. The overlay contains no exposure, bloom, blur or distortion overrides, and never swaps the room profile. Its four weights crossfade from the visible mixture in unscaled time, including on direct changes of held ability. Reduced motion keeps a milder grade and the same continuous transition; there is no full-screen pulse.

PlayMode filter: `TemporalGradePlayTests`. These two live runs use the real bound controller buttons in the Forum and Dispatch, check all four held modes, interrupt each other without first releasing to neutral, and fade to the unchanged room on release. To save complete Game View frames, create `Temp/MeridianTimeCapture.flag`; output goes to `Builds/Forum-QA/V05b`. Remove the flag after the run. No capture is written by a normal test.
