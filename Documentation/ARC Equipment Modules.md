# ARC equipment modules

The existing serialized IDs are unchanged. Weapon loot adds three optical housings and five synthetic payloads as independent parts. An Epic has three compatible parts; it equips a sight and, if its base emitter supports one, a payload. Both drops use the room seed and have different receiver IDs. Picks on the second stand lean away from the first stand's exact modules. ARC-13 Overtime enters the pool at depth 4, only on Rare/Epic rolls. In a uniform 4,096-seed sample: 16.3% of two-item racks at depth 4 and 20.9% at depth 5 contained it. None appeared at depths 1–3.

| Optic | Handling compared with the base receiver |
|---|---|
| Reflex | 58–69° ADS. Shoulders in 70% of the authored time; better side movement, wider shot group. |
| Prism | 44–56° ADS. Tighter shot group, ~13% slower aim entry, less lateral movement. |
| Relay scope | 28–43° ADS with the optical mask. Narrow sight and tighter group, ~43% slower entry and 22% slower strafing when aimed. |
| Stock | Retains the authored ADS; ARC-03 retains its original built-in optical mask. |

| Payload | Game rule | Mark |
|---|---|---|
| Thermic | −14% direct on the armed shot. Three small heat ticks over 1.02 world seconds (35–45% total of that direct amount, 12 per tick ceiling). Once applied, repeated hits do not add or extend ticks. | Amber heat fins on the contact surface. |
| Stasis | −8% direct. A deep 1.7–2.1 s chill with a 3.25 s contact lockout per target. It reuses the Cryo slowdown channel rather than multiplying two chills; EXECUTOR has its authored resistance. | Ice-blue opposed brackets. |
| Arc | −12% direct. A single link to the nearest visible eligible enemy within 4.5–6 m, for 38% of that direct amount (30 ceiling); the link does not propagate. | One segmented cyan link. |
| Phase | −14% direct on the charged bolt's first target. Allows one enemy penetration where it did not already exist. Never opens a wall or shield; the existing penetration bonuses remain capped. | Paired violet chevrons. |
| Echo | −12% direct. Marks the struck surface; 0.62 world seconds later it pays out 52% of that direct amount (48 ceiling) on the host if visible, with reduced damage to up to two nearby visible enemies. Radius 2.4–3.2 m. | Pink-white lock brackets and widening rings. |

Only the center projectile of the volley is armed and pays the direct-hit cost; not the side pellets, twin or secondary weapon packets. Shields stop direct application. The world rewind captures the projectile flag, marked surfaces, cooldowns, pulses and cues. **Reset** / **Override** remove or restore those states with world history, **Recall** leaves them running, **Bullet Time** stretches their world-time timers, and choice/pause screens stop their clocks. No sounds replay while reading historical frames. Room handoff clears the ledger so marks cannot survive into a new room.

New chambers and several legacy firing-pattern modifiers are mutually exclusive. Fused ARC-06 still accepts sights and permitted internal parts, but is not offered a contact payload it cannot activate. ARC-07 cannot duplicate its native arc, ARC-09 cannot double its native penetration with a Phase kit, and ARC-13 cannot buy a second Echo. The old Cryo Payload, Phase Accelerator and other legacy mods keep their IDs and existing behaviors.

**QA:** EditMode `WeaponModDraftTests`; PlayMode `WeaponModPlayTests`. The latter covers real projectile damage, hard cover, standoff Echo, and pause/slow/rewind in the route scene. For captures, compare a Prism kit to a Relay scope while standing in one spot; a close-up of the same pair does not prove that the sight picture or FOV changes. For ARC rounds, position two actors side-by-side with and without a wall between them; the cue should exist only when the link actually connected.
