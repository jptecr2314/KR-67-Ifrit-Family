# KR-67 Ifrit Family 0.1.17 testing

Nuclear Option 0.35.4 (Steam 27635720), BepInEx 5.4.23.6, Blueprinter 2.2.2. The installable archive and its four plugins are identified in [qa.json](qa.json).

## Release archive

- **Hangar.** Two load orders with FS-20 and Mercator in isolated Heartland sessions. With all Ifrit variants enabled, the stock aircraft and eight variants appeared once each across 16 roster checks. Included delayed registration up to 2.25 seconds, reopening the menu and selecting the NG. Earlier versions of the other families could still miss their own entries under the same forced delay. The cause of individual player reports remains unconfirmed.
- **KR-67-X2.** Offline WSO with AI pilot. Checked both main screens, gaze transitions across all three displays in 3D and legacy modes, tactical zoom in km and NM, missile warning and recovery, firing an AAM-29 (six to five), flare and jammer commands, rejection of unavailable chaff and rear-only ejection.
- **KR-67B.** One automated crew on a private local dedicated server. Mean one-way delays across clients ranged from 126.54 to 126.68 ms. Checked station selection, simulated ammunition updates, radar failure and restoration, map designation, route settings, replacement of the operator, a new seat authorization and restored displays. Damage attribution tests used controlled contributions. A full contribution awarded half to each crew member and a 30% assist awarded 15% each. The pilot alone retained the full share. The faction was credited once.
- **Update.** NOMM updated a private profile from 0.1.16 through a local catalog. The package ID, path, enabled state and existing configuration were preserved. This check does not measure the public catalog refresh time.

## Coverage and limits

The preceding cockpit build was flown offline with all three two-seaters, including the KRB-67B. The combined release keeps the same crew plugin and embedded resources. The hangar integration changes the menu in Kr67Ngad. The complete flight and damage matrix was not repeated on the final archive.

Earlier automation used the previous panel's click positions. The corrected tests use the new controls. One early sample still showed the HMD hidden 320 ms after looking away. An intermediate run also missed one zoom step. Both transitions were checked again on the unchanged archive.

These are automated tests. Local network tests used controlled ammunition and fault events, not a live multiplayer missile engagement. No public lobby, mixed-version session, physical controller matrix or third-party UI replacement was tested.
