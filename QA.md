# KR-67 Ifrit Family v0.1.10 checks

## Cold Front · Steam build 27516728

The offline test profile used BepInEx 5.4.23.6, Blueprinter 2.2.0, the release package and private measurement plugins. Only Krb67a.dll, README.md and meta.json changed in the installer.

## EKT

In simplified physics, the game transforms the point of lift relative to each surface's lift transform. The EKT supplied offsets relative to the part instead. For example, the left canard's neutral point landed on the right at x = +0.53 m, z = 11.32 m. It belongs at x = -1.73 m, z = 5.99 m. The fix provides the offset for the correct frame and retains the part-relative arm used by the full-physics job.

Two Free Flight - Heartland runs used four unarmed EKT aircraft and four stock Ifrits each. Positions were exchanged on the second run. The same two runs on v0.1.9 produced six EKT ejections in 36 seconds. Flight paths vary between runs. The sample is too small to estimate a failure rate.

| Package | Starting positions | EKT active at 36 s | Stock active at 36 s | EKT minimum speed through 32 s |
| --- | --- | --- | --- | --- |
| 0.1.9 | Original | 2/4 | 4/4 | 33.27 m/s |
| 0.1.9 | Swapped | 0/4 | 4/4 | 33.29 m/s |
| 0.1.10 | Original | 4/4 | 4/4 | 158.02 m/s |
| 0.1.10 | Swapped | 4/4 | 3/4 | 158.89 m/s |

The stock Ifrit uses the original flight model. One stock AI pilot ejected in the swapped run. A stock aircraft also became disabled in an earlier mixed-package run with v0.1.9. Neither case proves a separate cause. No flight control changes were applied to stock aircraft.

## Regression checks

- A saved nine-aircraft editor mission was reopened in two processes, played and restarted. The armed EKT flew as an AI aircraft and in a separate player slot assigned in memory. Each run sampled the aircraft after 4 and 13 seconds and again after restart. Both runs used full physics on the EKT. The other variants and the original Ifrit retained their identities.
- A partial impact on each outer wing panel and tip of the NG and X2 left it attached with 65 HP. Follow-up destructive impacts registered separation on the affected side in all eight cases.
- The X2 spawned folded in R1, R2 and R3 aboard the Hyperion. The test covers taxi and the start of automatic wing opening. Catapult launch was outside its scope.
- The earlier X2 local UDP reconnect test ran on Steam build 27504219. Multiplayer, replication of wing damage, long-duration AI flights and all controller bindings were outside this release check. NG roll reversals and Z approaches retain their earlier handling limits.
