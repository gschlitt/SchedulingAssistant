# Dev machines: local quirks

Facts about Greg's computers that change how commands must be run. Read this when a build, test run or script behaves
oddly, or before writing large output to disk.

## All machines

- **Never kill processes by image name** (`taskkill /IM` once killed Greg's own python.exe). Kill only by PID, and only
  processes you started.
- **Git Bash `sed -i` turns CRLF files into LF.** Edit with the Edit tool or a byte-exact script.
- **Controlled Folder Access** blocks test runners from writing into `Documents`.
- **A source edit saved while a build is compiling can be left out for good:** the DLL ends up newer than the file,
  so later builds call it up to date (seen 2026-12-21: tests ran an old `Equals`). If tests contradict the code, `touch`
  the edited files and rebuild.
- `src/TermPoint/Properties/launchSettings.json` is local. `grep.exe.stackdump` in the repo root is untracked junk:
  never commit it.
- **HTML wireframes (`designs/wireframes/`) in Claude's browser pane:** the pane shows a local file as a `data:`
  snapshot that sometimes doesn't run the page's script (blank mock), can't be reloaded (`location.reload()` fails),
  and is replaced after every edit. Before driving it from JavaScript, wait about a second and check the mock has
  rendered; never run the page's script a second time by hand, because doubled click handlers make every toggle fire
  twice. Greg reviews them in a real browser. `navigate` to the same URL in the same tab may not reload either (check
  `performance.now()`): the page keeps whatever Claude's test clicked, and Greg may look at that pane. After driving a
  mock, close its tab (`tabs_close`) and open it afresh before handing it over.
- **UBC demo databases**, where a machine has them: `C:\ProgramData\TermPoint\DEMO\FAS-TT.db` (Engineering) and
  `FOS-TT.db` (Science). The access measurement tests default to `DEMO\Test-TT.db`, which may be missing: set
  `TERMPOINT_ACCESS_MEASURE_DB`. Copy a database (with its `-wal`) before opening it. Sections tagged "Time varies"
  carry the one time UBC's feed stores for them; UBC's site shows "Varies" instead, because the real time differs by
  day (50 Engineering sections, including all of MECH221). Since 2026-12-12 `DEMO\FAS-TT.db` holds plausible invented
  times for 36 of them, tagged "Invented time" (rules and script: the access-guidance item notes, "Time varies:
  invented times"); the other 14 keep UBC's time and clash with nothing.

## GregDeskTop (the main dev computer)

- **Two .NET SDKs** (seen 2026-12-11): a PowerShell build once picked SDK 10.0.404 and failed on a workload-manifest
  mismatch, while Git Bash builds use 10.0.204 and work. Don't work around it with
  `MSBuildEnableWorkloadResolver=false`: a `dotnet test` in that state broke the test project's NuGet assets
  ("Unable to find fallback package folder"). Build from Git Bash; if the assets break, run
  `dotnet restore src/TermPoint.Tests/TermPoint.Tests.csproj`.

- **C: is nearly full.** Put build and test output on drive E (for example `-o E:/sa-verify`, NetworkProbe to
  `E:\netprobe-build`). Delete it with `cd /e && rm -rf ./name`: a safety check blocks the absolute `rm -rf E:/...` form.
  E: is a USB hard disk, so disk-heavy work there is slow.
- **`python` is Inkscape's.** Use `py -3.11`.
- **Dev console:** `C:\Users\gregs\source\repos\dev-console\dev-console.bat` (sideload and Store MSIX, licenses, WASM,
  macOS). Its `config.ps1` holds the Store identity values.
- **Helper scripts** (in the gitignored `tmp/`):
  - `tmp\lockwatch.ps1`: samples the lock file every 20 s.
  - `tmp\zzzt_check.py`.
  - `tmp\handtest_lock.py takeover|stale|clear <db>`.
  - `tmp\run48.ps1`: starts `E:\sa-48\TermPoint.exe`, waits, prints the open timeline, closes.
  - `tmp\open_timeline.ps1`: timeline of the latest starts, from today's log.
- **Slow-link open runs:** check the added lag first. A missing-file probe on the share should take about one added round
  trip. Clickable `E:\` links in the Code tab don't start that exe.
