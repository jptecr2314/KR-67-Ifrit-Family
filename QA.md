# KR-67 Ifrit Family v0.1.11 checks

## WSO view in Cold Front

The test used the release ZIP on Steam build 27525286 with BepInEx 5.4.23.6 and Blueprinter 2.2.0. A private test plugin entered the rear camera through the mod's internal method during offline Free Flight - Heartland. An AI pilot flew each aircraft. The plugin checked for lit pixels in each instrument, saved cockpit views and recorded Unity logs. The test plugin is excluded from the download.

| Aircraft | View | Window | Rear displays lit | Render pass errors |
| --- | --- | --- | --- | --- |
| KR-67B | Bank and side view | 1920 × 1080 | 3/3 | 0 |
| KR-67B | Low altitude | 1280 × 720 | 3/3 | 0 |
| KR-67B, KRB-67B, KR-67-X2 | Airborne | 1920 × 1080 | 9/9 | 0 |

On v0.1.10 the KR-67B bank test produced 11 size mismatches and 11 failed render pass endings. Parts of the outside view went dark while the instruments stayed lit. The same test on v0.1.11 showed the terrain again. The shared display texture now fits inside the game window at the original 15:16 ratio. It uses 1005 × 1072 pixels at 1080p and 675 × 720 pixels at 720p, capped at 1920 × 2048.

## Scope

The installer changes Kr67B.dll, Krb67a.dll, README.md and meta.json. This check covers the rear view in D3D11. It does not test joining a live crew, switching resolutions in flight, other graphics APIs or long sessions. The previous [EKT flight, editor, Hyperion and damage tests](https://github.com/jptecr2314/KR-67-Ifrit-Family/blob/v0.1.10/QA.md) used an earlier game build.
