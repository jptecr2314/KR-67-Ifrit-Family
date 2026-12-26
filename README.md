# KR-67 Ifrit Family 0.1.15

**Fly the Ifrit with a second crew member, or take the back seat while an AI pilot flies.** On the KR-67B, KRB-67B and KR-67-X2, the weapons systems officer can track contacts, designate targets, manage countermeasures and fire from the same loadout as the pilot.

![KRB-67B rear cockpit with tactical and stores displays](images/krb-67b-wso.png)

## What's new in 0.1.15

**Shared faction stock is on by default.** The KR-67A and its eight variants draw from one pool per faction. If your faction has two KR-67As and three KR-67Bs, the selector shows five aircraft available across the family. Taking one X2 leaves four. Each variant keeps its own price, and purchased or reserved aircraft stay with the model you chose.

Open **F1 → Faction aircraft stock** and choose **Separate** to use individual inventories. With BepInEx Configuration Manager, use **Inventory → Shared airframe stock**. The host sets the stock mode for the session.

## How to fly

- Open **KR-67A** in the aircraft selector. Use **F1** to choose which variants appear.
- For solo WSO play, choose a two-seater, select **WSO** and click **Fly**. Hold **Alt** to interact with the rear displays.
- For a two-player crew, choose **Pilot** and **WSO** on the same aircraft. The pilot selects the loadout and clicks **Fly**. **F8** opens the crew panel by default.

## Installation

Use Nuclear Option **0.35 Cold Front**, BepInEx **5** and Blueprinter **2.2.0 or newer**. Blueprinter **2.2.2** is recommended. Install the dependencies separately.

Close the game. In NOMM, update the existing **KR-67 Ifrit Family** entry or import **KR-67-Ifrit-Family.zip** and enable it once. For manual installation, extract the **BepInEx** folder into the game directory. Keep all four plugins together and remove duplicate manual installations from the active plugins folder.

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
| Left-click | Select a screen tab or press the matching key on its frame. |
| Mouse wheel | Change pages over a tab or either right-console dial. |
| Right-click | Go back. |
| Left thumb pad | Move between displays and tabs. Press the center to confirm. |
| Release **Alt** | Return to free look and the game’s mapped keyboard controls. |
| **F8** by default | Open the crew panel for seat management and WSO actions. Choose **Focus MFDs** to return to the displays. |

The pilot retains flight control. If the WSO ejects, the pilot can continue flying. If the pilot ejects, both occupied seats eject. Once airborne, the pilot can open the rear seat through **F8**. A teammate without an aircraft can select **Find a rear seat**.

## Air-to-air refueling

The original Ifrit and all eight variants can use a retractable probe on the left side of the nose. For buddy refueling, equip a friendly FS-20 with the paired refueling pods. For tanker support, include a friendly KC-75 in the mission. Hold **REFUEL** in the radial menu to access the commands.

## Compatibility

The FS-20 Vortex Family and Mercator Family are optional refueling providers. The Ifrit uses a single left-side probe when both are present. Use matching versions on the host and all clients. Multiplayer compatibility for this release is unverified.

See [credits and asset notices](NOTICES.md) for licensing and AI assistance.

Jp.T
