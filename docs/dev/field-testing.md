# Field testing: know-how

How to run TermPoint against the real network share, read its logs, and fake bad networks and sleeping computers.
Read this before any hand test or field test of the shared-database paths (lock, save, takeover, recovery).

## The test database

- **Location:** `\\mekler\Users\gregs\temp\termpointdata\BIOL-TT.db`, with the master copy `BIOL-TT-master.db` beside it.
- **Reset** (TermPoint closed on both computers, and no `BIOL-TT.lock`): copy the master over `BIOL-TT.db`, delete
  `BIOL-TT.lock` / `.lock.tmp` / `.db.tmp` / `-wal` / `-shm`, then compare hashes (master `925AD29A…`).
- **Never open the shared database with SQLite in place.** Copy it to the scratchpad and query the copy.
- **Claude's shell reaches the share only outside the sandbox** (`dangerouslyDisableSandbox: true`, PowerShell).
  Git Bash can't reach `//mekler/...`.

## Traps found in the 1.2.5 field test

- **The share's clock runs about 92 s ahead of GregDesktop's.** Allow for it when lining up a file time on
  `\\mekler` with a log line; ignoring it once blamed a write on the wrong computer.
- **Two TermPoints on one computer.** A sideload test MSIX (`build-msix.ps1` without `-Store`, identity
  `CN=Academic-Solutions`) installs *beside* a Store install, and *over* an earlier sideload. GregSurface has both, so
  check Help → About before each part. A sideload never writes the `MinimumVersionToWrite` stamp: check the stamp
  with a Debug build and `TERMPOINT_INSTALL_CHANNEL=Store`, while an older version is still installed to open it.
- **Readers refresh only with Refresh View**, never by themselves.
- **A writer that wakes to no lock file and no new holder takes the lock back quietly** (no message); the next
  save's check that the database is as last seen is the guard.
- **Undoing everything doesn't stop the close from saving** (same data, possibly different bytes): undo keeps the
  dirty marker on purpose.
- **With clumsy, a drop while "Saving…" shows usually goes out with that save:** the network checks come before the
  local snapshot.

## Logs

- **Simplest way to read one:** Greg copies it (from `C:\Users\gregs\AppData\Roaming\TermPoint\Logs`) to
  `\\mekler\Users\gregs\temp\surface-logs\`.
- **The real folder:** `%APPDATA%\TermPoint\Logs\`. The sideload and Store builds write there too, so it is the right
  place to send customers.
- **Trap:** Claude's shell runs inside the Claude desktop app's MSIX package, so it sees `%APPDATA%` merged with Claude's
  private copy (`%LOCALAPPDATA%\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\TermPoint\`). Anything it launches
  (test runs, TermPoint) writes there as well.
- **To read a real log from Claude's shell**, copy it out with Windows PowerShell (pwsh 7 can't load Appx):
  `Invoke-CommandInDesktopPackage -PackageFamilyName AcademicSolutions.TermPoint_d3gb38k4yrz2r -AppId
  (Get-AppxPackage AcademicSolutions.TermPoint | Get-AppxPackageManifest).Package.Applications.Application.Id -Command
  cmd.exe -Args '/c copy /y %APPDATA%\TermPoint\Logs\app-<date>.log C:\temp\x.txt'`. Or ask Greg.
  GregSurface copies its logs to `\\mekler\Users\gregs\temp\surface-logs\`.

## Faking trouble

- **"Sleeps":** freeze TermPoint instead (Resource Monitor → CPU → Suspend / Resume Process). Trust the lock-file
  samples, not your sense of the moment.
- **Clumsy** (filter `tcp.DstPort == 445 or tcp.SrcPort == 445`; SMB also rides IPv6, so filter on the port alone):
  "degraded" = Lag 110 ms + Drop ~2 %. Open TermPoint before starting clumsy.
- **NetworkProbe** (`tools/NetworkProbe`; its README lists every mode, including `--late-landing`): tests outage
  behaviour client-side.

## Licence and banner checks (Debug builds)

- **Fake the licensing date** with `TERMPOINT_DEBUG_DATE` (e.g. `2027-07-10`); only licensing reads it. Easiest as VS
  launch profiles in `src/TermPoint/Properties/launchSettings.json` (gitignored; they show in the ▶ button's dropdown).
- **States:** a folder with no `termpoint.lic` runs on the trial (30 days from `trial.json` in `%APPDATA%\TermPoint`);
  a date past the licence's expiry gives the expired notice. Use local copies of a database, never the share.
- **Raise an error banner:** Ctrl+Shift+E logs a fake error (it also empties the grid until it reloads).
- **Make What's new show again:** set `LastAcknowledgedVersion` in `%APPDATA%\TermPoint\settings.json` below the
  announcement's version, with TermPoint closed. Edit the real file from Greg's own PowerShell (see the AppData trap above).

## Installing builds

- **MSIX:** a lower version can't install over a higher one. Uninstalling first deletes the logs and any kept changes.
- `build-msix.ps1` writes to `C:\temp\termpoint-msix`. Delete its `publish` folder after a build.
- **Store app "won't open until restart":** a Windows bug (a stale package-family cache).
  `IApplicationActivationManager` gives the real HRESULT, and Process Monitor filtered on the package family name shows
  the lookups.
