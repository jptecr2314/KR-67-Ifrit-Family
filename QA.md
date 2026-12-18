# Cold Front test coverage

Nuclear Option 0.35, build 27462665. The checks below were run in isolated game profiles. The [package hashes](qa.json) identify the distributed build.

## Hotfix 27504219

The four distributed DLLs were checked against the updated game assemblies. All direct game and Unity references resolved. A comparison of removed and changed member signatures found no matching names among the plugins’ string literals. The family has no game assembly hash lock. This is a static compatibility check. The in-game results below were recorded on build 27462665.

## WSO and displays

Local UDP tests on Cold Front used a pilot and successive client processes on the same host. After the first WSO disconnected, a new operator joined the same aircraft and received the correct radar state. The pilot retained control. The X2 test also covered joining with the wings folded. These checks preceded the roll and startup title updates. Steam sessions across two machines remain unverified.

The final MFD update changed only Kr67Ngad.dll among the plugin files. The native game startup check confirmed JPTSA_OS and .jprfl on all eight variants. The base Ifrit retained KRMKA_OS and .kprfl.

## Hyperion

The X2 spawned folded in all three available carrier bays. The moving colliders stayed folded until taxi clearance. Opening began 13.21â€“13.26 m from the starting point. All three runs ended stopped on the deck with all wheels supported and no monitored parts lost. These checks covered spawn and taxi only.

## Roll

Free Flight, Heartland, flight assist enabled, clean airframe, 55% fuel. Each run used one second of right input, one second neutral, one second left and another second neutral. Numbers are mean absolute rotation in degrees during each full-stick interval, measured around the aircraftâ€™s longitudinal axis. Speeds are approximate.

| Aircraft | 570 km/h | 820 km/h | 1,320 km/h |
| --- | ---: | ---: | ---: |
| Stock KR-67A | 71 | 113 | 200 |
| KR-67-X2 | 54 | 91 | 203 |
| KR-67EKT | 46 | 77 | 128 |
| KR-67NG | 63 | 94 | 154 |

The X2 was folded in the fastest case and open in the other two. The NG showed up to 18Â°/s of corrective motion one second after centering at the lowest test speed. Loaded handling and catapult launches were outside these checks.
