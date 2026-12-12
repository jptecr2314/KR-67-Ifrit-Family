# KR-67 Ifrit Family v0.1.1 test notes

The release uses Nuclear Option 0.34.6, BepInEx 5 and Blueprinter 2.1.2. The four compiled DLLs match the files in the player ZIP and the test profiles. [Results and checksums](qa.json)

## Rear cockpit

Two local game processes connected over UDP loopback with a pilot and a WSO. The KR-67B passed 329 checks at 1280 × 720, including pairing, ejection and crew loss reporting. The KRB-67B passed 212 checks at 1920 × 1080, including hangar deployment and automatic boarding. Both passed 25 pointer checks, Alt focus recovery and mapped input checks. The three display regions in the 1920 × 2048 atlas matched the modeled glass proportions within 0.1%.

Earlier offline runs on the same binaries passed 89 checks per tandem. The AI pilot took off and kept flying after the WSO left. All three displays showed the blue fault screen after simulated nose loss and powered down on release. The canopy and display assembly cleared the seat. Both sides of the rear cockpit were captured in flight.

These runs cover local clients. Internet latency, packet loss and flights on two separate computers remain unverified. The earlier Steam authentication run was not repeated for this update.

## Wing vapor

The KR-67B, KR-67NG, KR-67U, KRB-67A and KRB-67B were tested in an isolated offline mission with controlled airflow. The wing effect stayed off in cruise, appeared on both sides during a pull and faded after unloading. With the left wing detached, only the right side emitted in the near-range test. Two longer runs checked that residual trail particles faded after unloading. A distance check on the KRB-67A confirmed that mist fades out near the 1,200 m cutoff.

## Loading and spawn

Two alternating runs per version used the same KRB-67B mission, machine, game settings and probe. Times below are individual samples. The Blueprinter timer covers registration. The spawn timer surrounds the synchronous game call.

| Measurement | v0.1 | v0.1.1 |
| --- | --- | --- |
| Blueprinter | 2.96 / 2.90 s | 2.94 / 2.92 s |
| Longest gap during registration | 2,979 / 2,925 ms | 2,965 / 2,942 ms |
| Aircraft spawn | 78 / 79 ms | 79 / 77 ms |
| Longest gap in the spawn window | 132 / 133 ms | 134 / 133 ms |

The results show similar load times. Total game startup time, sustained FPS, VRAM use and large formations were outside this test.

## Package

The NOMM 5.6.0 engine extracted, merged and identified the 36-file ZIP as kr67ifritfamily 0.1.1 in an isolated folder. No live installation or catalog update was performed.
