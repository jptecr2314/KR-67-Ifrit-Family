# KR-67 Ifrit Family 0.1.12 · pre-release validation

The published installer is the exact rc5 archive used in the tests below. Its enclosed README still labels it a local candidate. No NOMM approval or permission to redistribute the original game models is implied.

## What is loaded

The three component files use anchors into Multirole1 and the installed launcher meshes for tandem, delta and NG edits. They contain vertex displacements, shading and UV corrections, face selections, changed topology, and separately authored geometry. The projection grid is calculated at registration. Stock delta pylons use their installed meshes with measured offsets. A single tandem package serves three aircraft. The two delta variants share 296 mesh objects. The two authored wing sets contain 200 X2 and 48 EKT sections with shared topology tables. X2 and EKT keep their custom designs. See geometry-inventory.json and tools/kr67-family/inspect_parts.py for the per-part inventory.

Normal, surface and fuselage paint maps use BC7 with mipmaps. Default paint pairs stay resident. Optional files load on demand with background reads, Unity-thread upload and a synchronous wait path. Extra pairs and projected textures become eligible for release after 15 idle seconds. The cache tracks Addressables handles and painted wing slots.

## Checks on Nuclear Option 0.35, build 27525286

Windows, Direct3D 11, Unity 6000.3.28f1, BepInEx 5.4.23.6 and Blueprinter 2.2.0. The exact candidate was staged in an isolated profile. All four plugin hashes matched on a second build. The old and new runs used the same probe, Free Flight Heartland, 1280 by 720, two passes of nine aircraft. Both runs selected all eight variants and the stock Ifrit and observed 18 active spawns. These measurements cover the whole game process except for the timed plugin registrations.

| Measurement | 0.1.11 | 0.1.12 |
|---|---:|---:|
| Six measured registration calls, summed | 3882 ms | 1373 ms |
| Process CPU time during the test | 19.55 s | 17.09 s |
| Peak working set sampled every 250 ms | 4826.8 MiB | 4332.5 MiB |
| ZIP bytes | 70748970 | 41773626 |

The registration timings include delta A/B, X2, EKT, NG and tandem B. Separate U and Z setup was outside those timers. NG and tandem B individually took longer at registration, 156 to 212 ms and 67 to 77 ms respectively. One paired run does not establish a universal speedup or a VRAM or frame rate result.

A separate pass loaded eight unique liveries and confirmed the same four pairs on both deltas. Four idle pairs were released after a 17-second wait. A held pair survived. All four delta paints resolved again. The 14 BC7 maps retained dimensions and mip counts. The highest mean absolute RGBA difference per map was 1.197 levels out of 255 at a 512-square sample. The runtime UV chart matched 1146836 of 1228800 positions within 32 units per 16-bit coordinate. Results for arbitrary Workshop artwork can vary. There was no comprehensive Workshop comparison.

In-memory geometry comparison checked 154742 donor anchors. All retained triangle lists matched. Maximum absolute position error per component was under 0.009 mm. Both authored wing streams reconstructed byte-for-byte. Intentionally retired redundant geometry and the separately fitted pylon transforms were outside this comparison.

All three tandem variants passed the offline 1920 by 1080 WSO rear-view check with an AI pilot and three lit displays each. No plugin exceptions were found. Blueprinter warned about a missing cache folder in the isolated configuration as on the baseline. This offline pass did not cover extended combat, all damage transitions, newer game builds or NOMM review. Runtime assembly depends on compatible donor layouts and graphics readback.

## Local multiplayer on build 27525286

Eight Free Flight missions in Heartland covered one variant each. In each mission the pilot was already airborne when a second process connected. That client exited and a new process joined the same host. All eight aircraft retained their original pilot and network identity. The X2 swept both wings from open to closed and the reconnecting client saw both closed. Clients on the other seven saw the landing gear cycle. Only the three two-seaters advertised a rear seat.

On the KR-67B, KRB-67B and KR-67-X2, the WSO disconnected and rejoined with a new seat authorization. The radar switched off and back on at both ends. Rear camera focus returned after a map jump and a simulated camera change. The HMD showed flight and sensor data. All three display regions contained lit pixels on the 675×720 atlas at 1280×720. The original test expected a fixed texture size. We updated that test to reflect the window scaling introduced in v0.1.11 and kept the installer unchanged.

Five additional missions checked paint assignments on both peers for the two deltas (Brasa Fria), X2 (Eclipse) and EKT (Corvo), and simulated Alt-click and keyboard handoff in all three two-seaters. Checks read material properties and screen buffers. They do not establish visual fidelity for every skin.

The tests used private UDP loopback on one PC, separate game processes, automated input and empty weapon stations. They did not cover Steam matchmaking across PCs, packet loss, abrupt connection loss, extended combat, ejection or multiplayer damage replication. The isolated setup logged loader and local service warnings, including an unavailable build hash and a Steam relay configuration timeout. No plugin exception was observed.
