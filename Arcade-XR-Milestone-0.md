# Arcade XR · Milestone 0

**Recommendation — proceed with one live Asteroids cabinet.** Use this Mac for C# development, Unity desktop iteration and Android builds. A Samsung Galaxy XR is available for testing. Keep the existing SDL executable usable throughout and plan for separate Windows testing.

Assessment of Arcade at `d496c47` on 17 December 2026. This report is the only repository addition. No source, project, ROM, test or toolchain changes were made. Temporary diagnostics ran outside the source tree. No Unity or headset results are claimed.

## What we can build here

The MacBook Pro has an Apple M4 Pro, 24 GiB of memory, about 138 GiB free, macOS 27.2.1, a Rosetta installation receipt, VS Code, Apple command-line tools and .NET SDK 10.0.404. This is a credible workstation for one cabinet. Large asset libraries, Unity caches and multiple editor versions will compete for disk space. The Mac's performance cannot predict headset performance.

I found no Unity Hub or Editor in the usual Applications locations, no Android SDK in the default user location, no adb on PATH and no JDK reported by java_home. Keep VS Code for C#, tests and build scripts. Use Unity Hub to add an Apple silicon editor and Android Build Support with its SDK, NDK and OpenJDK. Use Unity for scenes, materials, prefabs, profiling and builds. A separate .NET Android workload is unnecessary for this Unity route. See [Unity system requirements](https://docs.unity3d.com/6000.3/Documentation/Manual/system-requirements.html) and [Google's project setup](https://developer.android.com/develop/xr/unity/setup).

**Change proposed for Milestone 2.** Once Unity is installed, deploy a minimal OpenXR scene from the Mac to the Galaxy XR. Disconnect the Mac, launch the app on the headset and verify stereo rendering and head tracking. This checks the build and deployment process before adding the emulator. Prove desktop playback in the Mac editor and retain a separate Windows run for the brief's Windows proof and original SDL app. Milestone 3 still requires Asteroids running locally on the headset.

Use a native Android build and deploy it to the developer-enabled headset via USB/adb. Google's [Direct Preview](https://developer.android.com/develop/xr/unity/direct-preview) requires a Windows 11 host and a suitable GPU. It is optional. The [Android XR emulator does not support Unity or OpenXR apps](https://developer.android.com/develop/xr/openxr). A desktop simulation cannot verify hand interaction, perceived screen clarity, tracking, audio latency or sustained thermals.

### Candidate build configuration

Use a patched [Unity 6.3 LTS](https://unity.com/releases/unity-6/support) editor, URP, Vulkan, the [Android XR build profile](https://docs.unity3d.com/Packages/com.unity.xr.androidxr-openxr@1.5/manual/get-started/project-setup.html), [IL2CPP and ARM64](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/PlayerSettings.Android-targetArchitectures.html). Start with the following documented versions. These are candidates pending package resolution, OpenXR project validation and an on-device build.

| Package | Version | Reason |
|---|---|---|
| [Unity OpenXR Android XR](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.androidxr-openxr.html) | 1.5.1 | Android XR implementation for AR Foundation |
| [AR Foundation](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.arfoundation.html) | 6.7.1 | Meets the provider's minimum |
| [OpenXR Plugin](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.openxr.html) | 1.19.0 | Meets the provider's minimum |
| [XR Interaction Toolkit](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.interaction.toolkit.html) | 3.7.0 | Candidate for menu, placement and coin interaction |

The [provider changelog](https://docs.unity3d.com/Packages/com.unity.xr.androidxr-openxr@1.5/changelog/CHANGELOG.html) matters because the editor's default package versions can be older than the minimum dependencies. Record the exact editor patch, URP, manifest and lockfile after validation. Start with Unity's provider for [passthrough, planes and raycasts](https://developer.android.com/develop/xr/unity) and [anchors](https://docs.unity3d.com/Packages/com.unity.xr.androidxr-openxr@1.5/manual/features/anchors.html). Add Google's extensions only for a feature that needs them. Test persistence support at runtime. Returning from focused play within one session only requires keeping the anchor alive.

## Repository findings

| Path | Existing behaviour and effect on XR |
|---|---|
| `Arcade.csproj`, `Program.cs`, `Cabinet.cs` | One net10.0 executable with unsafe code, recursive source inclusion and a native 68k build. Program enters Cabinet.Start. Cabinet owns the catalogue, input, board lifetime, SDL and wall-clock pacing. Keep the Unity project outside this project's source glob. |
| `Games/Asteroids/Roms.cs`, `RomFiles.cs` | The catalogue ID is **asteroid**. The loader checks size and SHA-1 for the five revision 4 chips. Game.Boot takes populated ROM regions, so the board does not need filesystem access. Keep user ROMs outside the Unity project and APK. |
| `Games/Asteroids/AsteroidsBoard.cs`, `CPU/6502/` | The board owns its bus, CPU, RAM, watchdog, interrupts and controls. RunFrame steps instructions until cycle deadlines. OnCyclesExecuted advances the vector generator and schedules the NMI every 6,144 cycles outside service mode. At 1,512,000 Hz and 24,576 cycles per frame the rate is **61.5234375 Hz**. One step per Unity Update would change game speed. |
| `Hardware/AtariDvg.cs`, `Sdl.cs` | The DVG traces beams and rasterises them to reusable ARGB8888 pixels. SDL sets a variable viewport, uploads the pixels, then scales and rotates. Start XR at the default 800 × 600, 4:3, zero rotation. Resize replaces the arrays. Keep resolution independent of head motion. Retain the clean vector image without raster scanlines. |
| `Games/Asteroids/AsteroidsSound.cs`, `Sdl.cs` | The board overwrites signed 16-bit mono PCM each frame. SDL requests 48 kHz, queues data and skips submissions above a queue threshold. A Unity audio callback will need a separate continuous supply. |
| `Cabinet.cs`, `Sdl.cs`, `AttractBoot.cs` | Keyboard, mouse and gamepad become Controls, StickInput and MouseInput. Asteroids reads coin, starts, left/right rotation, Fire, Up or Fire2 for thrust and Fire3 for hyperspace. Its attract readiness marker is frame 31. Williams service controls, Track & Field, twin sticks and Gauntlet have special handling outside their boards. Retain those paths when migrating later games. |

**Audio finding.** Integer division yields 780 samples per frame. At the real board rate this produces 47,988.28125 samples per second, a shortfall of about 703 samples (14.65 ms) per minute against a 48 kHz consumer. This is an arithmetic mismatch, not a measured audible glitch. Preserve baseline output during extraction. For XR, compensate at the output boundary with a fractional resampling phase and measure queue depth. A change to board sample scheduling would require new timing and sound comparisons.

**State and concurrency.** No SDL references were found in Games, CPU, Hardware or Sound. Asteroids' live state is per instance. The static game definition contains mutable arrays of ROM and DIP metadata. Treat those and shared lookup tables as read-only. The SDL resolver and shutdown are host-wide. High scores and DIP files can collide between instances of the same title. Designate one writer or use separate profiles. Keep each board on one thread. The concurrency test below covers independent boards only.

## Portability evidence

Unity's [managed plug-in support](https://docs.unity3d.com/6000.3/Documentation/Manual/dotnet-profile-support.html) makes .NET Standard 2.1 a sensible first library target. Do not import the net10.0 executable into Unity. Use the installed modern C# compiler externally so records, primary constructors and collection expressions need no wholesale syntax rewrite.

I compiled the Asteroids source subset and extracted declarations against the .NET Standard 2.1 reference assembly using Roslyn. The unmodified subset **failed**. Temporary attribute stand-ins and removal of an optimisation hint in a scratch copy exposed further errors. This was a compile diagnostic, not a working port.

| Area | Smallest proposed response |
|---|---|
| Records and init properties | Supply IsExternalInit only in the portable build. Verify default interface methods and span returns under IL2CPP. If necessary, call the concrete Asteroids entry point from the bridge. |
| `CPU/6502/CPU_6502.cs` | Isolate SupportedOSPlatform, OperatingSystem.IsWindows, winmm.dll timer imports and AggressiveOptimization from the portable target. The timer belongs to the free-running Run path. Asteroids uses StepInstruction. Preserve desktop Run and instruction semantics. |
| `Hardware/AtariDvg.cs` | Use the three-argument Array.Clear overload and a portable equivalent for BitOperations.TrailingZeroCount. Compare the pulse calculation for every nonzero tick through 2,047. |
| `RomFiles.cs`, persistence | Stream.ReadExactly, SHA1.HashData and Convert.ToHexString need compatible equivalents if shared. Separate Zaxxon sample discovery from generic chip validation. Keep desktop JSON, file paths and score writes host-side. Test an app-private import directory on Android. |
| Remaining games | Audit by board. Examples include Math.Tau in Space Invaders sound and IndexOfAnyExcept in Pac-Man. A successful Asteroids build covers neither. |
| `CPU/68000/Mc68k.targets`, `Mc68k.cs`, `Native/` | The C++ build targets desktop hosts. The wrapper uses UnmanagedCallersOnly and an unmanaged function pointer. Budget a separate NDK arm64-v8a library and IL2CPP callback test for Gauntlet, Out Run, RoadBlasters, Golden Axe and Rampage sound. Run the bus and timing suite against that build before promising those titles. Asteroids has no 68k dependency. |

## Minimal implementation sequence after review

1. **Protect the baseline.** Keep the current local Tests harness. It is ignored by Git and no Tests files are tracked at this revision. Add reproducible tracked regression coverage in a deliberately included location, excluding its sources from the app. Keep real-ROM tests optional and synthetic tests self-contained.
2. **Extract declarations only.** Move Controls, StickInput, MouseInput, IGameBoard, IVectorGameBoard, GameDefinition and ControlIcons out of Cabinet.cs without changing their namespace or behaviour. Move RomChip from RomFiles.cs and IHighScoreBoard from HighScoreSave.cs. Reuse DipSwitch.cs and HighScoreRam.cs. Leave the full catalogue, special inputs, menus, pacing, score storage and SDL host in place.
3. **Build a small portable library.** Add an explicit compile list in a separate Arcade.Core project for those declarations, CPU/6502, AtariDvg and Games/Asteroids. Initially link the same sources compiled by the SDL app. Avoid duplicate type identities by never referencing both copies in one process. Keep generated files out of the root project. Apply only the compatibility changes above. Verify it loads without SDL, native 68k or Unity.
4. **Keep the existing interface boundary.** Retain IGameBoard.RunFrame, Pixels, Audio and SetDips and the optional IVectorGameBoard viewport. For Unity expose a small public Asteroids session around the internal board. Accept validated regions, advance with an input snapshot, expose dimensions and copy completed pixels and PCM into caller-owned buffers. Use the existing coin bit for a bounded pulse. Start by booting once, pause by suspending stepping, stop by joining the worker and disposing resources. Explicit reset alone may reboot. Avoid introducing a second machine hierarchy.
5. **Adapt presentation incrementally.** Leave SDL synchronous. For Unity use one emulation worker paced by monotonic deadlines, a latched input snapshot, a bounded PCM ring and preallocated frame buffers with explicit ownership. Publish the newest completed image. Skip stale presentations when necessary while advancing every hardware deadline. Only the Unity main thread updates a persistent texture. Verify red/blue byte order, alpha and row direction with a colour test pattern because monochrome Asteroids can hide errors. Feed a spatial AudioSource without allocating or blocking in the audio callback.
6. **Prove the cabinet before expanding.** Bind the cabinet and focused display to one session and one texture. Keep the anchored cabinet alive and change display and audio routing on focus. Model a full-scale generic cabinet first. For the finished version, verify dimensions, recessed monitor angle, glass, marquee lighting, bezel, control deck, coin door, side art and speaker placement. The repository's menu banners and control icons do not supply these assets. Track provenance and permission for each model and artwork set separately from ROM availability.

## Measurements and acceptance

### Tests run on this Mac

- `dotnet run --project Tests/Arcade.Tests.csproj --no-restore -- --m68k` passed 13 Z80, 7 6809, 2 6808, cabinet and 68000/68010 checks.
- `SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy dotnet run --project Tests/Arcade.Tests.csproj --no-build -- --sdl` passed menu, raster/vector uploads and audio smoke checks. Dummy drivers do not verify physical output.
- `dotnet run --project Arcade.csproj --no-build -- --list` reported all 40 catalogue entries ready. This verifies ROM availability, not gameplay across the library.
- A temporary harness loaded the existing Debug assembly and local Asteroids revision 4 ROMs without starting SDL. It ran 1,000 frames with default DIP settings at 800 × 600. One run was idle. The second used zero-based frames 300–305 for Coin, 360–365 for Start1, 430–469 for Left plus Fire and 490–519 for Fire2, otherwise no input. Repeating both concurrently with separate boards and shared ROM regions reproduced each independent result.

SHA-256 covers the concatenated raw little-endian pixel buffers after every 100th frame and separately all 780,000 signed PCM samples. Both runs had ten nonblack snapshots. The scripted run had 117 non-silent audio blocks. The idle run was silent, so use gameplay to test spatial sound.

| Run | Video SHA-256 | PCM SHA-256 |
|---|---|---|
| Idle | `9152EF2CEAA9D37E1B11038B74F1B89C09BCF4AD42B3F074E6DF1C1C213F05B2` | `A4763EFFA0FEB14479ED972DCD2257A69CEC9F07244A175C8308FA4CF5809A28` |
| Scripted | `6CE1605CDED918182322A07CC93B1C5CF1AB22879DB8DC02E7F288F40C2FF4B9` | `22FE0EF29C8458AF69D71F58AC7FF6A588DBD14A537D6E3479B227263BF3AC1B` |

### Acceptance checks still to run

| Milestone | Pass condition |
|---|---|
| 1 · Portable boundary | Both builds pass. Existing tests and same-runtime replays match. Verify cycle counts, watchdog, NMI spacing, DIP settings and two independent instances. Repeat SDL checks with real display, sound and controls on Mac and Windows. |
| 2 · Desktop Unity | Run the real board at 61.5234375 Hz across varying display rates. Check 4:3 geometry, colour test, coin/start, rotation, fire, thrust and hyperspace. Verify no torn frames, no recurring bridge allocations and no sustained audio queue drift. Complete the Windows run separately if starting on Mac. |
| 3 · Galaxy XR | Install an ARM64 build, disconnect the Mac and cold-launch locally. Confirm real gamepad input, audio and pause/resume. Log emulated rate, CPU/GPU frame times, dropped presentations, input latency, audio underruns, memory and thermal trends over a proposed 30-minute session. Check against the selected headset refresh budget. |
| 4–5 · Cabinet and focus | Walk around the cabinet and check scale, floor contact and positional sound. Test permission denial, limited space, tracking loss, recentering and failed anchor restore. One coin interaction produces one credit at default DIP settings. Repeat focus and return during a live game. Verify unchanged board identity, continuous game state and stable placement. |
| 6–7 · Collection | Prove Space Invaders, Pac-Man and Donkey Kong individually, including rotation, audio and controls. Verify native 68k integration separately. Profile multiple cabinets only after one meets its budget. Require an asset checklist and replay per title. |

**Open decisions.** Confirm whether Mac-first desktop proof is acceptable and when Windows testing is possible. Choose how users import ROMs into app-private storage and whether anchors must survive app restarts. Set performance thresholds after the first hardware measurements. Prioritise one convincing cabinet before commissioning the complete collection.
