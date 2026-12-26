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

<details>
<summary>Compatibility and limits</summary>

The FS-20 Vortex Family and Mercator Family are optional refueling providers. The Ifrit uses a single left-side probe when both are present. Use matching versions on the host and all clients. Multiplayer compatibility for this release is unverified.

</details>

Jp.T

*AI tools assisted with development, artwork, testing and documentation. The cockpit image is an in-game capture.*
