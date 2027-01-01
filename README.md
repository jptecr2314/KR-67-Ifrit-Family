# KR-67 Ifrit Family 0.1.18.1

**KR-67B or KR-67E Strit?** Choose the B for the original Ifrit's seven weapon groups with a WSO. The Strit carries the previous B's four extra groups. Both have their own visibility switches under **Variants**. Existing B missions still select the B. Recreate extended loadouts on the Strit.

The rear displays and helmet now use the simulating pilot's fuel reading in multiplayer. A dash means the reading is unavailable. Run the same build on the host and both seats.

The deltas and NG shed more speed in hard turns above 12 degrees of angle of attack. The Z uses extra fuel above 480 m/s, rising to 1.8 times normal burn at 1,200 m/s under full power. Airbrakes respond to partial input with power on. The Z also reduces thrust while braking. In multiplayer only, the Z gradually reduces thrust above 760 m/s and adds drag at high speed. Avoid prolonged steep dives.

The KR-67NG now has a simulated stealth coating that cuts its clean radar signature by 60% compared with the uncoated NG. The rounded clean value is 0.0010, one third below the stock KR-67A with the same internal load. External weapons and racks keep their full signature.

Radar signatures now scale from the stock KR-67A. The U and Z keep the original signature. The X2 follows actual wing travel, with a slight peak around half sweep. External stores keep their normal effects.

**If your Ifrit variants were missing when you opened the hangar, the selector now picks them up as soon as they finish loading.** Open the **KR-67A** tile to see the family. Your visibility settings still apply.

![KRB-67B rear cockpit in flight](images/krb-67b-wso.png)

## A new back seat for all four two-seaters

The **KR-67B**, **KR-67E Strit**, **KRB-67B** and **KR-67-X2** get a smoother canopy line and updated rear instruments. The two main displays use the Ifrit pilot's attitude indicator, radar symbols and engine gauges. The narrow display keeps your weapon, rounds remaining, countermeasures and fuel in sight as you change pages. The X2 also gets a paint correction around the canopy on **Mar Alto**.

- **Share a target.** Left-click a tracked enemy on the map. Your pilot sees the same designation. Select empty space in the normal cockpit view to clear it.
- **Read the radar.** Hold **Alt** and click **+** or **−** on TAC to zoom both tactical displays. This changes the display scale only. The highlighted contact stays selected. Brackets show the selected defense and the ECM indicator shows whether the jammer is transmitting.
- **Plan the flight.** Open **NAV** on the map. Right-click to set a destination and **Shift + right-click** to append waypoints, up to 12. Use **ALL LEGS** or set altitude and speed for each leg. An AI pilot can follow the route after takeoff, orbit or return to base. A human pilot gets guidance and keeps control.
- **Share the credit.** A two-player crew splits its share of score and personal pay evenly, whoever fired. A lone pilot or a WSO with an AI pilot keeps the full share. The faction receives its reward once.

**Update the server and every client together.** The Strit has its own crew slot. Keep all four Ifrit plugins on the same release.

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
| **KR-67B** | Tandem WSO with stock KR-67A loadouts | 131 M |
| **KR-67E Strit** | Tandem WSO with intake, ventral and wingtip stations | 131 M |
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

The original Ifrit and all nine variants can use a retractable probe on the left side of the nose. For buddy refueling, equip a friendly FS-20 with the paired refueling pods. For tanker support, include a friendly KC-75 in the mission. Hold **REFUEL** in the radial menu to access the commands.

## Faction stock

**Shared faction stock is on by default.** The KR-67A and its nine variants draw from one pool per faction. If your faction has two KR-67As and three KR-67Bs, the selector shows five aircraft available across the family. Taking one X2 leaves four. Each variant keeps its own price, and purchased or reserved aircraft stay with the model you chose.

In BepInEx Configuration Manager, open **KR-67 Ifrit Family**. Use **Variants** to hide individual aircraft. Disable **Inventory → Shared airframe stock** to use individual inventories. The Ifrit no longer captures F1. Without a manager, close the game and edit the same settings in `BepInEx/config/jp.kr67ifritfamily.ngad.cfg` after first launch. The host sets the stock mode for the session.

## Compatibility

The FS-20 Vortex Family and Mercator Family are optional refueling providers. The Ifrit uses one probe when both are present. FS-41 WSO is not required.

This build targets Nuclear Option 0.35.4 with BepInEx 5.4.23.6 and Blueprinter 2.2.2. A graphics device is required for dedicated servers. Use Direct3D 11 and omit the `-nographics` flag.

The hangar fix handles aircraft that register late. If a variant never loads, check that all four DLLs are present, the variant is enabled and the mission allows it.

See [credits and asset notices](NOTICES.md) for licensing and AI assistance.

Jp.T
