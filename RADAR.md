# Ifrit radar signatures

The 0.1.18.1 local build uses the stock KR-67A definition as its clean reference. These are relative gameplay factors. The physical-optics study approximated the exterior as conducting surfaces. It does not measure actual aircraft or model coatings, ducts or all multiple reflections.

For a single game value, take each 360-degree median in dBsm, subtract the KR-67A median at the same frequency, then average both differences in dB. The linear factor equals 10 raised to that average divided by 10. The table contains the inputs from the study's Volta rows. U and Z use the A exterior.

| Airframe | 3 GHz | 10 GHz | Geometry factor |
| --- | ---: | ---: | ---: |
| KR-67A, U, Z | -6.858590 | -9.320806 | 1 |
| KR-67B, KR-67E | -6.170832 | -7.390138 | 1.35183 |
| KRB-67A | -6.074092 | -7.916487 | 1.28659 |
| KRB-67B | -5.268906 | -6.573364 | 1.64762 |
| KR-67NG | -4.620268 | -6.920273 | 1.70586 |
| KR-67EKT | -3.491973 | -5.089492 | 2.39826 |
| KR-67-X2 folded | -4.768060 | -6.894817 | 1.68200 |
| KR-67-X2 halfway | -4.287675 | -5.539120 | 2.07793 |
| KR-67-X2 extended | -3.854008 | -6.149507 | 2.03608 |

The table above records the study inputs. Gameplay uses the rounded clean values below, scaled by the loaded KR-67A radarSize divided by its stock 0.0015. The NG uses a nominal uncoated 0.0025 and retains 40% after its simulated coating. The X2 uses 0.0030 at full extension to preserve the small peak at half travel. No rounding is applied to intermediate positions, racks or weapons.

| Airframe | Clean RCS |
| --- | ---: |
| KR-67NG | 0.0010 |
| KR-67A, U, Z | 0.0015 |
| KRB-67A | 0.0019 |
| KR-67B, KR-67E | 0.0020 |
| KRB-67B | 0.0025 |
| KR-67EKT | 0.0036 |
| KR-67-X2 folded / halfway / extended | 0.0025 / 0.0031 / 0.0030 |

X2 spawns folded. Each instance samples mean sweep across attached wings after the actuators run. Two smoothstep intervals preserve the three samples without overshoot. A surviving wing drives the curve if the other separates. When neither remains, the component stops updating. There is no damage-specific signature estimate. Native mount and store contributions remain additive. Only the airframe component changes with sweep.
