# KR-67 Ifrit Family

**Fly the Ifrit with a friend, or take the back seat and let the AI fly.** The KR-67B and KRB-67B bring two-player crews to Nuclear Option. The pilot flies the aircraft while the **Weapon Systems Officer (WSO)** works from a dedicated rear cockpit. Both players share the same aircraft, sensor tracks and loadout.

**v0.1.2 pre-release** · Nuclear Option 0.34.6 · BepInEx 5 · Blueprinter 2.1.2

**[Download KR-67-Ifrit-Family.zip](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.2/KR-67-Ifrit-Family.zip)** All five new variants are included.

![The KRB-67B rear cockpit in flight, with the tactical display above the stores page and aircraft status at the top](images/krb-67b-wso.png)

*The WSO’s view aboard the KRB-67B. The upper MFD shows the tactical picture, the lower MFD shows the loadout, and the narrow screen keeps aircraft status in sight.*

## New in v0.1.2

- **WSO map** — In the KR-67B and KRB-67B, you can open the map and return to the rear cockpit without losing your seat or control of the displays. While you’re aboard, map clicks no longer switch you to a spectator camera or select a spawn base.
- **Airbrakes** — On the KRB-67A, KRB-67B and KR-67NG, pulling the throttle back to zero now deploys the airbrakes. Adding power retracts them unless you’re holding the manual brake. Manual input stays proportional.

## What can the WSO do?

While the pilot keeps the aircraft low over the water, the WSO can follow a contact on the tactical display, check what’s left on each station and call out a threat without asking the pilot to switch pages.

- **Sensors and targets** — Manage radar, browse the aircraft’s sensor tracks, and designate or clear a target for the crew.
- **Stores** — Check station status and ammunition, select a station, and release missiles or bombs from the shared loadout.
- **Countermeasures** — Manage flares, chaff and jamming when the aircraft carries the corresponding equipment.
- **Helmet display** — Look outside and keep track of the selected contact, flight data, missile warnings, sensor status and remaining stores.

The pilot retains flight control. If the WSO ejects, the pilot can keep flying. If the pilot ejects, both occupied seats launch. Each crew member gets a separate ejection message. If the aircraft is destroyed with both players aboard, the loss report lists both names together.

## Getting into the back seat

**Multiplayer** · Join the same team and open **KR-67A** in the aircraft selector. Both players choose the same **KR-67B** or **KRB-67B**. One selects **Pilot** and the other selects **WSO**. Once paired, the pilot chooses the loadout and clicks **Fly**. The WSO boards automatically.

Already airborne? The pilot can open the rear seat through **F8**. A teammate without an aircraft can use **Find a rear seat** to join.

**Single-player** · Pick either two-seater, choose **WSO** and click **Fly**. The game’s AI handles taxi, takeoff and flight. You get the same rear cockpit and systems. The AI can continue flying after you leave.

> **Multiplayer preview** — Use the same family version on the host and clients. Two local game instances completed crew pairing and flight tests. In earlier testing, a private Steam server authenticated one client and verified the seat queue. A full sortie with two players on separate computers still needs testing.

## Working the rear cockpit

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

## Six Ifrits in one selector

Open the **KR-67A** tile to choose an aircraft. Prices below use the base game’s 126 million Ifrit price.

| Aircraft | Configuration | Base price |
| --- | --- | ---: |
| **KR-67A** | Original single-seat Ifrit | 126 M |
| **KR-67B** | Tandem Ifrit with a dedicated WSO cockpit and extra pylons | 131 M |
| **KR-67NG** | Tailless wing, split control surfaces and thrust vectoring | 200 M |
| **KRB-67A** | Single-seat delta with four pairs of underwing pylons and wingtip stations | 145 M |
| **KRB-67B** | Delta wing with the tandem cockpit, WSO systems and additional pylons | 150 M |
| **KR-67U** | Remotely piloted Ifrit with an articulated seat-mounted camera | 126 M |

Both delta variants include **Quebra-Mar** and **Vigia** for BDF, and **Brasa Fria** and **Estepe** for PALA.

### KR-67U · Flying through a lost link

When interference interrupts the control link, the camera feed breaks up and the game’s combat AI takes over. You stay with the aircraft and regain control when the signal returns. The KR-67U ships in the main ZIP and works independently of FS-20 Vortex Family.

## Installation

1. Close Nuclear Option. Install **BepInEx 5** and **Blueprinter 2.1.2** separately.
2. If you used a test build, move older copies of `Kr67B`, `Krb67a`, `Kr67Ngad` and `Kr67U` outside the active plugins folder. Remove any standalone `Kr67Multicrew.dll` from that folder. Crew support is built in.
3. Import **KR-67-Ifrit-Family.zip** in NOMM and enable it once, or extract its **BepInEx** folder into the game directory for a manual install.
4. Start the game and open the **KR-67A** tile. You should see six choices. NOMM lists the package as **0.1.2**.

This community mod adapts Nuclear Option assets and was developed with AI assistance. See [credits and asset notices](NOTICES.md) for details.
