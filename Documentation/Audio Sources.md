# MERIDIAN / Pulse: current combat and movement

The Pulse update replaces the 9 Г— 3 ARC shot takes, the four legacy direct discharges, both player charge paths and a discrete set of ability, guard, drone, auditor, enforcer and EX-01 action/contact cues. The old generic Charge remains a hostile warning; Overtime uses its own 0.532 s charge. The soundtrack, protocol, warning and movement timing were not repitched globally. See [production notes](../ArtSource/Audio/PulseFoundryNotes.md) for regeneration.

The installed bank contains 130 mono 48 kHz, 16-bit source WAVs (Unity still applies each asset's import settings). Of these, 63 are synthetic and 67 are new shoe cues made from CC0 field recordings, some with a designed support layer. Authors: Fantozzi / qubodup, GboxMikeFozzy, Thimras and HaelDB. See [recording credits and original source URLs](../ArtSource/Audio/PulseFoleySources/SOURCES.md). This supersedes the older provenance notes for the replaced files.

- Player shots use six reusable Player Weapons channels with per-family take sequences. Nearby impacts share the existing spatial group. Two slots exclusively handle auditor charge and environmental telegraphs, independent of guard attacks. Existing score transport and effects settings remain separate.
- Feet use three reusable Environment channels. Supported travel determines spacing; fast movement is a gait, not a new input binding. The motor's surface and local up determine support. Ceramic, metal, optical and magnetic are sound treatments, not a claim that every room contains every material. A merged, unlabelled surface uses the neutral hard-floor bank. Each bank has four takes each for walking, moving fast, jumping and landing. Jump remembers the last real footing. Reversal and suspension reset the stride without accumulating paused distance.
- Shots and impacts share the existing timeline and damage events. Projectile mesh, light and ribbon changes are presentation only. The world clock advances contact marks; world rewind clears transient contact marks, and recorded projectiles restore their own transforms. A detached echo never draws a line from the current shooter.

## Temporal SFX transport

The two simulation clocks, not a master mixer effect, drive the combat audio. Bullet Time slows the world clock only; Override rewinds the world, Recall rewinds the player, and Reset rewinds both. Each affected one-shot is replayed from its original clip, in reverse sample order, at the world position, mixer group and gain of the event. No damage, loot or other simulation event is fired to play it. Scene/encounter history resets discard the sound history.

World and player each retain the last 256 cues and up to 12 concurrent reverse voices. If those voices fill, warnings take precedence over incidental SFX. The five 32 kHz mono room loops remain Vorbis on disk and decode on load (around 5.5 MiB of float PCM combined), as Unity does not support reverse playback for compressed-in-memory clips. Room beds and the EX-01 motor follow the signed world rate; the time-ability beds crossfade independently. Menu/UI and music are not repitched. Focused PlayMode coverage: `TemporalSoundPlayTests`.

## Security dispatch

[Dispatch.py](../ArtSource/Audio/Dispatch.py) renders the additional mono 48 kHz, 16-bit mechanical security stamp in `Meridian Audio/Dispatch.wav`. It uses deterministic filtered noise, swept resonances and three short taps, without samples. The opening formation places one stamp at the closest socket. Each later bay plays its own warning and release on a separate group of three recycled directional voices. The attack and trap warning lanes stay independent. The two visual phases follow the world timeline. Restoring a snapshot does not reissue the forward cue; the world SFX transport supplies its reverse playback.

## Prior provenance (before Pulse)

### Stage 05C sound sources

The WAV files in Assets/Resources/Meridian Audio and the four ARC discharge and reload pairs plus Deadline Charge in Assets/Art/Weapons were rendered specifically for OVERTIME during Stage 05C. The source signals are seeded filtered noise, damped inharmonic resonances, frequency-modulated oscillators and delayed mechanical transients. Each render is mono 32 kHz PCM. The mix includes short reflections and peak limiting.

All 98 clips are original renders, with no sampled third-party material or external attribution requirements. The four firing sets include three variations per weapon. Magazine handling, empty actions, sight movement, hostile cues and four temporal sets use dedicated clips.

Meridian SFX routes weapon handling, spatial threats, hostile movement, impacts, temporal cues, environment and UI through separate mixer groups. Six impact voices, five threat voices and three movement voices are reused. Critical attack warnings use the higher-priority spatial threat pool.

### Executor EX-01

The 18 spatial WAV clips under [Executor/Audio](../Assets/Art/Security%20Route/Executor/Audio/) are original synth renders. The [generator](../ArtSource/Executor/GenerateExecutorAudio.py) uses seeded noise and oscillators without any recorded samples. The encounter routes movement and weapon cues through the existing Meridian SFX mixer and scales playback for Bullet Time.
