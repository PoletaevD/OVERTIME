# MERIDIAN / Orientation Lobby

From the title choose **Start Shift**. It opens a walkable orientation room with no hostiles, traps or mandatory checklist. The left aisle holds practice stations; go straight to **BYPASS / START SHIFT** and interact to start immediately, including on the first visit.

| Station | Practical work |
| --- | --- |
| 01 Footwork | Move across the marked aisle and tap Jump. The plate records a real airborne crossing. |
| 02 Range | Hit the illuminated seal and replenish the magazine with Reload. Incoming damage and score rewards are disabled. The seal's feedback travels with world history. |
| Magnetic route | Face a marked wall, hold Jump, then follow the marks around the hinge to the ceiling. The HUD only counts the ceiling after a wall contact. |
| 03 Chronometry | Start beside the two clocks. Hold Reset (both reverse), Override (world reverse), Recall (self reverse) and Bullet Time (world advances slowly). The lamps check actual independent timeline movement and require a short sustained action. If history is empty, allow both clocks to run and retry. |

Prompts appear by proximity and use the live binding for the current input device; the centre remains clear. Standard keys are WASD, Space, LMB, R, 1/2/3/Shift, E at the exit. Use mouse click once to capture if the Editor Game View isn't locked. Xbox-style pad uses the left stick, A, RT, X, LB / D-pad right / D-pad up / RB, Y. Actual keyboard labels reflect the layout (E/У on a Russian keyboard).

**Reset:** Pause → Leave Lobby → Reset Practice. You can also start the real run or return to the title from that sheet. The restart debug input resets this room in the editor. Orientation uses the authored Security Checkpoint shell and the same gravity/combat controller, not a second movement implementation. Its successor loads a new scene instance with completely fresh health, ammunition, energy, seed, timelines, weapons and upgrades. Orientation doesn't age the campaign clock. Retry/New Shift and Replay Seed from a live or finished run go straight into Security without repeating practice. Direct opening of Security Route Stage 05B remains the QA entry point and skips orientation.

Editor captures and live test reports are stored on D: under Builds/Orientation-QA. Tests use synthetic inputs while driving the real simulation. No standalone measurements or physical controller certification.
