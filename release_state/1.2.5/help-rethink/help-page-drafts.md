# Help-page fixes for 1.2.5: approved by Greg 2026-12-03, applied

Step 2 of the plan (help pages out of date). Each draft says the page, what it replaces, and the new text (HTML as it
would go in). All approved as written and applied.

## A. `managing-sections.html`, Editing an Existing Section

Replaces: "Changes are saved automatically as you type (most fields) or when you confirm a picker selection."

> Click **Apply** to keep your changes to the section. Colleagues see them only after you press **Save**; until then
> you can undo section changes with Ctrl+Z. If you close TermPoint with unsaved changes, it asks whether to save them.

## B. `managing-sections.html`, Deleting a Section (the warning box)

Replaces: "Deletion cannot be undone. If you need to temporarily remove a section from the view, consider changing its
meeting type to a filtered-out value instead."

> Until you press **Save**, Ctrl+Z brings back a deleted section. Once saved, a deletion cannot be undone. If you need
> to temporarily remove a section from the view, consider changing its meeting type to a filtered-out value instead.

## C. `schedule-grid.html`, new section "Moving a Meeting" (after Selecting a Section)

> Drag a section's line in a tile to move that meeting to another time or day. While you drag, an outline shows where
> it will land and a label shows the new time. Release to drop it, or press Esc to cancel.
>
> - Meetings of the same section that start at the same time move together, up or down only. Hold **Alt** (**Option**
>   on a Mac) to move just the one you are dragging, including to another day.
> - Meetings snap to your legal start times. Hold **Shift** to move in 5-minute steps.
> - You can't drag while a section is open in the Section List, or in reader mode.
> - To change a meeting's length, or to create a section, use the Section List.
>
> Like any section change, a move reaches colleagues when you press **Save**, and Ctrl+Z undoes it.

## D. `schedule-grid.html`, Right-click Context Menu (the list is out of date: it names Edit, Copy and View Instructor Overlay)

> Right-clicking a section's line shows its details at the top: its instructors' full names, its section type,
> delivery type and tags. Below them are quick actions:
>
> - **Assign Instructor**, **Assign Room**, **Assign Tag**, **Set Flag**: change the section without opening it
> - **Mark Section**: frame the section in orange in both views, to keep track of it while you rearrange (marks are
>   never saved; **Clear All Marks** removes them)
> - **Show sections with the same tags**
> - With an access watch open, items for that watch, such as **Overlaps with…** (see Access Watches)

The short "Right-Click Context Menu" paragraph in `schedule-grid-detail.html` stays (it is already general).

## E. `schedule-grid-filters.html`, after the "any of the checked tags" example

> With **any of the checked tags** and two or more tags ticked, a section line that carries two or more of them gets
> two small blue tags at its right edge; hover over them to see which. **Clear all tags**, at the top of the Tags
> list, unticks every tag.

## F. `section-editing-tips.html`, new short section "Meetings That Don't Run Every Week"

> Set a meeting's frequency to **Custom** and type the weeks it runs: a single week (3), a list (1,4,7), a range (1-5),
> or a week to the end of term (8+). Mix them freely: 1-3, 6, 10+. Hover over the box for examples.

## G. `multi-user.html`, new bullet after the reader/writer bullet

> A writer's changes reach readers only when the writer presses **Save**.
