# KR-67 Ifrit Family 0.1.16

Tested on Nuclear Option **0.35.4** with BepInEx **5.4.23.6** and Blueprinter **2.2.2**. Automated flights covered all three rear seats with an AI pilot. On a private UDP server with simulated latency, two KR-67B crews operated simultaneously and one WSO rejoined. The KRB-67B test covered live missile and flare consumption, radar, jamming and rear ejection. The X2 test covered crew selection and an AI pilot.

- Dedicated servers need graphics support to build the aircraft. Direct3D 11 worked. Starting with `-nographics` failed.
- Two offline launches stopped in the Discord SDK at the menu. The KR-67B solo check passed with Rich Presence disabled in the test harness. This package does not change Discord.
- These were automated local sessions. Play across separate PCs, physical controllers, terrain alerts and a loadout with chaff still need confirmation.

A local catalog test in an isolated NOMM profile updated the package from 0.1.15 to 0.1.16 and preserved the enabled state, path and configuration.

The four plugins retain individual version numbers. See [checksums](qa.json).
