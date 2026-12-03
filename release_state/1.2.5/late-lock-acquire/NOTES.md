# Late lock acquire holds a lock nobody uses: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md). Design doc: none yet (to be written at `designs/1.2.5/late-lock-acquire.md`).

<details>
<summary>Files to read first</summary>

- `src/TermPoint/Services/CheckoutService.cs` around lines 903, 1128, 3160 and 4545: the `TryAcquire` / `ForceAcquire` call sites.
- `src/TermPoint/Services/WriteLockService.cs` around lines 469-471 (the 12 s wait) and the heartbeat start.
- `src/TermPoint/Services/NetworkFileOps.cs` around line 730: `RunAsync` gives up after 5 s and only logs it.
- `src/TermPoint.Tests/Harness/NetworkHangTests.cs`: `Hang_APutBackThatTimesOut_LandsLate_PinnedAsToday` (line 349).
- Line numbers are from the 2026-11-14 audit and may have drifted.

</details>

<details>
<summary>Decisions and why</summary>

- Greg judged this serious (2026-11-16) and asked for it to be tracked in 1.2.5.
- **Deferred out of 1.2.5** (Greg, 2026-12-03), after an Alice-and-Bob story of scenario, risk and likelihood (below).
  Why: rare, no data at risk, cleared by Bob quitting TermPoint; the fix touches all four lock-taking paths (open,
  take over, restore, put-back after wake), which run on every open and wake, late in the release. Now a line in
  `release_state/backlog.md`; this folder stays here until a release picks it up (then it moves with the entry).
- Not decided: the fix. Backlog idea is a per-attempt token so a given-up attempt releases whatever it created, plus a
  guard against two acquires at once.
- Not decided: the reproduction. Options put to Greg: a `late-acquire` case in NetworkProbe's `--late-landing` mode
  (a plain clumsy cut with the real app stalls the earlier database check first, never the lock create), or treat
  the 1.2.4 E1 results plus the pinned harness test as enough.

</details>

<details>
<summary>Dead ends</summary>

None yet.

</details>

<details>
<summary>Technical issues</summary>

- Source: first finding of the "Hang/deadlock risks audit" session (2026-11-14). No true deadlock was found; this is the one that can lock other users out.
- Mechanism: `NetworkFileOps.RunAsync` gives up after 5 s but the work keeps running. If the share recovers, the background `TryAcquire` creates the lock file, sets `IsWriter = true` and starts the heartbeat, without posting `LockStateChanged`. The user was already told the network is down.
- Result: a live, heartbeating lock this user isn't editing under; everyone else stays read-only until this process releases it or exits. A retry can also run a second `TryAcquire` on the same unprotected fields at the same time.
- Four rules: breaks the spirit of rule 2 (a lock that is ours but we don't know we hold) and rule 4 (confuses other users).
- Cheapest test: an ~8 s stall on the lock-file create in the NetworkProbe rig; look for "Acquired write lock" after "lock acquire timed out" in the log.
- Prior evidence (2026-12-03): the 1.2.4 late-landing experiment E1 (3 Nov, GregDeskTop → Mekler; report
  `tmp/netprobe/netprobe-20261103-093522.md`, local) found every abandoned delete and rename landed when the outage was
  10–60 s (12 of 12); at 90 s and 180 s they died about 85 s after the call. A lock-file create queues the same way,
  so a stall of 5–60 s at the moment of the create will very likely land.
- The pinned harness test is the wake-check put-back route, the worst one: Bob is read-only, holds a live lock, and
  is never offered "Take over" (his app thinks it is the writer). Others see "Bob is editing" until he quits or his
  machine sleeps long enough for the lock to go stale.
- Likelihood (as told to Greg): needs a stall over 5 s exactly during a lock attempt (open, take over, restore,
  put-back after wake) that ends within about a minute. Rare on wired PCs, plausible on laptops over wifi/VPN just
  after waking. Rare, but when it happens it sticks.

</details>
