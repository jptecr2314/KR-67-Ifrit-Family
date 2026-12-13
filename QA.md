# KR-67 Ifrit Family v0.1.5 · Test notes

The tests used Nuclear Option 0.34.6, BepInEx 5 and Blueprinter 2.1.2 in an isolated installation. All four family plugins were loaded together. [Measurements and SHA-256 hashes](qa.json) identify the package and the individual DLLs.

## Pilot and WSO

| Aircraft | Two local instances over UDP | Offline with an AI pilot |
| --- | ---: | ---: |
| KR-67B | 341 checks | 77 checks |
| KRB-67B | 224 checks | 77 checks |
| KR-67-X2 | 286 checks | 91 checks |

Each session checked mapped display input and three map cycles, including a camera jump request. The WSO kept the same seat, view and focus, and recovered the rear view after a forced camera change. Each UDP session also covered 25 pointer hits and cursor restoration. In all three offline sessions the aircraft became airborne with an AI pilot and a human in the WSO seat. The selector showed the original Ifrit and all eight variants.

## Flight checks

Each aircraft started separately over Heartland at 3,200 m and 326 m/s with 55% fuel and empty stations. After a short settling period, the test requested each of the three LOD slots for 1.5 seconds, checked that the local player kept the aircraft, sampled speed and radar altitude, and measured travel in global coordinates.

The stock Ifrit, U and Z have two populated levels and an empty last slot in the main LOD group. The test compares that slot against the stock prefab. Renderer counts describe the model data, not the final image on screen.

## Paint and package

The X2 and EKT paint checks used the same eight body and wing color maps and the same Krb67a.dll as this release. Earlier visual checks cycled BDF to PALA and back at all three levels of detail. The release ZIP was checked against the test profiles, and the four DLLs were rebuilt from the exported sources for comparison.

These short flights do not establish performance across the full flight envelope. Online flight with two PCs over Steam, internet latency, campaign progression and carrier operations remain unverified for this build.
