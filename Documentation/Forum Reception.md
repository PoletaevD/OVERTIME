# Main Reception · Forum

**Preview:** enter a live shift in the Unity Editor, open the shift console and enter `room forum`. This enters a real campaign encounter with fixed art/layout seed 82741; no second scene, preview camera or global seed changes. Normal shifts still draw Main Reception from the floor-one programme pool.

**Room plan.** A longitudinal public hall opens into a cross-gallery and waiting wing. It has 145 occupied-floor cells (2,320 m² at the native 4 m pitch) inside a 52 × 52 m bounding box, rather than a 36 × 36 m rectangle. The west side is glazed along its entire length. Two inclined approaches join the raised gallery. Keep the entrance, exit, usable wall normals and the lane below the gallery unobstructed.

**Finish.** Porcelain cassettes with graphite joints, dark terrazzo, desaturated navy upholstery and a cobalt band on the gallery and concierge canopy. The room owns the daylight variant; other programmes retain their existing material and panorama.

**Art source.** `ArtSource/MeridianOffice/MeridianForumKit.blend` contains seven independent modules: pier, cornice, wayfinding cassette, glazing transom, concierge canopy, gallery fascia and palm. Their runtime mesh catalogue is `Assets/Resources/MeridianForumKit.fbx`. To regenerate both, run Blender 4.4+ in background with `--python-exit-code 5 --python ArtSource/MeridianOffice/build-forum-kit.py`. Mesh names, metre scale and the SurfaceID UV select the existing office renderer; seating, counters and the walkable upper deck reuse existing kits.

**Focused route test:** PlayMode → `MeridianVariantPhysicalTests.Admin01`. It instantiates an actual rotating campaign room prefab and checks door clearance, alternate floor routes, equipment/spawn seats, ramp and gallery support/headroom, imported architecture and wall attachment.

**Visitor fit-out.** Registration and security occupy the two islands at the mouth of the main hall. Waiting groups face the panorama and the rear gallery, with an access-controlled return and a seated work lounge in the east wing. The central promenade branches at an inlaid cross aisle. The 39 occupied furnishing bays are reserved by the same layout that places enemies, ammo and patrols, not scattered after spawning. Both ramp approaches remain open. Upholstered benches can break and return on rewind; the gallery, pillars and doors remain structural.
