# User help rethink for 1.2.5: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md). Design doc: none yet.

<details>
<summary>Files to read first</summary>

- `src/TermPoint/Services/AppAnnouncements.cs`: the 1.2.5 What's new banner (Undo/Save bullet approved; access bullet out of date).
- `src/TermPoint/Services/HistoryText.cs`: `WhatsNew`, the approved Save/Undo line.
- `src/TermPoint/Help/`: the help pages; `access.html` dates from the old watch popup.
- The `tour` skill, for tours.
- `src/TermPoint/Demo/` and `src/TermPoint.DemoExporter/`: the WASM demo's data and its generator (it writes none of the Access fields).
- Access's teaching plan and drafts: [../access-analyzer/NOTES.md](../access-analyzer/NOTES.md), "Teaching the feature",
  "What's new draft for the change lines", "What the drag box says and doesn't", "The drag box always answers".
- `docs/dev/AccessPanelHelpDraft.txt`: Greg's own draft (2026-12-03) of the access-watch help page: what a slate and
  a stranded section are, and how to start a watch from a tag; picture placeholders marked "Pic". Unreviewed; the
  starting text for step 3.

</details>

<details>
<summary>Decisions and why</summary>

- Greg, 2026-12-03: help, tours and What's new are written once for the whole release, after the other items are done,
  because several recent changes (Save and Undo, access watches, dragging meetings) need explaining together.
- Greg, 2026-12-03: the WASM demo shows Access as it is (no watches; a visitor can set up and watch a tag) until demo
  data with real components and program tags exists (today's demo has only "F2F"/"Remote" section types and four
  lightly used tags). Hiding it was dropped: Access has entry points in about six views (tag eyes, Components columns,
  Check all courses, "Add a watch", "Overlaps with..."), so hiding only the tab would strand a visitor.
- Carried over from Access (agreed 2026-12-02): cheapest first: hovers explain the panel; then a 5-7 step first-time
  Access tour on demo data (open a watch, read its line, step slates, a conflict mark and its move, permit an overlap),
  offered on first opening Access and replayable from Help; then the "What's an access watch?" page with a short
  recording. "Full slate" is the idea to teach first. All wording to Greg first.
- Drafts not yet approved (2026-12-03, in chat): What's new bullets for Access (three bullets, or one short one with a
  link); recorded in the Access notes. The other 1.2.5 features have no What's new line yet.

</details>

<details>
<summary>Dead ends</summary>

None yet.

</details>

<details>
<summary>Technical issues</summary>

None yet.

</details>
