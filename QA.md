# KR-67 Ifrit Family v0.1 test notes

Tests ran on isolated Nuclear Option 0.34.6 profiles with BepInEx 5 and Blueprinter 2.1.2. This English documentation revision adds a cockpit image and leaves the tested plugins and aircraft assets unchanged.

## Crew tests

| Test | Result |
| --- | --- |
| KRB-67B hangar at 1920 × 1080 | 211 checks passed, including pilot authority and automatic rear-seat boarding |
| KR-67B crew session at 1280 × 720 | 328 checks passed, including ejection and crew loss reporting |
| Family selector | Both local clients showed the stock A and five variants, including one KR-67U entry |
| Private Steam server | One client authenticated, queued and canceled on both tandem variants |

Both crew tests used two local processes. A full flight on two separate PCs, internet latency and packet loss remain unverified.

## KR-67U flights

The KR-67U passed six checks with the base requirements alone and six more with FS-20 Vortex Family 0.7.7 and Ifrit FCS 2.0.5. Both flights covered registration and price, remote view and controls, camera movement, AI takeover and handback during interference, operator departure and aircraft damage. The second flight tested the KR-67U alongside the FS-20 plugins. It did not exercise every FS-20 variant.

## Package checks

The main ZIP has 36 files. All four rebuilt DLLs match the packaged binaries. The NOMM engine extracted, merged and recognized version 0.1.0 in an isolated folder. These checks exclude the manager UI and public catalog. See [qa.json](qa.json) for the session details and hashes.

Confirm the applicable permissions for game-derived assets before public distribution.
