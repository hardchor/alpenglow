# Alpenglow Season

Run a ski resort in Austria’s Glemmtal. Inherit a chairlift, open pistes, teach a class or race a friend on the same Mac.

## Mac beta

Requires Apple Silicon and macOS 12 or later. This beta uses an ad hoc Mac signature. Apple has not notarized it.

1. Download the arm64 ZIP from [Releases](https://github.com/hardchor/alpenglow/releases). Check the SHA-256 checksum against the release notes.
2. Unzip the file and move **Alpenglow Season** to Applications before launching it.
3. If macOS only says it cannot verify the developer, check the source and checksum again. If you trust this copy, use [Apple’s per-app Open Anyway option](https://support.apple.com/en-us/102445) under System Settings → Privacy & Security. **Stop if macOS reports damage or malware.** Leave system security enabled.
4. Choose **Mountain career** to build a resort or **Free ski** for a quick run. Press **?** for the field guide.

Select **Updates…** on the title screen to check manually. Sparkle asks whether it may check automatically on the second launch. Updates use a signed feed and a signed full download. Save your progress before restarting. Keep a backup of important saves during the beta.

For split screen, use WASD and left Shift for player one, arrow keys and right Shift for player two. Hold Shift at takeoff for a spin. Press C to change camera.

## Build locally

Open this folder in Unity 6000.7.0f1. Install Mac build support, let Package Manager resolve the dependencies and open `Assets/Scenes/Glemmtal.unity`. Enter Play mode or run `sh Tools/build-mac.sh` with the Unity CLI installed. The command creates a local player in the sibling Main directory.

The source project includes the original synthesised score and a smaller set of sound effects. The distributed beta uses licensed recordings in the compiled player. Raw studio recordings and their generation records are excluded. Audio checks that require those recordings need the full sound library.

Local builds run without an updater. The native bridge requires a separate packaging step. Forks must use their own identifiers, feed URL and signing key. Never sign a fork for this project’s update channel.

## Licence

Original Alpenglow source code, shaders, build scripts and documentation use the [MIT licence](LICENSE).

Original Alpenglow artwork, models, textures, animations and synthesised audio included in this repository use [Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/) ([full terms](LICENSES/CC-BY-4.0.txt)). Credit **Alpenglow by hardchor and contributors**, link to [this project](https://github.com/hardchor/alpenglow) and the licence, and identify any changes.

Third-party material retains its own terms. The CC licence excludes the additional studio recordings in the Mac beta.

## Credits and third-party material

- [Glemmtal terrain and location credits](Assets/StreamingAssets/Notices/Terrain.txt) include Copernicus DEM GLO-30 and © [OpenStreetMap contributors](https://www.openstreetmap.org/copyright).
- [Manrope](Assets/StreamingAssets/Notices/main-OFL.txt) and [Barlow Condensed](Assets/StreamingAssets/Notices/head-OFL.txt) use the SIL Open Font License.
- [Audio credits](Assets/StreamingAssets/Notices/Audio.txt) apply to the additional recordings in the binary release.
- The Mac updater uses [Sparkle 2.11.0](https://github.com/sparkle-project/Sparkle/releases/tag/2.11.0). Its licence accompanies the packaged app in Contents/Resources/Sparkle-LICENSE.txt.
- Unity and its packages retain their respective licences. The Unity Editor and package cache are excluded.
