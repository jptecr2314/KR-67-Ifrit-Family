# KR-67 Ifrit Family 0.1.16

**Pick your pilot, take the back seat and run the mission from the cockpit.** On the **KR-67B**, **KRB-67B** and **KR-67-X2**, you can now invite a teammate by name, use Quick Match, or fly as WSO with an AI pilot in multiplayer.

![KRB-67B rear cockpit with tactical and stores displays](images/krb-67b-wso.png)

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

## Choosing a variant

| Aircraft | Configuration | Base price |
| --- | --- | ---: |
| **KR-67A** | Original single-seat Ifrit | 126 M |
| **KR-67B** | Tandem Ifrit with a dedicated WSO cockpit and extra pylons | 131 M |
| **KR-67NG** | Tailless wing, split control surfaces and thrust vectoring | 200 M |
| **KRB-67A** | Single-seat delta with four pairs of underwing pylons and wingtip stations | 145 M |
| **KRB-67B** | Delta wing with the tandem cockpit, WSO systems and additional pylons | 150 M |
| **KR-67U** | Remotely piloted Ifrit with an articulated seat-mounted camera | 126 M |
| **KR-67-X2** | Tandem cockpit with a WSO station and variable-sweep outer wings | 150 M |
| **KR-67EKT** | Single seat, forward-swept wings and canards | 126 M |
| **KR-67Z** | Single seat, standard wings and high-speed flight assistance | 126 M |

Both delta variants include **Quebra-Mar** and **Vigia** for BDF, and **Brasa Fria** and **Estepe** for PALA.

## Working the rear cockpit

The AI flies when you pick WSO in single player. When you fly as pilot, the rear seat does not operate the jammer for you.

The two large multifunction displays (MFDs) can show different pages. Try **TAC** above **STRS** to keep contacts and stores in view together. Switch either screen to **FLT** for flight instruments or **SYS** for engines and aircraft systems. The third display stays on aircraft status.

| Control | Action |
| --- | --- |
| Hold **Alt** | Hold the view steady and bring up the cockpit cursor. Look down first to reach the side consoles. |
| **Alt** + left-click | Select a screen tab, press a frame key or operate STRS. |
| Mouse wheel | Change pages over a tab or either right-console dial. |
| Right-click | Go back. |
| Left thumb pad | Move between displays and tabs. Press the center to confirm. |
| Release **Alt** | Return to free look and the game’s mapped keyboard controls. |
| **F8** by default | Open the crew panel for seat management and WSO actions. Choose **Focus MFDs** to return to the displays. |

The pilot retains flight control. If the WSO ejects, the pilot can continue flying. If the pilot ejects, both occupied seats eject. Once airborne, the pilot can open the rear seat through **F8**. A teammate without an aircraft can select **Find a rear seat**.

## Air-to-air refueling

The original Ifrit and all eight variants can use a retractable probe on the left side of the nose. For buddy refueling, equip a friendly FS-20 with the paired refueling pods. For tanker support, include a friendly KC-75 in the mission. Hold **REFUEL** in the radial menu to access the commands.

## Faction stock

**Shared faction stock is on by default.** The KR-67A and its eight variants draw from one pool per faction. If your faction has two KR-67As and three KR-67Bs, the selector shows five aircraft available across the family. Taking one X2 leaves four. Each variant keeps its own price, and purchased or reserved aircraft stay with the model you chose.

Open **F1 → Faction aircraft stock** and choose **Separate** to use individual inventories. With BepInEx Configuration Manager, use **Inventory → Shared airframe stock**. The host sets the stock mode for the session.

## Compatibility

The FS-20 Vortex Family and Mercator Family are optional refueling providers. The Ifrit uses one probe when both are present. FS-41 WSO is not required.

Tested on Nuclear Option **0.35.4** with BepInEx **5.4.23.6** and Blueprinter **2.2.2**. Automated flights covered all three rear seats with an AI pilot. On a private UDP server with simulated latency, two KR-67B crews operated simultaneously and one WSO rejoined. The KRB-67B test covered live missile and flare consumption, radar, jamming and rear ejection. The X2 test covered crew selection and an AI pilot.

- Dedicated servers need graphics support to build the aircraft. Direct3D 11 worked. Starting with `-nographics` failed.
- Two offline launches stopped in the Discord SDK at the menu. The KR-67B solo check passed with Rich Presence disabled in the test harness. This package does not change Discord.
- These were automated local sessions. Play across separate PCs, physical controllers, terrain alerts and a loadout with chaff still need confirmation.

See [credits and asset notices](NOTICES.md) for licensing and AI assistance.

Jp.T
