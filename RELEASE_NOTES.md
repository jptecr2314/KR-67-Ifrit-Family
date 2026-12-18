# KR-67 Ifrit Family v0.1.8 Â· Cold Front

[Download KR-67-Ifrit-Family.zip](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.8/KR-67-Ifrit-Family.zip) Â· Nuclear Option 0.35 Â· BepInEx 5 Â· Blueprinter 2.2.0

**Flying with a WSO?** A replacement operator now receives the aircraftâ€™s current radar state when joining. If the previous WSO left the radar off, the new operator sees it off too. The pilot keeps control during the handover.

- **Hyperion** â€” The KR-67-X2 starts with both wings folded. They stay tucked in until you taxi 13 m from the spawn point, then automatic sweep resumes.
- **Roll response** â€” The X2, EKT and NG respond faster to the stick. The X2 uses differential stabilator movement as its wings fold. The EKT keeps the requested average flap angle while rolling.
- **Airframe and cockpit** â€” Includes the revised EKT wing roots, X2 canopy improvements and single-player crew fixes. All eight variants now show JPTSA_OS and a .jprfl profile at MFD startup. The stock Ifrit keeps its own title.
- **Cold Front** â€” Updated loadout presets, cockpit detail levels, ejection and countermeasures for game build 27462665.

**Hotfix 27504219** — All four plugins passed the game API reference check. Flight, crew and cockpit tests were run on build 27462665.

## Updating

Install BepInEx 5 and Blueprinter 2.2.0 separately. Replace the previous family package in NOMM or follow the [manual installation steps](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.8/README.md#installation). The main ZIP includes all eight variants and crew support. Open the KR-67A tile in the selector.

Use the same version on the host and all clients. Local UDP tests covered WSO reconnection and radar state. Steam play across separate machines remains unverified. Carrier checks covered spawn and taxi. Roll trials used clean aircraft with flight assist. See [test coverage](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.8/QA.md).

Developed with AI assistance for code, modeling, visual adaptation, tests and documentation.
