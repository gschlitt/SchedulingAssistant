# Backlog: work not assigned to a release

One line each. `/start-work` turns a line into a ledger entry. Older candidates moved from 1.2.4 are in
[1.2.5/backlog-1.2.5.md](1.2.5/backlog-1.2.5.md).

- **Edit Course's "apply tags to all sections" strips cohort tags** (Access Analyzer Q47, 2026-11-24): it overwrites every section's tags in every semester, so it can remove a watched tag from sections a watch relies on. Existing hazard, kept out of the Access Analyzer build. Detail: Phase 4 of [designs/1.2.5/access-analyzer.md](../designs/1.2.5/access-analyzer.md).
- **Room delete or edit closes an open section card** (found during Undo, 2026-11-26): `RoomListViewModel` Delete and Edit's save reload the Section List without the `OpenCardMessages.WhyRefused` check, so typing in an open card is lost. Small fix (the check the environment-value delete already makes). Detail: [1.2.5/undo/NOTES.md](1.2.5/undo/NOTES.md), Technical issues.
- **Mute instructor and room conflicts** (designed 2026-11-06, never built; moved out of 1.2.4 because it raises `MinimumVersionToWrite`): right-click a red conflict notice to mute it; a light "Conflicts muted" line on both cards unmutes. Detail: Part B of [designs/1.2.5/conflict-muting.md](../designs/1.2.5/conflict-muting.md).
- **Access Analyzer: editor pointer** (moved out of 1.2.5 piece G by Greg, 2026-11-29): "Access: …" lines in the open section card when an unsaved change would make a notice, with Open. Wording approved in round 7. Detail: Phase 3 §5 and round 7 of [designs/1.2.5/access-analyzer.md](../designs/1.2.5/access-analyzer.md).
