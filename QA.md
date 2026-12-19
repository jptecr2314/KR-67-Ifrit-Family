# KR-67 Ifrit Family v0.1.9 checks

## Cold Front build 27516728

The release uses the same installer tested on build 27504219. The four plugins rebuilt against the new game assemblies matched the shipped binaries. The isolated game profile used BepInEx 5.4.23.6, Blueprinter 2.2.0, this family and private measurement plugins.

- Mission Editor. A scripted editor session placed the KR-67B, KRB-67A, KRB-67B, NG, X2, EKT, U, Z and stock Ifrit. A new process reloaded the mission, played it and restarted it. All nine identities and their saved settings survived. The player flew the NG. The armed EKT started at 210 m/s and was active at 13 seconds and after restart. These were short flight samples.
- Hyperion. The X2 spawned folded in R1, R2 and R3. Automatic opening began after 13.18–13.23 m of taxi. This check ended before catapult launch.
- Damage. On fresh aircraft, a direct in-game impact on each outer panel and tip left it attached at 65 HP. A destructive follow-up registered separation on the hit side within the first one-second sample in all eight NG and X2 cases.
- EKT AI. In Free Flight - Heartland, four unarmed EKT and four stock Ifrit aircraft started at 155 or 210 m/s with 45% fuel under simplified physics. All stayed active for 24 seconds with no detached parts. One EKT slowed to 53.21 m/s. A separate mixed-package run at 155 and 220 m/s showed three disabled EKT after a mission load failure. Repeating with the correct mission kept all eight aircraft active for 32 seconds, with minima of 39.78 m/s for EKT and 49.72 m/s for stock. These observations do not establish the cause or guarantee stable AI in other missions.

## Earlier evidence on build 27504219

The same package passed the nine-aircraft editor cycle, eight local damage cases and X2 crew join and reconnect over UDP on one computer (168 checks). An earlier candidate covered KR-67U operator handoff and re-entry. Two-machine Steam play, network replication of NG damage and every controller binding remain unverified.

Roll reversals on the NG still have a transient correction. The Z can overrun on a short final with the engines initially at full RPM. On a longer stabilized approach, measured ground rolls were 626 m for the Z and 621 m for the donor. Runway requirements depend on the approach and load.
