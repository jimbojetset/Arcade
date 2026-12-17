# Arcade.Core

Arcade.Core builds Asteroids as a .NET Standard 2.1 library. It uses the same 6502, digital vector generator (DVG), board, input definitions and sound synthesis as the .NET 10 desktop executable.

## Build and verify

Run from the repository root with the .NET 10 SDK. The first restore may download the .NET Standard reference pack. The core has no SDL, Unity, native 68000 or ROM dependency at build time.

```sh
dotnet build Core/Arcade.Core.csproj -c Release
dotnet run --project Core/Checks/Arcade.Core.Checks.csproj -c Release
```

The library is written to `Core/bin/Release/netstandard2.1/Arcade.Core.dll`. The checks run on .NET 10 against this library. They include a synthetic 6502 program for interrupt timing, watchdog reset, input pins, DIP switches and PCM, a vector display list and a comparison of all 2,047 nonzero DVG sweep counts with the desktop calculation.

For the optional replay, supply a folder containing the five unpacked [revision 4 ROMs](../ROMs/asteroid/README.md).

```sh
dotnet run --project Core/Checks/Arcade.Core.Checks.csproj -c Release -- ROMs/asteroid
```

The check verifies chip sizes and SHA-1 values, then runs two independent sessions concurrently. It compares ten framebuffer snapshots and all 780,000 audio samples per session against SHA-256 hashes captured from the original desktop board at `d496c47` on Apple silicon. One session stays idle. The other receives coin, start, turn, fire and thrust inputs. These exact byte comparisons are a same-runtime regression check. Other runtimes may round floating-point calculations differently.

## Unity workspace

Keep `Arcade` and `Arcade.Unity` side by side. Open [Arcade.code-workspace](../Arcade.code-workspace) in VS Code to work on both. Sync the library before opening `Arcade.Unity` with Unity 6.7 LTS (6000.7.1f1). Open `Assets/Scenes/Asteroids.unity` and press Play. The sibling project's README covers controls, build commands and desktop checks.

In VS Code, choose **Terminal → Run Task**.

- **Unity: Build and copy Arcade.Core** builds once and copies the Release library to `Arcade.Unity/Assets/Plugins/Arcade.Core.dll`.
- **Unity: Watch Arcade.Core** performs the initial build and repeats it when shared sources change. Stop it with **Tasks: Terminate Task**.

The equivalent commands from the Arcade repository root are

```sh
dotnet build Core/Arcade.Core.csproj -c Release -p:SyncUnity=true
cd Core
dotnet watch build --no-hot-reload -- -p:Configuration=Release -p:SyncUnity=true
```

Ordinary builds and tests leave Unity alone. Sync copies only the DLL. Keep its Unity-generated `.meta` file with the project. Back up the sibling project's `Assets`, `Packages` and `ProjectSettings` separately from Arcade. Unity regenerates `Library` locally.

## Running a session

The desktop Unity host calls `AsteroidsSession.FromChips(readChip)`. The callback returns the bytes for each requested filename. The library validates lengths and SHA-1 values against [Roms.cs](../Games/Asteroids/Roms.cs) and maps each chip to its address. File discovery and archive extraction belong to the host.

For already verified regions, the constructor takes an `IReadOnlyDictionary<string, byte[]>` with the 6502 address space under `maincpu` and the 256-byte state PROM under `dvg:prom`. It checks region sizes and takes its own copies.

```csharp
using Arcade;
using Arcade.Asteroids;

var machine = new AsteroidsSession(regions);
var pixels = new uint[machine.Width * machine.Height];
var pcm = new short[machine.SamplesPerFrame];

// Each emulated frame advances 24,576 cycles at 1.512 MHz.
machine.RunFrame(Controls.None);
machine.CopyPixelsTo(pixels);
machine.CopyAudioTo(pcm);
```

- **Clock.** Schedule one call per emulated frame at `machine.FrameRate` (61.5234375 Hz). Pause by stopping calls. Resume on the same instance without catching up paused time. Construct a fresh session for a cold boot. The session starts no threads and owns no native handles.
- **Controls.** Pass held buttons each frame. Left and Right rotate, Fire shoots, Up or Fire2 applies thrust and Fire3 activates hyperspace. Start1 and Start2 operate the start switches. Call `InsertCoin()` once for a six-frame switch closure, or supply the raw Coin bit. Default DIP settings are $84. Use `SetDips` for overrides.
- **Video.** Copy the 800 × 600 image into a reusable array of top-down 32-bit ARGB pixels. The first row is the top of the 4:3 display. A little-endian byte view is BGRA.
- **Audio.** Copy 780 mono signed 16-bit samples after every step. The nominal rate is 48 kHz. Integer frame sizing preserves the original 47,988.28125 samples per second at board speed. Unity resamples this stream to the mixer rate.
- **Ownership.** Make all calls for one session on one thread. Only hand off a completed copy to another thread and wait for its return before reusing that buffer. Independent sessions can run concurrently.

## Desktop compatibility

The desktop and portable projects compile shared source into separate assemblies. A host should reference only one of them. This keeps the SDL catalogue, native 68000 build, ROM loading, persistence, controls and wall-clock pacing in the existing executable. SDL reads the shared video and audio contracts synchronously. The portable build omits the Windows timer imports and JIT optimisation hint, and uses an equivalent DVG pulse calculation.

The original desktop build and launch commands still work.

```sh
dotnet build Arcade.csproj -c Release
dotnet run --project Arcade.csproj -- --list
dotnet run --project Arcade.csproj -- --windowed -g asteroid
```

The existing local desktop tests live in the Git-ignored `Tests/` folder. Where available, run both suites. The SDL check briefly opens windows and uses the default audio device.

```sh
dotnet run --project Tests/Arcade.Tests.csproj -- --m68k
dotnet run --project Tests/Arcade.Tests.csproj -- --sdl
```

## Milestone 1 results

Verified on macOS ARM64 with .NET SDK 10.0.404. Both Release builds passed, as did the synthetic checks, both real-ROM replays, the local CPU and cabinet suites and the SDL smoke test with both dummy and default drivers.

Two additional measurements used temporary diagnostics on this Mac.

- A desktop comparison booted each of the 40 ROM sets to its attract marker with default DIP settings. The next 48 frames included coin, start, left and fire inputs. All 40 boards matched the pre-extraction build for both framebuffer and PCM hashes over those frames.
- A separate application using only the public API found no native imports in the portable assembly. After 480 warm-up frames, the calling thread allocated zero managed bytes over 240 gameplay frames including both output copies. This measurement covers that run only.

These checks do not establish physical controller response, perceived audiovisual quality or Windows compatibility. Unity integration, Android builds, headset testing and the remaining portable boards are outside this milestone.
