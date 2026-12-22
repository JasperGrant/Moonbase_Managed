# Build with AI: PICO Space Program. Entry checklist

From the [rules](https://pico-space-program.devpost.com/rules) as read on December 22, 2026. They can change: read them again before submitting.

**Deadline: February 1, 2027, 12:00 pm Pacific.**

## Where this entry fits

The game existed before the hackathon opened on November 18, 2026 (first commit November 13), so this is a port, and the entry must say what was made during the hackathon.

| Prize | |
|---|---|
| Best XR Game Port | **yes**, the natural home |
| Best Use of Agentic Workflow | yes; the video must also show how the AI agent was used |
| Unity Honorable Mentions | yes |
| Most Viral | yes |
| University Cup | only if every member is a university student or researcher, 18 or over |
| Unity Track Best and Runner-Up | **no**: not for existing projects |
| Best Use of Frontier Models | **no**: the game itself has no AI model in it |

One entrant can win at most two prizes.

## Must have

| | State |
|---|---|
| Built for PICO OS 6 with the current PICO Unity SDK (not the old Integration SDK) | written; **not yet built** |
| An APK the judges can install from a link, unchanged until the winners are announced | **to do**: build it, then attach it to a GitHub release |
| How to test it | below; try it once on the emulator |
| A public YouTube video under 3 minutes, showing it on PICO or the official emulator | **to do** |
| An English description | drafted below |
| PICO developer account, and joined the Discord | **to do**, each entrant |
| 18 or over, in an eligible country | **check** |
| For the headset prizes: a public repository with source, build steps and the licence showing | MIT licence is in; merge or publish this branch |

## Content

| | State |
|---|---|
| Music | the theme is left out: nothing says who owns it. **Find out before it goes in the app or the video** |
| NASA names, flags and insignia | painted out of the habitat's texture in the export. Look over the suit and tools once more on a headset |
| NASA models and Moon data | sources are in `docs/ASSETS.md`. Say in the entry that NASA does not endorse it |
| Fonts | Courier Prime and Michroma, both under the SIL Open Font License (texts in `client/fonts/`) |
| Real people | none |

## The biggest risk: judges playing alone

The game needs somebody at Mission Control, and the public server has a single room. A judge on their own can still see all of it with the headset on and a browser open at `/control` in the 2-player game, but has to be told so. Also, two judges at once would meet in the same room. Before submitting, consider a practice mode in which the app plays Mission Control's part, and separate rooms.

## Testing instructions (draft)

> You need the APK and any computer with a browser. The game is for two people; one person can play both.
> 1. On the computer open https://moonbasemanagedfrom.earth, choose **2 players**, and take the Mission Control seat.
> 2. Install and start the app: `pico-cli app install MoonbaseManaged.apk -r -g`, then `pico-cli app launch com.moonbasemanaged.astronaut`. Allow the microphone and hand tracking.
> 3. On the computer call the astronaut GO and ready yourself. The mission starts after the countdown and lasts six minutes.
> 4. In the headset: the left stick walks, the right stick turns, the trigger or grip takes things, the left trigger is the radio. Walk into an airlock and wait to go outside. Mission Control sees what is broken and where the samples are; tell the astronaut.
> 5. To leave, hold the red EXIT button on the left wrist.

## Description (draft: correct it, it speaks for you)

> **Moonbase Managed** is a co-op game about talking. One astronaut in a PICO headset has the hands; Mission Control, in a browser, has the information. The astronaut sees a dead solar panel or hears air hissing, but only Mission Control's 1960s consoles say what broke and what is needed. They have one push-to-talk radio, six minutes, and a manifest of Moon rocks to bring home.
>
> **What was ported.** The game began as a WebXR page before the hackathon. During the hackathon we rebuilt the astronaut's side as a native Unity app for PICO OS 6: hands and controllers, tools with lunar physics, airlocks, windows and a scope drawn by a second camera, the wrist cuff, the radio, sound made from tones as it plays, and our own model importer and shaders. The Cloudflare server and Mission Control's pages are unchanged, so headset and browser players meet in the same game.
>
> **How it was built, and the AI used.** Claude Code (Claude Opus) researched the SDK, wrote the exporter and the Unity code, and tested it without Unity: it built a stand-in engine in which a robot plays whole missions against the real server, and drew pictures from it to check the look. *(Add the other tools and models you used, and what people did.)*
>
> **Track and categories.** Unity; Best XR Game Port; Best Use of Agentic Workflow.
>
> **Next.** A practice mode for one, more rooms, more things to break.

## Video, under 3 minutes

1. 0:00: the astronaut hears a hiss; Mission Control reads the fault. Both screens side by side.
2. 0:25: one full repair, with the radio talk.
3. 1:10: out through the airlock, drill a sample, ride the Hauler, bank it.
4. 1:55: how the AI agent was used (needed for the agentic prize): the exporter, the robot playing missions, the pictures.
5. 2:35: web and PICO players in the same game; end on the name.

Record with `pico-cli capture record`. No third-party music or logos.
