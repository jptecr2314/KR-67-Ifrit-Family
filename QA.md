# KR-67 Ifrit Family v0.1 test notes

Tests ran on isolated Nuclear Option 0.34.6 profiles with BepInEx 5 and Blueprinter 2.1.2. All four rebuilt plugins match the release archives.

## Single-player WSO

Both tandem variants completed an ordinary flight and a second flight with simulated nose separation. The native selector kept the WSO choice, an AI pilot taxied and took off, and the rear operator could change pages, toggle the radar and use countermeasures. After the WSO ejected, the AI remained airborne through the end of the test.

The three display regions in the 1920 × 2048 texture match the modeled glass aspect ratios within 0.1%. Both cockpits passed 25 pointer checks apiece. The damage runs verified that all three screens showed the game's blue fault display after nose separation and powered down on release.

432 single-player checks passed. See [the test results](qa.json) for the run breakdown.

## Crew tests

| Test | Result |
| --- | --- |
| KRB-67B hangar at 1920 × 1080 | 212 checks passed, including pilot authority and automatic rear-seat boarding |
| KR-67B crew session at 1280 × 720 | 325 checks passed, including ejection and crew loss reporting |
| Family selector | Both local clients showed the stock A and five variants, including one KR-67U entry |
| Private Steam server (before the display revision) | One client authenticated, queued and canceled on both tandem variants |

Both crew tests used two local processes. A full flight on two separate PCs, internet latency and packet loss remain unverified.

## KR-67U flights before the display revision

The KR-67U passed six checks with the base requirements alone and six more with FS-20 Vortex Family 0.7.7 and Ifrit FCS 2.0.5. Both flights covered registration and price, remote view and controls, camera movement, AI takeover and handback during interference, operator departure and aircraft damage. The second flight tested the KR-67U alongside the FS-20 plugins. It did not exercise every FS-20 variant.

## Package checks

The main ZIP has 36 files. All four rebuilt DLLs match the packaged binaries. The NOMM engine extracted, merged and recognized version 0.1.0 in an isolated folder. These checks exclude the manager UI and public catalog. See [qa.json](qa.json) for the session details and hashes.

Confirm the applicable permissions for game-derived assets before public distribution.
