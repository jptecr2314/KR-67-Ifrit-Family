**Take the back seat with a friend or let the AI fly while you work the radar, weapons and countermeasures.** The KR-67B, KRB-67B and KR-67-X2 each have a dedicated WSO station with three displays.

[**Download all eight variants**](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.14/KR-67-Ifrit-Family.zip) · [Aircraft and crew guide](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.14/README.md)

![KRB-67B rear cockpit with tactical, stores and aircraft status displays](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.14/images/krb-67b-wso.png)

## Know how many flares you have left

The pilot’s Tac Screen now checks the dispenser after it fires, so a burst no longer leaves the old number on screen. The WSO’s **SYS** page shows the number of flares remaining. A missing dispenser appears as two dashes. This fixes the misleading **0%** indication with a full dispenser.

## Three wing stations per side

The **KR-67EKT** and **KR-67-X2** have three pairs of wing pylons. Look for **Inner Wing Pylons**, **Middle Wing Pylons** and **Outer Wing Pylons** in the loadout menu. On the X2, use Nuclear Option’s swing-wing controls to choose an intermediate angle or return to automatic sweep. The pilot controls the wings.

## Installation

Replace the previous family package in NOMM or merge the included BepInEx folder into your game directory. Install BepInEx and Blueprinter separately. Use the same version on both ends of a multiplayer session.

<details>
<summary>Tested setup and limits</summary>

Nuclear Option 0.35.4 (Steam build 27635720), BepInEx 5.4.23.6 and Blueprinter 2.2.2. On both the KR-67B and KRB-67B, the pilot’s readout matched the dispenser at 72, 70 and 68 flares without a forced refresh. On the X2, a pilot and WSO connected over local UDP, tested radar, map, wing sweep, ammunition and rearming, then reconnected to the same aircraft. The rear SYS display reported 72 flares instead of 0%.

In two further runs, the pilot dispensed two flares and the WSO saw 72 → 70. After rearming and reconnecting, both stations showed 72. These are instrumented local checks, not a two-PC Steam test.

**Known game issue** — Wait until the mission has loaded before opening the map when reconnecting. With this mod absent, opening the map during terrain loading reproduced the same GridLabels and VirtualMFD errors seen in the earlier X2 run. No global map controls were changed.

</details>
