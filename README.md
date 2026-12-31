# YizziCamModReimagined 												[![Github All Releases](https://img.shields.io/github/downloads/Monk33VR/YizziCamModReimagined/total.svg)](https://github.com/Monk33VR/YizziCamModReimagined/releases)

Camera Mod with in-game UI!

![](cammod.gif)

### *Download & Install:*
1. Install [BepInEx](https://github.com/BepInEx/BepInEx) for Gorilla Tag.
2. Download **`YizziCamModReimagend.dll`** from the [Releases page](https://github.com/Monk33VR/YizziCamModReimagined/releases).
3. Drop it into `Gorilla Tag\BepInEx\plugins` (or into a `plugins\YizziCamModReimagend` folder — either works).

That's it — the first time the game starts, the mod creates its `YizziCamModReimagend` folder and installs the Now Playing helper into it by itself. Everything the mod uses lives in that one folder:
```
BepInEx\plugins\YizziCamModReimagend\
├── YizziCamModReimagend.dll  (if you put it here)
├── YizziNowPlaying\          (Now Playing helper, installed automatically)
├── YizziCamProfiles\         (saved camera profiles, created automatically)
└── YizziCamMod.cfg           (settings, created automatically)
```
> Updating from an older version? Replace your old `YizziCamModReimagend.dll` with the new one — keep only one copy in `plugins`. Your old profiles and settings are moved into the new folder automatically, and the helper is updated by itself.
>
> The Music / Now Playing page needs the [.NET 8 (or newer) runtime](https://dotnet.microsoft.com/download/dotnet/8.0) installed on your PC.

### *Features:*
* **One-folder install** — the DLL, Now Playing helper, profiles, settings and logs all live in `plugins\YizziCamModReimagend` (old files are migrated automatically)
* Monitor UI (tab to open a menu for extra options)
* Freecam with gamepad support
* Spectator with adjustable offset (and a toggle to control it with WASD)
* **First Person View** with smoothing (OFF to 10 in 0.5 steps), raw rotation and roll lock
* **FPV camera offset** (FWD / UP) — the offset camera turns in place when you look up/down or roll your head instead of swinging around it
* **Rig clipping** — the original Yizzi clipping feel, with adjustable trail (0.1–10) and an optional minimum speed so it only clips on fast hits; also works with Lock Summon
* **Hide Head** — hides your head from first-person recordings (your cosmetics and costume fur stay visible)
* **Hide Cosmetics** — hides everything worn on your head from first-person recordings
* **Hide Face Cosmetics** — hides only your face-slot cosmetic (glasses, masks…)
* Head and cosmetics are only hidden in first person — every other view still shows them
* **Live preview** of the camera feed on the Camera Settings page
* **Hide Camera Model** — keeps the tablet and its text out of the recording
* Third Person View (front/back, follow head rotation — misc page for settings)
* Follow Player (camera looks at and follows player, adjustable min distance and speed)
* **Lock Summon** — the camera floats in front of you and turns left/right with your head, while its height and tilt stay fixed; press summon again to dismiss
* **Throw camera** — while Lock Summon is active, swipe your hand through the camera model at speed to throw it away
* **Camera Disconnect** — decouples the camera feed from the tablet position so you can hold the tablet anywhere
* **Camera POV** — FLIP enters the view through the camera lens
* Grab handles (right hand on right handle, left hand on left handle)
* Adjustable FOV, Near Clip (clean 0.01 steps) and Smoothing
* **See other players' cameras** — players with the mod see each other's camera models (both directions can be turned off)
* **Camera model themes** — 11 holiday and season looks, picked by hand or automatically by date
* **Camera model size** — 0.5× to 2×
* **Update prompt** — tells you in-game when a newer version is out
* **Camera profiles** — 4 save/load slots
* **Custom summon button** — bind any controller button, including left/right stick click
* Weather and Time control (Tab Menu)
* **Player Report page** — view and report players in-session
* **Wardrobe page** — saved outfits, browse categories and pages, wear slots 1–3, hand side, and a Hat/Face View toggle for seeing your own hat/face cosmetics in first person
* **Name Tags page** — toggle name tags and customize display (join date shown as DAY/MONTH/YEAR, e.g. 23/Dec/2022)
* **Music / Now Playing page** — shows the current song from Spotify, YouTube or any Windows media player
* **General settings page** — Watermark, Summon Key, Camera Disconnect, Lock Summon, Hide Camera Model, Camera Model (size, themes, sharing)
* Save settings button (FOV, TPV, etc.) in Tab Menu
* Lobby Hop button


### *Controls:*
* **Summon/Dismiss camera** — press **X/Y** (VR, the default), **F6** (keyboard), or your custom summon button
* **Set a custom summon button** — General page → summon key button until it shows `KEY:PRESS...`, then press any controller button or click a stick
* **Toggle Lock Summon on/off** — General page → LOCK SUMMON button
* **Summon/dismiss with Lock Summon active** — same key; camera appears locked in front of you
* **Throw camera** — while Lock Summon is active, swipe your hand through the floating camera model at speed
* **Grab camera** — hold grip/trigger on the banana handle (right hand = right handle, left hand = left handle)
* **First Person View** — FPV button on main page; press summon to exit
* **Third Person View** — TPV button on main page; press summon to exit
* **Follow Player mode** — FP button on main page; grabbing the camera while in Follow Player keeps you in camera POV
* **Flip Camera / Camera POV** — FLIP button on main page; enters camera POV (view through the camera lens). Press again to flip the camera 180°
* **Camera Disconnect** — CAM DIS button (General page); decouples feed from tablet
* **Camera Settings** — rig clip, raw rotation, roll lock, hide head/cosmetics toggles, trail, min speed and FWD/UP offset (+/− buttons)
* **Controls** — opens the controls page in your browser (press again on `SURE?` to confirm)
* **Freecam** — WASD / arrow keys on keyboard, or enable gamepad toggle on General page
* **Open Tab Menu** — press **Tab** on keyboard
* **Adjust FOV / Smoothing / Near Clip** — +/− buttons on main page


### *Controls note:*
> Button labels and exact bindings can differ depending on your platform (SteamVR, Oculus PC VR, Index, Meta Quest, etc.)


# *Disclaimers:*
* **This product is not affiliated with Gorilla Tag or Another Axiom LLC and is not endorsed or otherwise sponsored by Another Axiom LLC. Portions of the materials contained herein are property of Another Axiom LLC. ©2021 Another Axiom LLC.**

* **Made by Yizzi. Continued/fixed by Monk33.**

* **If you find any bugs, report them to Monk33.**
