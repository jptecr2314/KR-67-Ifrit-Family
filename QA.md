# Local checks for 0.1.18.1

Nuclear Option 0.35.4 build 27635720, BepInEx 5.4.23.6 and Blueprinter 2.2.2. See qa.json for hashes and measurements.

The final package was exercised offline at 800 and 1,000 knots in one direction and 900 and 1,000 knots in the other on the KRB-67A and KRB-67B, with half fuel and no stores. The test applied full roll for 1.5 seconds, then centered the controls and applied airbrakes. No parts detached during these runs. This is a specific load case, not a guarantee against structural failure.

The first Strit network attempt stopped before joining the mission. Windows identified discord_partner_sdk.dll as the failing module. The same package was retried unchanged.

The automated dedicated server used local UDP with a configured delay of 120 ms each way. The crew test compares the pilot tank readings and the rear instrument input across three fuel levels, including an artificial drain. No public server, physical controls, visual inspection of display pixels or mixed versions were tested.

The pitch and Z consumption comparison used an earlier package with the identical Kr67Ngad.dll. The two menu runs used this same selector DLL and tested the B and E with an AI pilot, including live BepInEx config changes. The harness did not open a third-party configuration manager.
