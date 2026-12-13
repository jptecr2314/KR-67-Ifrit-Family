# KR-67 Ifrit Family v0.1.2 test notes

The four release DLLs match the SHA-256 hashes of the binaries tested in Nuclear Option 0.34.6. The following results come from those local sessions. [Measurements and hashes](qa.json) include comparisons with v0.1.1.

## Rear seat and map

| Aircraft | Two local instances over UDP | Offline with AI pilot |
| --- | ---: | ---: |
| KR-67B | 341 checks | 76 checks |
| KRB-67B | 224 checks | 76 checks |

Each session covered three map cycles, including a camera jump request. The WSO kept the same seat, view and input focus. The rear view also recovered after a forced camera change. The tests checked mapped keyboard controls in both modes and 25 pointer hits per cockpit over UDP. The KR-67B UDP session also covered rear-seat ejection and reboarding.

Two separate PCs over Steam and internet latency remain untested.

## Airbrakes in flight

| Aircraft | Zero throttle | Power restored | Half manual input |
| --- | ---: | ---: | ---: |
| KRB-67A | 25° | 0° | 12.5° |
| KRB-67B | 25° | 0° | 12.5° |
| KR-67NG | 45° | 0° | 22.5° |

Angles are actuator readings. The first two columns used no manual brake input. On v0.1.1 all three aircraft kept their airbrakes closed at zero throttle. With the fix, the panels moved and the aircraft slowed during the same test interval.
