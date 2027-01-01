# Alpenglow Season

Build a ski resort in Austria’s Glemmtal, then ski or snowboard down the pistes you designed.

**[Download the Mac beta](https://github.com/hardchor/alpenglow/releases/download/v0.77.0-beta.7700/Alpenglow-0.77.0-7700-arm64.zip)** · Apple Silicon · macOS 12+ · 236 MiB

[Multiplayer](#ski-day-with-friends) · [Installation](#install-on-mac) · [Release notes](https://github.com/hardchor/alpenglow/releases/tag/v0.77.0-beta.7700) · [Build from source](#build-from-source) · [Report a bug](https://github.com/hardchor/alpenglow/issues/new)

![A snowboarder follows fresh tracks down to Saalbach, with the river and village below](.github/screenshots/saalbach.jpg)

## Your first day

In **Mountain career**, you inherit €11,500, the Sun Meadow piste and an old double chair running at 76% speed. Do you service the lift before the morning rush or open a ski school for beginners?

For a beginner slope, open **Lifts** and choose a T-bar, platter or magic carpet. Select **Find a slope** to preview a site. Once you build the lift, select **Draw a return piste** to put the descent beside it.

Follow a guest from the queue to the summit. Take over for the descent, then drive a snowcat after closing to smooth out the busiest stretch. Only the strip under the tiller gets groomed.

| Last lift at Kohlmais | Split screen at sunset |
|:---:|:---:|
| [![The resort dashboard above the village, with the Christmas market open beside the river](.github/screenshots/last-lift.png)](.github/screenshots/last-lift.png) | [![A skier lands a 360 while a snowboarder races alongside on the other half of the screen](.github/screenshots/split-screen.png)](.github/screenshots/split-screen.png) |

**Want to ski straight away?** Choose **Free ski → Explore resort**. At the bottom, press **A** or **D** to choose your next piste. Press **Enter** to board and again to skip the ride. Your points carry over. If you leave the controls alone, the lift departs after six seconds.

Try **Wild Twelve → Park → Sunset** for jumps. Hold Shift at takeoff to spin. Release the tuck before a tight turn. Two players can race on one keyboard.

| On the piste | Solo or player one | Player two |
|---|---|---|
| Turn | A / D | ← / → |
| Tuck / brake | W / S | ↑ / ↓ |
| Spin at takeoff | Left Shift | Right Shift |

In solo Free ski, press **C** to cycle between Chase, Helmet and Wide. Helmet leans with the rider. Choose **Direct steering** to hold your heading when you release the turn. Steer back onto the piste within 24 m of the edge. Press **R** to retry or **Space** to pause.

After 17:00, open **Play → Groom a piste**. Choose **Drive the AG 660** during an active pass. Press **C** to switch between the cab and chase views. **Esc** hands control back to the operator.

In the resort, press **?** for the field guide or **P** to take a postcard like the one above.

## Ski day with friends

![Three friends sharing the Eagle Dive chair in Ski Day](.github/screenshots/ski-day.png)

Play online with up to two friends. Everyone needs the same Mac build. You can play from different networks without a VPN, port forwarding or a PurrNet account.

1. From the **title screen**, choose **Free ski → Ski day with friends → Online**. Each person picks a different rider. Josh and Burkhard ski. Paul snowboards.
2. **Host** — Select **Open online room → Copy invite**. Send the code privately to your friends.
3. **Friends** — Paste the code under **Join a friend** and select **Join with code**. If a rider is taken, choose another and retry.
4. **Host** — Wait for everyone to show **Ready** on the **First chair** screen. Press **Enter** to start skiing.

Everyone starts in Helmet view. Take different routes or try to cover all eight pistes together. Sunset takes 24 minutes. You can keep skiing afterwards. Your saved resort stays separate.

| Action | Keys |
|---|---|
| Steer, tuck, brake | **A / D**, **W**, **S** |
| Spin at takeoff | Hold **Shift** |
| Switch camera or steering mode | **C** or **G** |
| See friends, scores and longest clean descent | **Tab** |
| Propose or join a race | Press **R**. Friends have ten seconds to press **R** or keep exploring. |
| Regroup at the base | **Space** to wait, **M** to match a friend’s route, **Enter** to leave |
| Choose the next piste | **A / D** at the base. Queue together for the same route to share a chair if seats are available. |
| Skip a lift ride | Everyone riding that lift presses **Enter**. |
| Visit the hut or après-ski | **H** or **P** at the base |
| Leave | **Esc**, then **Enter** |

The host leaving ends the room. To add someone after the start or rejoin after a disconnect, open a new online room. If steering feels delayed, check each player’s connection.

**Other ways to play** — Select **Ride with two computer riders** for offline practice. For **LAN**, use a trusted private network or VPN. Select the host’s network address and choose **Host a ski day → Copy invite**. Friends select **LAN** and join with the invitation. LAN allows late arrivals. Its traffic is unencrypted and the invitation includes the host’s address.

## Install on Mac

1. Download the **arm64 ZIP** from the [beta release](https://github.com/hardchor/alpenglow/releases/tag/v0.77.0-beta.7700). Check its SHA-256 checksum against the release notes.
2. Unzip it and move **Alpenglow Season** to Applications before opening it.

> [!IMPORTANT]
> Apple hasn’t notarized this beta. If macOS says it can’t verify the developer, confirm the source and checksum. If you trust the copy, follow [Apple’s Open Anyway instructions](https://support.apple.com/en-us/102445) for this app. **Stop if macOS reports damage or malware.** Leave system security enabled.

Choose **Saalbach** for a working resort or **Sandbox** for an empty valley. If a save exists, click the mode to resume or **New** to start over.

Press **Esc** in the resort to pause, save or quit. In **Settings → Controls**, adjust chase camera lean. In **Settings → Game**, turn off solo motion blur or **Fullscreen**. Drag the window edges to resize it. Your Mac remembers the choice next time.

Click the speaker or press **V** to mute everything. To silence only the narrator, turn off **Career narration** in **Settings → Audio**. The voice plays briefly when you inherit the chairlift, follow a guest downhill and reach last lift.

Select **Updates…** to check manually. Sparkle asks about automatic checks on the second launch. It verifies the signed feed and full download. Back up important saves before updating. Older builds can’t open a resort saved with a surface lift.

## Build from source

1. Open this repository in **Unity 6000.7.0f1** with Mac build support installed.
2. Let Package Manager resolve the dependencies. Open [Glemmtal.unity](Assets/Scenes/Glemmtal.unity) and enter Play mode.
3. For a standalone player, install the Unity CLI and run `sh Tools/build-mac.sh` from the project root. The [build script](Tools/build-mac.sh) writes to the sibling `Main` directory.

Online rooms use [PurrNet Cheetah](https://github.com/PurrNet/Cheetah-Unity). The first build downloads the matching compiler. For a fork, link your own free project in **Edit → Project Settings → PurrNet Cheetah** before building. Only the public project key belongs in source control.

The source project includes the original synthesised score and a smaller set of sound effects. The distributed beta uses licensed recordings in the compiled player. The source omits the studio recordings, including the narrator, and hides the narration switch. Audio checks that require those recordings need the full sound library.

Local builds run without an updater. The native bridge requires a separate packaging step. Forks must use their own identifiers, feed URL and signing key. Never sign a fork for this project’s update channel.

## Licence

Original Alpenglow source code, shaders, build scripts and documentation use the [MIT licence](LICENSE).

Original Alpenglow artwork, models, textures, animations and synthesised audio included in this repository use [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/) ([full terms](LICENSES/CC-BY-4.0.txt)). Credit **Alpenglow by hardchor and contributors**, link to [this project](https://github.com/hardchor/alpenglow) and the licence, and identify any changes.

Third-party material retains its own terms. The CC licence excludes the additional studio recordings in the Mac beta.

## Credits and third-party material

- [Glemmtal terrain and location credits](Assets/StreamingAssets/Notices/Terrain.txt) include Copernicus DEM GLO-30 and © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright).
- [Manrope](Assets/StreamingAssets/Notices/main-OFL.txt) and [Barlow Condensed](Assets/StreamingAssets/Notices/head-OFL.txt) use the SIL Open Font License.
- [Audio credits](Assets/StreamingAssets/Notices/Audio.txt) apply to the additional recordings in the binary release.
- [PurrNet Cheetah](Assets/StreamingAssets/Cheetah-LICENSE.md) connects the players in an online room.
- The Mac updater uses [Sparkle 2.11.0](https://github.com/sparkle-project/Sparkle/releases/tag/2.11.0). Its licence accompanies the packaged app in Contents/Resources/Sparkle-LICENSE.txt.
- Unity and its packages retain their respective licences. The Unity Editor and package cache are excluded.
