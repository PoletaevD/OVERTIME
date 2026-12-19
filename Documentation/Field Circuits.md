# Field circuits

Every installed protocol retains its authored effect. Each also carries an A or B contact.
A and B on the **same** circuit close the link, in either order. The bonus starts as soon as the second contact is installed and lasts for the run. Extra ranks and duplicate contacts never stack circuit bonuses. Nothing carries over on restart.

- **Draft:** one of the three slots is reserved for a legal link completion whenever one exists. If several circuits are open the draw can select any one of them. The other slots favour distinct circuits and categories, at least one movement or time choice, and alternatives not just offered. Priority rooms still bias the rarity draw; they do not guarantee a rare. The cards are shuffled with the run's dedicated protocol RNG, separate from room generation.
- **Reading the pass:** each of the three columns identifies the category, rarity and icon. Read the title and immediate effect first. Under the rule is a potential bonus, not a second immediate perk, until it says **ACTIVATE NOW**. **ALREADY ON** means the circuit is complete and only the base protocol is new.
- **Controls:** click or press 1 / 2 / 3. Alternatively cycle with left / right and confirm with Enter or use D-pad and A. During play hold Tab or View to inspect installed protocols and active or missing contacts. Turn pages with the left / right arrow keys or the corresponding stick clicks. Release to return to the normal HUD.

| Circuit | A | B | Closed circuit |
| --- | --- | --- | --- |
| REPRINT | Second Draft, Quality Assurance | Extended Magazine, Rapid Service, Quick Chamber | A completed RESET moves up to one third of the active magazine's capacity from reserve into the magazine, rounded down, minimum one round if available and space permits. |
| CLOAK | Exploit Window, Residual Memory | Overclocked Receiver, Penetration Protocol, Ricochet Matrix | A completed OVERRIDE reduces incoming damage by 60% until the first fired volley, a resolved blade swing or 2 seconds, whichever comes first. |
| AFTERCUT | Efficient Recall, Bad Take | Safe Return, Time Sever, Surgical Strike, Blood Battery | After RECALL your next blade swing within 3 seconds sends a 9 m, 36-damage wave. It replaces Extended Edge's ordinary wave for that swing and honours its direct-hit exclusions. |
| ORBIT | Kinetic Charge, Magnetic Acceleration, Freefall, Vertical Advantage | Tactical Exchange, Magnetic Execution, Close Quarters, Blade & Bullet | A magnetic turn primes the next successful volley within 2 seconds for one extra bounce with at least 80% retention. |
| PARALLAX | Accelerated Processing, Hypervelocity | Steady Processing, Focus Protocol, Precision Lock, Terminal Ballistics, Twin Output | Aim during BULLET TIME to gain one extra target, respecting the existing cap of four total targets. |
| RESERVE | Performance Bonus, Extended Battery, Scavenger, Emergency Supply | Auto Feed, Last Word, Extended Edge | A last-round shot moves up to two reserve rounds into the magazine. A six-second cooldown starts only after a successful transfer. |

## Temporal behaviour

Ownership and paid-room state do not rewind. Circuit windows and the RESERVE cooldown travel with the player's snapshot. Qualified RESET, OVERRIDE and RECALL completions use the existing director rules; just tapping a button, switching between rewinds or crossing a room boundary isn't enough. Reload effects transfer real ammunition, never mint rounds. A blocked volley cannot consume ORBIT. While a projectile lives, its already-assigned bounce or penetration budget stays with it.

## Verification

Run the Edit Mode fixture **ProtocolCircuitTests** and the Play Mode fixture **ProtocolCircuitPlayTests** alongside the existing progression, gravity, route and loadout suites. The latter exercises the original Security Sector selection path, checks text bounds for all authored cards and uses the real projectile pool. For art review, clear a room on the playable route, inspect the draft at 16:9 and ultrawide, take one pass, then look for the matching option after the next clear. Check that the HUD notification, the Tab summary and a newly active bonus agree.
