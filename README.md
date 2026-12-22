# iRacing Studio — Phase 1

Local-first post-session telemetry, coaching, and engineering analysis for iRacing. The app reads native `.ibt` files directly. It does not convert files, does not use accounts, and does not talk to a cloud service.

This repository is Phase 1 only:

- Parse `.ibt` header, discovered variables, recorded samples, and session YAML
- Detect and flag laps, then segment corners
- Compare laps by distance with time delta and input traces
- Coaching metrics, stint consistency, and theoretical best
- Engineering views for shocks, ride height, tires, and a calculated balance indicator
- Store imported sessions locally in SQLite

Later phases (live shared memory, voice coaching, synced video) are not implemented. The parser and local store are the extension points for those phases.

## Architecture

- `src/IRacingStudio.Core` — `.ibt` parser, session YAML, lap/corner analysis, SQLite store
- `src/IRacingStudio.App` — localhost-only ASP.NET Core host (`127.0.0.1:5177`)
- `web` — React + TypeScript analysis studio

The approved direction was a Windows desktop shell around a React UI. Phase 1 uses a local browser window against the localhost host so the same studio can be built and verified on this Linux environment. The host never listens on a public interface. A WebView2 or Tauri shell can wrap the same UI later without changing the parser or analysis.

## Requirements

- Windows 10/11 for day-to-day use
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Node.js 22+ only if you need to rebuild the UI

## Build and run on Windows

From the repository root:

```powershell
cd web
npm install
npm run build
cd ..
dotnet test IRacingStudio.sln
dotnet run --project src\IRacingStudio.App\IRacingStudio.App.csproj
```

Or:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\start-windows.ps1
```

Then open [http://127.0.0.1:5177](http://127.0.0.1:5177).

### Open an iRacing `.ibt` file

1. In iRacing, enable telemetry disk logging and drive a session.
2. Files are written to `Documents\iRacing\telemetry`.
3. In the studio, either:
   - click a file listed from that folder, or
   - paste a full path such as `C:\Users\<you>\Documents\iRacing\telemetry\yourfile.ibt`, or
   - use **Open .ibt file**.

Imported files are copied to `%LOCALAPPDATA%\IRacingStudio\sessions` and indexed in `%LOCALAPPDATA%\IRacingStudio\studio.db`.

### Self-contained Windows publish

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-windows.ps1
```

Run `publish\win-x64\IRacingStudio.App.exe`.

## Tests

```powershell
dotnet test IRacingStudio.sln
```

The automated tests use **synthetic `.ibt` fixtures** generated to match the documented iRacing binary layout. No real iRacing recording was available in this environment, so the tests do **not** claim validation against a real `.ibt` from the sim.

The studio can also load those synthetic sessions from the library pane. They are labeled as synthetic demo data.

## What the studio shows

- Lap list with incomplete, pit, and off-track flags
- Selected lap vs session best or a chosen reference, aligned by lap distance
- Time delta, throttle, brake, steering, speed, and gear
- Braking point, peak brake, trail-brake release, minimum corner speed, throttle application, coasting, and corner time-loss ranking
- Stint consistency and a theoretical best from best sectors
- Four-corner shock velocity histograms and bump/rebound split
- Ride height, rake, and possible bottoming when those channels exist
- Inside/middle/outside carcass temperature spread and pressures when those channels exist
- A calculated understeer/oversteer indicator from steering, yaw rate, and speed
- Garage setup from the session YAML, plus setup compare between imported sessions

Missing channels are reported as unavailable. Values are not invented.

Tire carcass temperature, wear, and most pressure channels are labeled as pit-stop snapshots. iRacing updates those values at pit stops, not continuously on track.

## Known limitations

- Phase 1 is post-session only. It does not read live shared memory.
- Corner detection is derived from steering and speed. It is not an official track map.
- The balance indicator is calculated, not a measured iRacing channel.
- Bottoming uses a 5 mm ride-height threshold because car-specific floor limits are not in the `.ibt` file.
- Shock sign convention is documented in the UI: positive = bump/compression, negative = rebound.
- Real iRacing files can contain car-specific channels that this build has not yet seen. The parser discovers whatever the file declares.
- Testing used synthetic fixtures, not a recording from Robert's PC.

## Later phases

- Phase 2: live 60 Hz shared-memory collection and automatic `.ibt` merge
- Phase 3: live voice coaching and overlay
- Phase 4: synced video and reference lap library
