# KR-67 Ifrit Family

**Fly the Ifrit with a friend, or take the back seat and let the AI fly.** The KR-67B, KRB-67B and KR-67-X2 bring two-player crews to Nuclear Option. The pilot flies the aircraft while the **Weapon Systems Officer (WSO)** works from a dedicated rear cockpit. Both players share the same aircraft, sensor tracks and loadout.

**v0.1.14 pre-release** · Nuclear Option 0.35 · BepInEx 5 · Blueprinter 2.2.2

**Flare counts** · Read the number of flares left on the pilot’s Tac Screen or the WSO’s SYS page. The rear display uses rounds remaining instead of a percentage. A missing dispenser shows two dashes.

**Wing stations** · The EKT and X2 now have three pairs of wing pylons. Choose Inner, Middle or Outer Wing Pylons in the loadout menu. On the X2, use the game’s swing-wing controls to set an intermediate angle or return to automatic operation.

This ZIP includes all eight variants. Replace the previous package as a unit.

![The KRB-67B rear cockpit in flight, with the tactical display above the stores page and aircraft status at the top](images/krb-67b-wso.png)

*The WSO’s view aboard the KRB-67B. The upper MFD shows the tactical picture, the lower MFD shows the loadout, and the narrow screen keeps aircraft status in sight.*

## Choose your Ifrits

Press **F1** to choose which variants appear under the **KR-67A** tile. With BepInEx Configuration Manager installed, open **KR-67 Ifrit Family → Variants**. Without it, F1 opens the built-in panel.

All eight variants start enabled. For just the original and the two-seater, choose **A only**, then turn **KR-67B** back on. **Show all** restores the full list. The original A stays available. Changes are saved automatically in `BepInEx/config/jp.kr67ifritfamily.ngad.cfg`.

In single-player and when hosting, hidden models are also excluded from automatic AI deployment. Existing aircraft and aircraft placed by mission authors stay intact. Other players choose their own visible models.

## Air-to-air refueling

The stock KR-67A and all eight variants can take fuel through a retractable probe behind a flush, bottom-hinged door on the left side of the nose, clear of the cannon. The pilot uses the tanker mod's **REFUEL** wheel. The Ifrit keeps its normal pylons and weapon options.

- **FS-20 Vortex Family 0.7.9.1** supplies buddy tankers equipped with the paired refueling pods.
- **Mercator Family 0.1.1** supplies the KC-75 in single player. Include a friendly KC-75 in your mission.
- With both installed, the two systems share a probe. Both packages are optional. With neither installed, the Ifrit flies as usual without a refueling menu.

Retract the gear, stay above 120 m AGL and exceed 270 km/h. Hold **REFUEL** for 0.4 seconds in the radial menu, center the stick and release on **Request Refueling**. Follow the guidance to your assigned basket. Approach from behind and line up the probe tip with the center of the basket. Match speed and close slowly. You can also select **Extend Probe** manually. Use **Disconnect** to leave, move clear and select **Retract Probe** if the probe remains out.

Keep mod versions consistent across multiplayer peers. Refueling has only been tested offline.

## Cold Front

**Faster setup in v0.1.12**
Both delta variants now share the same wing geometry, and the family loads extra paint schemes when you select them. It uses the installed Ifrit and its launchers during registration. The four plugins now carry their own resources. The two-seat aircraft share the cabin supplied by Kr67B.dll. This version requires BC7 texture support and GPU readback. The Windows test configuration uses Direct3D 11.

**Rear displays** The KR-67B, KRB-67B and KR-67-X2 now size the three rear displays to fit your game window. This fixes a rendering issue that could turn the sky and terrain black while the cockpit stayed visible. On smaller windows, the displays use a lower internal resolution.

On the Hyperion, the X2 now spawns with its outer wings folded. Taxi 13 m clear of the parking spot to release the automatic sweep system. The X2, EKT and NG respond faster to roll input. The EKT also gets revised wing roots.

A returning WSO now sees the aircraft’s current radar state. The pilot’s MFD starts with **JPTSA_OS** and loads a `.jprfl` profile on all eight variants. The base Ifrit keeps its original startup screen.

## Aircraft and liveries

- **KR-67-X2** brings a third two-seat cockpit to the family. The pilot can watch the outer wings tuck in as speed builds, while the WSO keeps the map and cockpit displays in view. The X2 has moving canards, leading-edge extensions and its own wing damage model.
- **KR-67EKT** pairs forward-swept wings with a single-seat cockpit. Its wings and canards can break away in sections.
- **KR-67Z** keeps the standard Ifrit shape and liveries, with a reinforced airframe and a simulated high-speed engine mode.
- **Four liveries** give the X2 Mar Alto and Eclipse, and the EKT Fjord and Corvo. The paint now continues across both wing roots, with wear around access panels and leading edges.
- **Other features** include revised canopy frames on the two-seaters, updated controls on the NG and delta variants, and fixes to the NG wing lights and slats. Leaving the KR-67U now releases the cockpit camera on the ground and hands the aircraft to the AI in flight.

## What can the WSO do?

While the pilot keeps the aircraft low over the water, the WSO can follow a contact on the tactical display, check what’s left on each station and call out a threat without asking the pilot to switch pages.

- **Sensors and targets** — Manage radar, browse the aircraft’s sensor tracks, and designate or clear a target for the crew.
- **Stores** — Check station status and ammunition, select a station, and release missiles or bombs from the shared loadout.
- **Countermeasures** — Manage flares, chaff and jamming when the aircraft carries the corresponding equipment.
- **Helmet display** — Look outside and keep track of the selected contact, flight data, missile warnings, sensor status and remaining stores.

The pilot retains flight control. If the WSO ejects, the pilot can keep flying. If the pilot ejects, both occupied seats launch. Each crew member gets a separate ejection message. If the aircraft is destroyed with both players aboard, the loss report lists both names together.

## Getting into the back seat

**Multiplayer** · Join the same team and open **KR-67A** in the aircraft selector. Both players choose the same two-seater (**KR-67B**, **KRB-67B** or **KR-67-X2**). One selects **Pilot** and the other selects **WSO**. Once paired, the pilot chooses the loadout and clicks **Fly**. The WSO boards automatically.

Already airborne? The pilot can open the rear seat through **F8**. A teammate without an aircraft can use **Find a rear seat** to join.

**Single-player** · Pick any two-seater, choose **WSO** and click **Fly**. The game’s AI handles taxi, takeoff and flight. You get the same rear cockpit and systems. The AI can continue flying after you leave.

> **Multiplayer preview** — Use the same version on the host and all clients. Local UDP tests covered WSO reconnection and radar state. Steam play across separate machines remains unverified.

## Working the rear cockpit

The AI flies when you pick WSO in single player. When you fly as pilot, the rear seat does not operate the jammer for you.

The two large multifunction displays (MFDs) can show different pages. Try **TAC** above **STRS** to keep contacts and stores in view together. Switch either screen to **FLT** for flight instruments or **SYS** for engines and aircraft systems. The third display stays on aircraft status.

| Control | Action |
| --- | --- |
| Hold **Alt** | Hold the view steady and bring up the cockpit cursor. Look down first to reach the side consoles. |
| Left-click | Select a screen tab or press the matching key on its frame. |
| Mouse wheel | Change pages over a tab or either right-console dial. |
| Right-click | Go back. |
| Left thumb pad | Move between displays and tabs. Press the center to confirm. |
| Release **Alt** | Return to free look and the game’s mapped keyboard controls. |
| **F8** by default | Open the crew panel for seat management and WSO actions. Choose **Focus MFDs** to return to the displays. |

## Nine Ifrits in one selector

Open the **KR-67A** tile to choose an aircraft. Prices below use the base game’s 126 million Ifrit price.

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

### KR-67U · Flying through a lost link

When interference interrupts the control link, the camera feed breaks up and the game’s combat AI takes over. You stay with the aircraft and regain control when the signal returns. The KR-67U ships in the main ZIP and works independently of FS-20 Vortex Family.

## Installation

**Seeing just the A and U?** With v0.1.12, copying only DLLs left out the wing and cockpit files. Reinstall that whole ZIP or update to this build. In this release you need all four matching files, even when you only fly one model.

- Kr67B.dll supplies the two-seat cabin.
- Krb67a.dll supplies both deltas, the X2 and EKT.
- Kr67Ngad.dll supplies the family menu, NG and Z.
- Kr67U.dll supplies the unmanned variant.

Keep the four DLLs together under BepInEx/plugins. Open the KR-67A icon to see the other aircraft. For missing choices, check BepInEx/LogOutput.log for plugin errors and check for old copies in subfolders.


1. Close Nuclear Option. Install **BepInEx 5** and **Blueprinter 2.2.2** separately.
2. When upgrading, move older manual copies of `Kr67B`, `Krb67a`, `Kr67Ngad` and `Kr67U` outside the active plugins folder. Remove any standalone `Kr67Multicrew.dll` from that folder. Crew support is built in.
3. Replace the older family package in NOMM if present. Import **KR-67-Ifrit-Family.zip** in NOMM and enable it once, or extract its **BepInEx** folder into the game directory for a manual install.
4. Start the game and open the **KR-67A** tile. With default settings you should see nine choices. The package version is **0.1.14**.

This community mod extends the installed Ifrit at runtime and was developed with AI assistance. See [credits and asset notices](NOTICES.md) for details.
