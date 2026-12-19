**Fly the Ifrit with a friend, or take the back seat and let the AI fly.**

As the **Weapon Systems Officer (WSO)**, you can track a contact on the upper display, select a missile on the lower one and fire while your pilot keeps the aircraft low over the water. A third screen keeps aircraft status in view. You can also manage radar, bombs, jamming and countermeasures from the rear cockpit.

[**Download all eight variants**](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.10/KR-67-Ifrit-Family.zip) · [Crew controls and aircraft guide](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.10/README.md)

![KRB-67B rear cockpit with tactical, stores and aircraft status displays](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.10/images/krb-67b-wso.png)

## What changed in v0.1.10

**KR-67EKT AI flight fix.** An AI pilot could pitch up suddenly, lose speed and eject while the aircraft was still intact. In simplified flight, the game was applying lift in the wrong places on the wings, canards, flaps and ailerons. The EKT now uses the correct points in that mode while keeping the original full-physics controls.

## Take the back seat

Open **KR-67A** in the aircraft selector and pick the **KR-67B**, **KRB-67B** or **KR-67-X2**.

- **Multiplayer** — Join the same team, pick the same aircraft and choose **Pilot** and **WSO**. The pilot selects the loadout and clicks **Fly**.
- **Single-player** — Choose **WSO** and click **Fly**. The AI handles taxi, takeoff and flight.
- **In the cockpit** — Hold **Alt** to use the controls. Left-click a display tab, scroll to change pages or right-click to go back.

The other five variants include the tailless **KR-67NG**, delta-wing **KRB-67A**, remotely piloted **KR-67U**, forward-swept **KR-67EKT** and high-speed **KR-67Z**.

## Installation

Tested on **Nuclear Option 0.35 Cold Front** with **BepInEx 5.4.23.6** and **Blueprinter 2.2.0**. Install both dependencies separately. Replace the previous family package in NOMM or follow the [manual installation steps](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.10/README.md#installation). Use the same package on the host and all clients.

<details>
<summary>Test results and known limitations</summary>

All eight unarmed EKT aircraft stayed active across two 36-second Heartland runs on Steam build 27516728. In the same test on v0.1.9, six of eight EKT pilots ejected. Both runs used 45% fuel and initial speeds of 155 and 220 m/s. The EKT and stock Ifrit traded starting positions in the second run. One of eight stock Ifrit pilots also ejected. The fix is specific to the EKT. These short flights do not cover every AI maneuver or mission.

The armed EKT also flew under AI and player control in Mission Editor tests. All eight variants and the original Ifrit appeared after reloading and restarting the mission. The X2 started folded at all three eligible Hyperion positions. The NG and X2 passed eight localized wing damage checks.

- X2 crew reconnection was tested over local UDP on build 27504219. Two-PC Steam play and replication of NG damage remain unverified.
- The NG can briefly counter-roll after reversing input. Allow the Z a stabilized final approach, especially after high thrust.

[Full test notes](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.10/QA.md)

</details>
