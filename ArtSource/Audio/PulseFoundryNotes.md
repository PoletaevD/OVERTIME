# Pulse Foundry / MERIDIAN: V4 synthesis stage

**V5 is the installed pass.** Only V4 is entirely synthetic. The 64 current player shoe sounds and three fallbacks are edited from CC0 field recordings. The authoritative credits, distinction between original and designed surfaces, and source versions are in [PulseFoleySources/SOURCES.md](PulseFoleySources/SOURCES.md). Do not apply V4 straight over V5.

Original, deterministic source for the Pulse pass. No purchased/downloaded, stock
or recorded material. Sources consist of filtered pseudorandom noise, damped
resonances and analytic phase sweeps. The short flutter after the valve/body
is a deliberately dry in-asset sound, not a sampled room impulse. Use it with
the existing spatial/environment groups rather than adding a second wet tail.

## Combat sound palette

| Family | Onset / body / mechanism |
| --- | --- |
| ARC-00 Directive | Ceramic slap, small return latch, almost dry |
| ARC-01 Compliance | Neutral coil pulse through a flat recoil brake |
| ARC-02 Termination | Staggered pressure fronts over one decaying thump |
| ARC-03 Deadline | Deep chamber hit, split and descending reed, long coil wind-up |
| ARC-04 Micromanagement | Very short damped ticks, quiet compact flutter under rapid fire |
| ARC-06 Restructuring | Chamber gulp, rounded orb turn; delayed bounce separate |
| ARC-07 Chain of Command | Busbar transient plus three little textured responses |
| ARC-09 Severance | Thin two-part rip, slight mechanical recoil |
| ARC-13 Overtime | One leading report and a reversed short response, not a second shot |
 
Each family has three separately seeded variants. The four direct-reference
Discharge files are replaced in place as well as the resource variants and player
charge. Projectile-related echoes, payload releases, eight NPC fire cues and
contact cues have their own files. Alert/Protocol/Charge/Signal, trap cues, BeamLoop,
magnet transfer, reload/cycling, damage/weakpoint/shield reads and the score remain
unchanged. Guard, Drone, Auditor, Enforcer and Executor get new motion accents.

The four sole sets (matte Ceramic, resonant Metal, optical Glass, broad Magnet)
have distinct heel and toe contacts plus shear, cloth and short reflected body.
Sprint is rendered with a heavier plant, not just another pitch. Landing stages
the two boots separately and restores headroom by keeping the tail short. Use four
variants per gait. The legacy Footstep/Landing/Jump resources remain valid
Ceramic fallbacks with the same names.

## Build and verification

Run the generator into a separate staging folder, with the original project for
the synchronized Deadline charge length and unprocessed comparison baseline:

    python ArtSource/Audio/PulseFoundry.py --source-project . --out Builds/Pulse-QA/Regenerate/V4
    python ArtSource/Audio/PulseFoley.py --v4 Builds/Pulse-QA/Regenerate/V4 --out Builds/Pulse-QA/Regenerate/V5

Only the V5 Assets tree is intended for integration; keep the project .meta files. Python with NumPy and FFmpeg are required to regenerate, not to play. A/B compares with the input supplied to the generator; use an untouched pre-pass tree to reconstruct the historical sound comparison.

Apply only the intended staged files, preserving existing Unity .meta files.
Output V4: 130 audio assets, mono 48 kHz 16-bit PCM, 4.15 MB total. The generator
emits exact hashes, RMS and peak for each file. OvertimeCharge.wav is the authored
.532 second player wind-up; the generic Charge warning is not replaced.
Five special families have distinct post-onset energy hooks (a descending
reed, broken rotor motion, a chain of overlapping field replies, edge shear,
a reversed echo). Made-up dual-band finite response gives a room tail without
adding recorded impulse responses or changing the mixer. Rapid-fire profiles
retain short, low-level tails. New sole sounds retain stronger heel-to-toe
delays than the old clipped Footstep asset. Muted heel compression and a separate granular toe release delineate the plant. Steel rings with an inharmonic panel response; glass glazes briefly; ceramic has short grit; magnetic bracing has a quieter servo-rubber release. Directive/Compliance retain short contrasting ion tails. Ricochet, two family
reflectors, explosive fronts and other payload contacts have distinct damping.

Source-only A/B holds playback gains constant. A synthetic 25-shot
Micromanagement stress sample (one every 104 ms) with simulated concurrent
gunfire and footsteps changed from -10.8 dBFS to -13.3 dBFS peak. Full source
A/B peak was -8.3 dBFS to -8.4 dBFS and RMS -26.3 dBFS to -28.9 dBFS.
Footsteps only A/B, includes ceramic/metal/glass walk, magnet+metal sprint,
glass jump/land: peak -9.3 to -10.8 dBFS and RMS -27.1 to -30.7 dBFS.
These samples do not test the Unity listener, scene propagation, critical warning
priority or score interaction. Existing .meta files retain direct references.
