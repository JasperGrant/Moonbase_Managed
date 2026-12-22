# Moonbase Managed for PICO

The astronaut's side of the game as a native Unity app for PICO OS 6. Mission Control stays in the browser, and both talk to the same game server (Cloudflare, or `npm start` on a laptop), which is unchanged.

**Status: not yet compiled in Unity.** It was written on a computer without Unity. What was checked instead is under [What has been checked](#what-has-been-checked). Expect the first build to need a fix or two; send the errors the script prints.

## Build it

On a Windows PC with:

- **Unity 6000.3 or newer**, from Unity Hub, with **Android Build Support** (with *OpenJDK* and *Android SDK & NDK Tools*). The project was written for 6000.3.25f1, the version PICO's own template uses. PICO's hackathon setup page asks for 6000.6; opening the project there upgrades it.
- **A Unity licence** signed in through the Hub.
- **Git**. Unity uses it to fetch the PICO Unity SDK.
- For the emulator or a headset: **Node.js**, then `npm install -g @picoxr/pico-cli`. PICO lists 16 GB of memory, a GTX 1060 with 8 GB and 32 GB of disk for the emulator.

```powershell
powershell -ExecutionPolicy Bypass -File unity\build.ps1
```

The APK is `unity\Builds\MoonbaseManaged.apk`. The first run imports everything, so it is much slower than later ones. If it fails, the script prints the errors and names the log.

In the editor instead: open the `unity` folder, switch to Android, then **Moonbase > 1. Set up the project** and **2. Build the APK**. Set-up makes the scene, the URP assets, the PICO loader and the player settings; commit what it makes (including the `.meta` files).

## Run it

Emulator:

```powershell
pico-cli emulator doctor
```
```powershell
pico-cli emulator install
```
```powershell
pico-cli emulator create --avd demo -y
```
```powershell
pico-cli emulator start --avd demo --watch -y
```
```powershell
powershell -ExecutionPolicy Bypass -File unity\build.ps1 -Install
```

A headset: turn on developer mode and USB debugging, plug it in, and run the last line. The emulator cannot tell you everything: controller rays, gestures and what each eye sees need a real headset.

**Your own server**, so that tests stay out of the public game (it has one room for everybody). On the laptop run `SOLO=1 npm start` (PowerShell: `$env:SOLO=1; npm start`), then build with `-Install -Server http://<laptop's address>:3000`. To go back to the public server, delete `/sdcard/Android/data/com.moonbasemanaged.astronaut/files/server.txt`.

**In the editor**, press Play with no headset: the mouse looks, WASD walks, space hops, C crouches, E takes or rides, Q puts down, F patches, G pulls the generator's cord, Tab is the radio, the wheel zooms, hold X for EXIT.

## Play a round

It takes two: the headset, and a browser for Mission Control.

1. On a laptop open the server's address (`https://moonbasemanagedfrom.earth`), choose **2 players**, and take the Mission Control seat (`/control`).
2. Start the app in the headset. Allow the microphone and hand tracking. You stand in the hall by the status board.
3. On the laptop call the astronaut **GO** and ready yourself. The countdown starts.

| | Controllers | Bare hands |
|---|---|---|
| Walk, turn, hop | left stick, right stick, A | pinch the ground to go there; left pinch and drag to turn |
| Take, hold, let go | trigger or grip | pinch |
| Radio | left trigger, or raise the cuff to read it | left hand to the helmet, or raise the cuff |
| Zoom | (none) | pinch with both hands and pull apart |
| Leave | hold EXIT on the cuff for 0.6 s | the same |

## What has been checked

- The game's rules, network link and sound code were compiled with .NET and run against a real local server.
- All the C# compiles against hand-written stand-ins for the Unity and PICO APIs. That finds mistakes in this code, not differences from the real APIs.
- The whole app was run on a working stand-in for Unity's transforms, input and models, with a robot playing against a real local server: every repair, all six places the hull can crack, the airlocks, drilling and banking a sample, riding the Hauler, the generator, a blackout, meteors, the radio, the debrief, controllers, bare hands and the desk.
- Pictures were drawn from that run with the game's own lighting code and looked at: the hall, the cuff, the Moon, the habitat, the rover, the panels, the scope, the window and the boards.
- Every shader variant compiles with Microsoft's HLSL compiler against stand-ins for URP's functions.

**Not checked:** a Unity build, anything on PICO OS or its emulator, real physics (how thrown tools bounce), real audio, shadows, what each eye sees, and the frame rate. The Moon is about 780 draws before Unity leaves out what is behind you; if a headset stutters, look there first.

## How it is put together

| | |
|---|---|
| `Assets/Moonbase/Scripts/Core` | the link to the server, the game state, room and terrain, sound made from tones. No Unity in it. |
| `Scripts/Game` | the body, hands, tools, repairs, airlocks, drill, rocks, radio, and `App.cs`, which runs it all |
| `Scripts/View` | models, materials, pictures, the cuff, boards, lights, windows |
| `Editor` | the model importer, and set-up and build (`Build.cs`) |
| `Resources` | everything exported from the web client: models (`.moonglb`), picture sheets, `game.json`, terrain |
| `Tools~/export` | the exporter. Run it again when the web client's look or numbers change: `node unity/Tools~/export/server.mjs`, then open `http://127.0.0.1:3939/page.html` |

Unity's x is the web page's x negated; `Place.cs` is the only place that knows. The hall stands 600 m above the Moon, and the camera draws one or the other.

**Music:** the web game's theme is not in the app, because the repository does not say who owns it. If you have the rights, put it at `Assets/Moonbase/Resources/Audio/theme.ogg` and it plays.
