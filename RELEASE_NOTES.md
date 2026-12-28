**Pick your pilot, take the back seat and run the mission from the cockpit.** On the **KR-67B**, **KRB-67B** and **KR-67-X2**, you can now invite a teammate by name, use Quick Match, or fly as WSO with an AI pilot in multiplayer.

![KRB-67B rear cockpit with tactical and stores displays](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.16/images/krb-67b-wso.png)

## Flying as a crew

1. Open **KR-67A** in the aircraft selector and choose a two-seater. Both players pick the same variant and opposite roles on the same team.
2. Invite your teammate and have them accept, or both opt into **Quick Match**. You can decline or cancel an invitation. The pilot picks the loadout and starts the flight.
3. Prefer to join a flight in progress? The pilot can open the rear seat through **F8**. Choose **Find a rear seat** to board. After a disconnect, the pilot can reopen the seat for you.

For an AI pilot, choose **WSO** and select **Fly with AI Pilot** in multiplayer or **Fly** in single player. Normal faction stock and costs apply.

## From the back seat

- **Look and designate.** Use your configured view axes without holding Free Look. Left-click or press **Select** over a tracked contact to designate it. Aim at empty space and select again to clear it.
- **Manage stores.** Keep **TAC** on one screen and **STRS** on the other. Hold **Alt**, click a station, then use **RELEASE** when ready. Selecting a station alone never fires it. Your mapped weapon controls and the native weapon wheel also work.
- **Defend the aircraft.** Use the side console for flares and the jammer, or your mapped countermeasure controls to cycle through the equipment on board. The pilot keeps flight and weapon controls.
- **Read the displays.** The helmet overlay clears when you look at any of the three screens and returns when you look away. The minimap follows your aircraft. Missile and terrain alerts use the cockpit warning system.

## Installation

Use Nuclear Option **0.35 Cold Front**, BepInEx **5** and Blueprinter **2.2.0 or newer**. Blueprinter **2.2.2** is recommended. Install the dependencies separately.

**Update the server and all clients together.** Close the game. In NOMM, update the existing **KR-67 Ifrit Family** entry or import **KR-67-Ifrit-Family.zip** and enable it once. For manual installation, extract the **BepInEx** folder into the game directory. Keep all four plugins together and remove duplicate manual installations from the active plugins folder.

<details>
<summary>Tested setup and known limits</summary>

Tested on Nuclear Option **0.35.4** with BepInEx **5.4.23.6** and Blueprinter **2.2.2**. Automated flights covered all three rear seats with an AI pilot. On a private UDP server with simulated latency, two KR-67B crews operated simultaneously and one WSO rejoined. The KRB-67B test covered live missile and flare consumption, radar, jamming and rear ejection. The X2 test covered crew selection and an AI pilot.

- Dedicated servers need graphics support to build the aircraft. Direct3D 11 worked. Starting with `-nographics` failed.
- Two offline launches stopped in the Discord SDK at the menu. The KR-67B solo check passed with Rich Presence disabled in the test harness. This package does not change Discord.
- These were automated local sessions. Play across separate PCs, physical controllers, terrain alerts and a loadout with chaff still need confirmation.

</details>

Jp.T

*AI tools assisted with development, artwork, testing and documentation. The cockpit image is an in-game capture.*
