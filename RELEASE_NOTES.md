# KR-67 Ifrit Family v0.1.9 · Cold Front

**KR-67NG wing damage** — Destroyed outer panels and tips now separate independently on either side. The aileron and outer slat no longer hold a severed section in place. A detached panel moving parallel to the aircraft now registers as lost. Partial damage still leaves the panel attached.

[Download all eight variants](https://github.com/jptecr2314/KR-67-Ifrit-Family/releases/download/v0.1.9/KR-67-Ifrit-Family.zip). Replace the previous family package in NOMM or install the included BepInEx folder manually. Keep both ends of a multiplayer session on the same version. Install BepInEx and Blueprinter separately.

## Tested setup

Nuclear Option 0.35 Cold Front, Steam build 27516728, BepInEx 5.4.23.6 and Blueprinter 2.2.0. The Mission Editor retained all eight variants and the original Ifrit through save, reload, flight and restart. The X2 spawned folded at all three eligible Hyperion positions. Local impact tests covered both tips and both outer panels on the NG and X2.

## Limits

- Unarmed EKT AI can lose considerable speed. All four EKT aircraft stayed active in the isolated 24-second Heartland check. A separate multi-mod test lost three of four after the mission failed to load and the game fell back to a default scenario. All four stayed active when Heartland loaded correctly. Cause remains open.
- X2 crew reconnection was tested over local UDP on the preceding build 27504219. Two-PC Steam play and replication of NG wing damage remain unverified.
- The NG can briefly counter-roll after reversing input. Allow the Z a stabilized final approach, especially after high thrust.

Flight tuning and X2 carrier geometry are unchanged in this release. See [QA](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.9/QA.md) for conditions and scope.
