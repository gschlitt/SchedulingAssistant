# User help rethink for 1.2.5: item notes

Ledger: [RELEASE_1.2.5.md](../RELEASE_1.2.5.md). Design doc: none yet.

<details>
<summary>Files to read first</summary>

- `src/TermPoint/Services/AppAnnouncements.cs`: the 1.2.5 What's new banner, in Greg's wording.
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

- Step 1 proposal (Opus, 2026-12-03; awaiting Greg). Per feature: Save and Undo: approved What's new bullet; fix
  `managing-sections.html` (still says changes save automatically); no tour. Access: rewritten bullet with a link;
  `access.html` rewritten from Greg's draft; first-time tour and short recording, both on new demo data. Dragging
  meetings: a bullet (including Alt to drag a group); a paragraph in `schedule-grid.html`. Week ranges, right-click
  details, the multi-tag mark and Clear all tags: one "smaller improvements" bullet; a line each in the help pages.
  Lost notices: nothing (internal). Order: help-page fixes, `access.html`, What's new last (once the link target
  exists), then demo data, tour and recording.
- Greg, 2026-12-03: plan approved; start with the help-page fixes. Demo data: the anonymised UBC slice, already a
  TermPoint database at `C:\ProgramData\TermPoint\DEMO\FOS-TT.db` (local, not in the repo). Open: What's new link to
  a video or to the help page.
- Help-page fixes A-G (2026-12-03): wording approved by Greg and applied to the five pages; the record is
  [help-page-drafts.md](help-page-drafts.md). Checked rendered in a browser. Not committed.
- Greg then edited `schedule-grid.html` himself (2026-12-03); the page, not the drafts file, is the record. He fixed
  draft C's Alt rule, which had it backwards: a drag moves only the grabbed meeting; Alt brings same-start meetings
  along (time only), as decided in the click-and-drag notes. The page's video placeholder is now a labeled-picture
  container awaiting Greg's image (`images/schedule-grid/grid_labeled.png`; width, alt and caption to fill in).
- `access.html` emptied and rebuilt from Greg's text (2026-12-03), lightly edited for flow; Greg edits it next. It is
  meant to double as the 1.2.5 announcement email, so it uses only headings, paragraphs, lists and pictures, and the
  three-across picture row is a table (survives pasting into email); `help.css` gained `table.pic-row`. Picture slots
  under `images/access/`. Later the same day: Greg wrote more and added six pictures; the row became a column (the
  `pic-row` style is gone); Claude tidied the page, added a suggested-moves section (Greg's text, checked against
  `MoveRanking`) and a five-step Quick Start (draft; its eye location and status-line summary not checked in the app).
- Pictures (2026-12-03): Greg's screen runs at 1x, so capture at 1:1 and set `width` to the real pixel width, at most
  820 (the text column); halving a 1x capture blurred it. Narrow the grid with TermPoint's Zoom or fold days before
  capturing rather than shrinking in Paint. Captions now 13px italic in the text colour (`help.css`, all pages).
- `access.html` finished (2026-12-07, 9d6f104): Greg's tips and Schedule View pictures; pictures sit after their
  bullets, not inside them (a list's indent would scale them down and blur them); Greg confirmed the Quick Start is
  right. The comment above `grid_labeled.png` in `schedule-grid.html` still says 2x and width 900: replace it with
  the 1:1 rule above when the picture arrives.
- What's new (2026-12-07): Greg approved Claude's draft as a starting point and edits it in `AppAnnouncements.cs`:
  the approved Save line, then Access watches, dragging meetings, smaller improvements; the link is the Access help
  page, not a video (it exists; a video can go on the page later). The banner link now goes through
  `HelpArticles.Open`, so it takes a Help file name as well as a URL.
- Greg then rewrote it (2026-12-07): his Changed behavior (bold) and Multi-stage undo bullets replace the approved
  Save bullet, so `HistoryText.WhatsNew` is gone. The banner renders InlineFormatter markup and wraps; the formatter
  drops leading spaces, so bullets sit flush left (Greg: fine).
- Greg, 2026-12-07: demo data and the first-time Access tour deferred out of 1.2.5 (now a backlog line); the help page
  and Greg's video teach Access. The video is uploaded at 4K, scaled up from a 1080p recording (ffmpeg, nearest
  neighbour, exactly x2): YouTube's 720p of a 1080p upload blurred the text; a 1440p-or-larger upload gets its
  better encoding. Next videos: record a smaller area or with TermPoint zoomed so the text is larger.
- Greg, 2026-12-07: the labeled Schedule View picture taken out of 1.2.5; its placeholder removed from
  `schedule-grid.html` and the work put in the backlog under "Renovate Help". The entry is closed.
- The app's file-pane previewer shows HTML alone (no `help.css`, no pictures); check pages in the browser pane.
</details>

<details>
<summary>Dead ends</summary>

None yet.

</details>

<details>
<summary>Technical issues</summary>

- Found 2026-12-03: the Help flyout's topic list (`HelpViewModel`) links only getting-started, navigating,
  schedule-grid-filters, rooming-tool, multi-user and access. `schedule-grid.html`, `managing-sections.html`,
  `section-editing-tips.html` and `schedule-grid-detail.html` are linked from nowhere (no topic, no HelpMarker, no
  page link), so fixes A-D and F couldn't be reached. Fixed 2026-12-03 (Greg: add all three): topics after Navigating,
  in `HelpViewModel.BuildTopicTree`; the two pages' "video coming soon" developer placeholders removed; Schedule View's
  <title> matches its heading. `schedule-grid-detail.html` (a stub) stays unlisted.

</details>
