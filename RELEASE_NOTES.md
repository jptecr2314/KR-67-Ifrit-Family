**The KR-67B now carries the stock Ifrit loadout. For the extra pylons, choose the new KR-67E Strit.** Both have a working WSO seat and can fly with a human or AI pilot.

![KRB-67B rear cockpit in flight](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.18.1/images/krb-67b-wso.png)

## Which two-seater should I pick?

- **KR-67B** keeps the original KR-67A's seven weapon groups and presets.
- **KR-67E Strit** adds the four groups previously fitted to the B. You get intake pylons, two ventral pairs and wingtip rails.

Existing missions and saved B loadouts still point to the B. To keep flying with the extra stations, select the Strit and recreate your extended loadout there.

## In the cockpit

The WSO's helmet and displays now use the pilot's fuel reading in multiplayer. A dash means the reading is missing or out of date.

**F1 is free again.** In BepInEx Configuration Manager, open **KR-67 Ifrit Family → Variants** to choose what appears in the hangar. The host can turn off **Inventory → Shared airframe stock** for separate inventories. You can also edit `BepInEx/config/jp.kr67ifritfamily.ngad.cfg` with the game closed.

## Flight and radar changes

- **Handling and brakes.** Airbrakes respond to partial input even under power. Each two-seater gains 325 kg for the rear cockpit. The deltas and NG lose more speed in hard turns above 12° angle of attack.
- **KRB-67A and KRB-67B.** At high dynamic pressure, the flight controls ease off extreme roll commands to protect the outer wings. Structural damage remains enabled.
- **KR-67NG and X2.** Clean radar signatures now use the stock KR-67A as a reference. The NG's simulated coating reduces its uncoated signature by 60%. The X2's signature changes as the wings move. External racks and weapons still count.
- **KR-67Z.** Fuel burn rises above 480 m/s, reaching up to 80% more at full power from 1,200 m/s. Braking also reduces thrust. In multiplayer, thrust tapers above 760 m/s and high-speed drag increases. Avoid prolonged steep dives.
- **KR-67U.** Eject releases the operator. A healthy airborne drone can continue under local AI control. On a dedicated server, the abandoned drone is disabled.

## Installation

Update **KR-67 Ifrit Family** in NOMM once the catalog refreshes, or extract the `BepInEx` folder from **KR-67-Ifrit-Family.zip** into the game folder. Keep only one copy of each of the four plugins. **Update the host and all clients together.**

For Nuclear Option 0.35.4, use BepInEx 5 and Blueprinter 2.2.0 or newer. We tested with Blueprinter 2.2.2.

[Controls and aircraft list](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.18.1/README.md)

<details>
<summary>Testing and limitations</summary>

Tested on build 27635720 with BepInEx 5.4.23.6 and Blueprinter 2.2.2. Both clean deltas completed full-roll runs at half fuel between 800 and 1,000 knots without losing parts. Loaded aircraft can behave differently.

The Strit crew check used two automated clients and a local dedicated server with 120 ms of delay each way. The first attempt stopped in discord_partner_sdk.dll before joining. The unchanged package passed on retry. Pilot and rear instrument inputs agreed at three fuel levels. This check did not inspect rendered pixels or cover public servers, mixed versions or human crews.

[Flight checks and test scope](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.18.1/QA.md)

</details>

Jp.T
