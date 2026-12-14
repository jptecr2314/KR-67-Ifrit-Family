# KR-67 Ifrit Family v0.1.6 · X2 hotfix test notes

Tests ran in an isolated installation of Nuclear Option 0.34.6 with BepInEx 5, Blueprinter 2.1.2 and all four family plugins. [Measurements and SHA-256 hashes](qa.json) identify the tested package.

## X2 braking

In v0.1.5, two high-speed braking runs caused both inner flaps to detach. The corrected build completed six unloaded runs and four loaded runs without losing parts. The unloaded runs used the same plugin binaries as the release.

The four loaded flights started at 25,563 kg with full fuel and five occupied stations. All four ended with the brake panels retracted.

| Loaded case | Speed when braking began | Peak acceleration | Brake travel |
| --- | ---: | ---: | ---: |
| Wings open, half manual input under power | 279.99 m/s | 0.67 g | 12.5° |
| Wings in transition, throttle idle | 433.11 m/s | 4.35 g | 25° |
| Wings folded, braking in a turn | 519.46 m/s | 8.94 g | 25° |
| Wings folded, braking in straight flight | 575.60 m/s | 7.82 g | 25° |

Three separate damage tests exercised four stages of deliberate part loss and repair on the X2 with wings open and folded, and on the EKT.

## X2 rear seat

Two local instances completed 286 checks over UDP, including 25 pointer hits and cursor restoration. A separate offline session with an AI pilot completed 91 checks and reached airborne flight. Both sessions verified the nine aircraft in the selector, mapped display controls, three map cycles, seat retention and recovery after a forced camera change.

## Scope

Only Krb67a.dll, README.md and meta.json changed in the installable ZIP since v0.1.5. The four rebuilt DLLs matched the tested binaries. The short flights cover the reported scenarios. Other loadouts, the full flight envelope and online flight between two PCs over Steam remain unverified for this build.
