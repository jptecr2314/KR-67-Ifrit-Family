# KR-67 Ifrit Family 0.1.13

## Variant selector on build 27560655

An offline run in Free Flight - Heartland used the four DLLs from the release archive. Each hash matched qa.json. The selector opened with the original and all eight variants. The probe tested eight individual switches, A only, A+B, Show all, switching away from a newly hidden B and navigation between visible tiles. The UI and AI candidate lists agreed. The game exited normally with no exceptions logged in the game or BepInEx logs.

The probe invoked the F1 handler directly, sent pointer events after layout, verified the deployment patch and called its filter. The physical key, Configuration Manager interface, AI sortie and multiplayer were not tested here. An earlier synthetic click in the same frame as reopening missed before layout. A separate test with FS-20 and development builds of the tandem and delta plugins restored A+B but logged a null reference in AircraftSelectionMenu.OnDestroy during automated shutdown. Its cause is unknown.

## Earlier r3 results

### Installing the four plugins

On Steam build 27525286 with Blueprinter 2.2.1, installing only the four v0.1.12 DLLs reproduced the report. Only the KR-67A and KR-67U registered. The log showed missing tandem.parts, krb67a.parts and planform.csv. The complete older package still works in the comparison runs.

On build 27560655, the four r3 DLLs in one folder registered all eight variants alongside the original. Each aircraft spawned in a private Free Flight - Heartland session and remained active at the five-second sample. The inventory test opened each entry and compared its preview and loadout slots. All 32 resources matched the v0.1.12 input hashes after decoding.

## Flight and crew

The EKT and X2 now use the remaining canard travel for differential roll. In scripted reversals both surfaces responded in opposite directions, then returned to nearly equal angles. Compare the r3 and reference traces in qa.json for the two X2 sweep positions and the EKT. The roll probes wrote extensionless JSONL. The follow-up console commands looked for .txt files and failed after the game had exited. Both complete traces end in done=true.

On the KR-67B, KRB-67B and X2 the offline WSO selector boarded the rear seat with an AI pilot in taxi state. All three display regions contained graphics at 1280 by 720. On the X2 and KRB-67B, opening the map, requesting a spectator jump and reopening the map preserved the seat and cockpit camera. This checks display content and camera ownership only. It cannot rule out every black-screen report.

The X2 spawned folded at all three eligible Hyperion positions. The first movement of the wings occurred 13.21 to 13.27 m from the launch point. Each aircraft stopped on three wheels without losing a part.

## Limits

The probes used BepInEx 5.4.23.6, Blueprinter 2.2.1 and local instrumentation. No live multiplayer, third-party conflicts, human-operated refueling, NOMM import, or exhaustive livery and performance checks in this run. The optional refueling logic is carried over from the left-side bay revision. The pilot retains control of jamming. An empty rear seat does not add an automated WSO. The Z cuts engine output at 58 km, so momentum can still carry it higher.
