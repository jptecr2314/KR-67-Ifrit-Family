**Take the back seat with a friend or let the AI fly while you work the radar, weapons and countermeasures.** The KR-67B, KRB-67B and KR-67-X2 each have a dedicated WSO station with three displays.

[**Download all eight variants**](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.13/KR-67-Ifrit-Family.zip) · [Aircraft and crew guide](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.13/README.md)

![KRB-67B rear cockpit with tactical, stores and aircraft status displays](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.13/images/krb-67b-wso.png)

## Choose your Ifrits with F1

Want a mission with just the original **KR-67A** and the two-seat **KR-67B**? Press **F1**, select **A only**, then turn **KR-67B** back on. **Show all** brings the full family back. With BepInEx Configuration Manager installed, use **KR-67 Ifrit Family → Variants** to toggle each aircraft instead.

The game remembers your choices. In single-player or when you host, automatic AI deployment also uses your list. Aircraft already in the air and units placed by the mission designer stay in place. Each player keeps their own selector preferences.

## Air-to-air refueling

The original Ifrit and all eight variants now share a retractable probe behind a small door on the left side of the nose. Bring a friendly FS-20 buddy tanker or, in single-player, a KC-75 from the Mercator Family. Hold **REFUEL** and select **Request Refueling** to get a basket assignment. Both tanker mods are optional.

## Handling and installation

- The **EKT** and **X2** canards now move differentially to help with roll. This works with the X2 wings extended or tucked in.
- Each plugin now carries its own resources. This fixes a manual installation issue where copying only the DLLs left just the A and U in the selector.
- Install BepInEx 5 and Blueprinter separately. Use Blueprinter 2.2.1 for the tested setup. Move old manual plugin copies out of the active folder, then import the install ZIP in NOMM or extract its BepInEx folder into Nuclear Option. Keep all four plugins together. Use matching versions across multiplayer peers.

<details>
<summary>Tests and known limitations</summary>

Tested offline on Cold Front build 27560655 with BepInEx 5.4.23.6 and Blueprinter 2.2.1. The selector tests exercised all eight switches, restoring all models, switching from a hidden B to the A and reopening with A+B saved alongside FS-20. They invoked the panel handler directly and checked the AI candidate list. Physical F1 input, Configuration Manager, a full AI sortie and multiplayer refueling remain unverified.

The offline selector test passed with all four release DLLs. The restart test used development builds of the tandem and delta plugins alongside FS-20. That separate test logged a null reference while the game closed the aircraft menu on shutdown. Its cause is still open.

The ZIP retains the r4 label in its README to keep the tested package byte-for-byte identical. Its distribution version is 0.1.13.

[Detailed test notes](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.13/QA.md) · [Credits and AI disclosure](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.13/NOTICES.md)

</details>