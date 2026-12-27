# V04 · Meridian Operations

The upper floor follows a shift handover: watch officers track incidents, technical staff validate the signal, the records department handles the tapes, maintenance converts power and an upper skybridge returns the player to dispatch. The first-deck route and both boss rooms are unchanged.

| Stop on the upper floor | Main interior / alternatives | Physical organisation |
|---|---|---|
| 1 | Records Intake | Original quiet entry. |
| 2 | Incident Control Exchange / Operations Atrium, executive or broadcast rooms | Fan of desks looking towards a relief mimic board. The incident core splits the public gallery from the operators’ route; city glass along the entire left exterior. |
| 3 | Server Room / validation laboratory, broadcast, prototype shop | Compact workrooms alternate with the expanded public spaces. |
| 4 | Magnetic Tape Archive / Late Dispatch, Receiving, Document Vault | Parallel reel rows, intake carts and two archive aisles lead to a transverse inspection bridge. |
| 5 | Power Conversion Hall / service lifts, workshop, server suite | Rotary converters and pairs of transformers, a flanged service manifold, a maintenance gallery and a recessed switching core. |
| 6 | Negative Shaft | Authored gravity encounter. |
| 7 | Skybridge Transfer Concourse / Late Dispatch | Two circulation arms around a closed service core. Glazing follows both outside walls from floor to ceiling. Braced facade modules frame the city; a walkable cross-deck closes the return. The existing dispatch balcony remains staffed. |
| 8–9 | Checksum Gate / boss | Authored finale; no generated interior or encounter replacement. |

Fixed rooms encountered on a side route retain their identities. Art selection is deterministic and does not roll enemies, rewards, doors or a second floor budget. The budget remains twice the first deck as calculated by the campaign.

## Floor area and fit-out

Each cell is 4 × 4 m. Area compares actual floor cells, excluding outside voids and the upper deck. Furniture occupies reserved floor cells. Two independent routes must remain **after** furniture and ramp reservations.

| Interior | Old → new cells | Furnished cells | Cross-deck elevation |
|---|---:|---:|---:|
| Incident Control Exchange | 87 → 235 (2.70×) | 41 | 2.60 m |
| Magnetic Tape Archive | 110 → 263 (2.39×) | 52 | 2.65 m |
| Power Conversion Hall | 110 → 245 (2.23×) | 39 | 2.80 m |
| Skybridge Transfer Concourse | 89 → 206 (2.31×) | 32 | 2.70 m |

`ArtSource/MeridianOffice/MeridianOperationsKit.blend`, its neighbouring generator and the runtime FBX contain the panel, reels, freestanding rotary converter, bus duct and field-bolted facade brace. Receivers and wheels on light equipment remain destructible/rewindable; circulation, the glazing envelope and structural piers do not disappear.

Scoped Unity PlayMode category: `MeridianOperationsFloor`. The real-world scale reads at player eye height; the optional local capture sentinel is `Temp/FloorTwoCapture.flag`, with Game View PNGs written under `Builds/Forum-QA/V04`.
