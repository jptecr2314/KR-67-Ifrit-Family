**Fly the Ifrit with a friend, or take the back seat and let the AI fly.**

As the **Weapon Systems Officer (WSO)**, you can track a contact on the upper display, select a missile on the lower one and fire while your pilot keeps the aircraft low over the water. A third screen keeps aircraft status in view. You can also manage radar, bombs, jamming and countermeasures from the rear cockpit.

[**Download all eight variants**](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.11/KR-67-Ifrit-Family.zip) · [Crew controls and aircraft guide](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.11/README.md)

![KRB-67B rear cockpit with tactical, stores and aircraft status displays](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.11/images/krb-67b-wso.png)

## What changed in v0.1.11

**The WSO can see the terrain through a turn again.** On the **KR-67B**, **KRB-67B** and **KR-67-X2**, the sky and ground could go dark or smear across the canopy while all three instruments stayed lit. The rear displays now adjust their internal resolution to fit your game window. Their layout and controls stay the same.

## Take the back seat

Open **KR-67A** in the aircraft selector and pick the **KR-67B**, **KRB-67B** or **KR-67-X2**.

- **Multiplayer** — Join the same team, pick the same aircraft and choose **Pilot** and **WSO**. The pilot selects the loadout and clicks **Fly**.
- **Single-player** — Choose **WSO** and click **Fly**. The AI handles taxi, takeoff and flight.
- **In the cockpit** — Hold **Alt** to use the controls. Left-click a display tab, scroll to change pages or right-click to go back.

The other five variants include the tailless **KR-67NG**, delta-wing **KRB-67A**, remotely piloted **KR-67U**, forward-swept **KR-67EKT** and high-speed **KR-67Z**.

## Installation

Tested on **Nuclear Option 0.35 Cold Front** with **BepInEx 5.4.23.6** and **Blueprinter 2.2.0**. Install both dependencies separately. Replace the previous family package in NOMM or follow the [manual installation steps](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.11/README.md#installation). Use the same package on the host and all clients.

<details>
<summary>Test results and known limitations</summary>

In the KR-67B bank test, the previous version logged 22 rendering errors. With this update the terrain stayed visible and the same test logged zero. We also checked all three rear displays on each two-seater at 1080p and the KR-67B at 720p. Smaller windows use fewer pixels for the instruments.

These were offline flights with an AI pilot on Steam build 27525286 using D3D11. Live multiplayer and resolution changes in flight were outside this check.

- X2 crew reconnection was tested over local UDP on build 27504219. Two-PC Steam play and replication of NG damage remain unverified.
- The NG can briefly counter-roll after reversing input. Allow the Z a stabilized final approach, especially after high thrust.

[Full test notes](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.11/QA.md)

</details>
