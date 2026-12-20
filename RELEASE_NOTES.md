**Fly the Ifrit with a friend, or take the back seat and let the AI fly.**

As the **Weapon Systems Officer (WSO)**, you can track a contact on the upper display, select a missile on the lower one and fire while your pilot keeps the aircraft low over the water. A third screen keeps aircraft status in view. You can also manage radar, bombs, jamming and countermeasures from the rear cockpit.

[**Download all eight variants**](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.12/KR-67-Ifrit-Family.zip) · [Crew controls and aircraft guide](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.12/README.md)

![KRB-67B rear cockpit with tactical, stores and aircraft status displays](https://raw.githubusercontent.com/jptecr2314/KR-67-Ifrit-Family/v0.1.12/images/krb-67b-wso.png)

## What changed in v0.1.12

**A smaller download and less work when the family loads.** The ZIP is now 41.8 MB, down from 70.7 MB. The KRB-67A and KRB-67B share wing meshes. Extra paint schemes load when selected and can be released after 15 seconds out of use.

The family now builds its variants from the Ifrit and launchers in your installed game. **Move the four old plugin folders out of BepInEx/plugins before upgrading** so files from earlier versions are left behind. Keep the new folders together.

## Take the back seat

Open **KR-67A** in the aircraft selector and pick the **KR-67B**, **KRB-67B** or **KR-67-X2**.

- **Multiplayer** — Join the same team, pick the same aircraft and choose **Pilot** and **WSO**. The pilot selects the loadout and clicks **Fly**.
- **Single-player** — Choose **WSO** and click **Fly**. The AI handles taxi, takeoff and flight.
- **In the cockpit** — Hold **Alt** to use the controls. Left-click a display tab, scroll to change pages or right-click to go back.

The other five variants include the tailless **KR-67NG**, delta-wing **KRB-67A**, remotely piloted **KR-67U**, forward-swept **KR-67EKT** and high-speed **KR-67Z**.

## Installation

Use [KR-67-Ifrit-Family.zip](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.12/KR-67-Ifrit-Family.zip) for all eight variants. Import it in NOMM or follow the [manual installation guide](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.12/README.md#installation). Install BepInEx 5 and Blueprinter 2.2.0 separately. Keep the host and all clients on the same family version. The graphics device must support BC7 and mesh readback.

<details>
<summary>Test results and known limitations</summary>

Tested on Nuclear Option 0.35.2 Cold Front, Steam build 27525286, Windows D3D11, BepInEx 5.4.23.6 and Blueprinter 2.2.0. In one comparison the six timed registration calls totaled 1.37 seconds, down from 3.88. Peak sampled game memory dropped by about 494 MiB. Results vary by PC and mission.

All eight variants passed local multiplayer join and reconnect checks. The three two-seaters retained the pilot and restored the rear displays, radar control and map focus. These were automated tests on a single PC. Steam play across two PCs and extended multiplayer combat remain unverified.

- The NG can briefly counter-roll after reversing input. Allow the Z a stabilized final approach, especially after high thrust.
- The enclosed README says “local candidate” because this is the exact tested rc5 ZIP.

[Full test notes](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.12/QA.md) · [Credits and AI disclosure](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.12/NOTICES.md)

</details>
