using Avalonia.Styling;

namespace TermPoint.Services;

/// <summary>
/// Describes a new-feature announcement tied to a specific application version.
/// When the user first launches a version that includes this announcement
/// (and they have not already acknowledged it), it is shown in the notification banner.
/// </summary>
/// <param name="SinceVersion">
/// The application version in which this announcement was introduced.
/// Users upgrading from an older version will see it on first launch.
/// </param>
/// <param name="Message">Banner message text — keep to one or two sentences.</param>
/// <param name="LinkText">Optional label for the hyperlink, e.g. "What's new".</param>
/// <param name="LinkUrl">
/// Optional link opened when the user clicks it: an external URL (starting with "http"), or a bare file name in the
/// Help folder (e.g. <c>"access.html"</c>); see <see cref="HelpArticles.Open"/>.
/// </param>
public record VersionedAnnouncement(
    Version SinceVersion,
    string  Message,
    string? LinkText = null,
    string? LinkUrl  = null);

/// <summary>
/// <para>The authoritative list of new-feature announcements shipped with each release.</para>
///
/// <para><b>How to author a new announcement:</b>
/// <list type="number">
///   <item>Add a new <see cref="VersionedAnnouncement"/> entry to <see cref="All"/>,
///   typically in the same PR as the feature it describes.</item>
///   <item>Set <c>SinceVersion</c> to the version being released — it must match
///   <c>&lt;Version&gt;</c> in <c>TermPoint.csproj</c>.</item>
///   <item>Keep the message short (one or two sentences). Link to release notes for detail.</item>
///   <item>Entries are shown oldest-first; users who skip multiple versions see all unseen entries.</item>
///   <item>Old entries may be pruned once no upgrade path could still encounter them.</item>
/// </list>
/// </para>
/// </summary>
public static class AppAnnouncements
{
    /// <summary>
    /// All versioned announcements in ascending version order.
    /// <see cref="AppNotificationService.EnqueueUnseenAnnouncements"/> reads this list
    /// at startup to decide which entries to show.
    /// </summary>
    public static readonly IReadOnlyList<VersionedAnnouncement> All =
    [        
        new VersionedAnnouncement(
            SinceVersion: new Version(1,0,2),
            Message     : "Welcome to TermPoint!"),

       
        new VersionedAnnouncement(
            SinceVersion: new Version(1,2,3),
            Message     : "New in TermPoint 1.2.3: import sections from a spreadsheet (Files → Import Sections), " +
                          "focus on just the subjects you are scheduling (top banner → Subjects), " +
                          "and more flexibility with custom tag selection."),

        new VersionedAnnouncement(
            SinceVersion: new Version(1,2,4),
            Message     : "New in TermPoint 1.2.4:\n" +
            "  •  Color sections by subject: set the colors under the Courses flyout and see them in Section View and Schedule View\n" +
            "  •  Reduce horizontal sprawl by folding away days you don't need in the Schedule View (click or right-click a day's header to see how it works)\n" +
            "  •  Improved file reliability on a shared network drive",
            LinkText     : "Folding Days",
            LinkUrl      :"https://youtu.be/_u7DI5SxxRE"
            ),

        // One bulleted entry, like 1.2.4's (Greg, 2026-11-26). approved wording: the save-behaviour bullet
        // (HistoryText.WhatsNew, Greg 2026-11-26); the other three bullets and the link to the Access help page
        // (Greg, 2026-12-07, drafted by Claude; Greg edits them next).
        new VersionedAnnouncement(
            SinceVersion: new Version(1,2,5),
            Message     : "New in TermPoint 1.2.5:\n" +
            "  •  " + HistoryText.WhatsNew + "\n" +
            "  •  Drag and drop for section editing is now available in Schedule View. Click a section meeting and " +
                          "drag to your desired location. Hold Alt to bring along all meetings for a section, if they start " +
                          "at the same time. Hold Shift to move in 5 minute increments, otherwise your specified start " +
                          "times are used (Configuration/Scheduling).\n" +
            "  •  **Changed behavior:** The Autosave facility has been removed, and TermPoint does not automatically save on exit. " +
                          "Instead it follows the more usual pattern of asking if you want to save on exit. This change " +
                          "was made to support an undo facility (next).\n" +
            "  •  Multi-stage undo: you can now undo most edits with Ctrl-Z and make multiple undos using the edit list, near Save. " +
                          "A list of your edits is maintained since your most recent save is kept, and can be undone, " +
                          "in whole or in part.\n" +
            "  •  Access watches check that students can take every course of a program together without conflicts, " +
                          "point out sections no student in the program can use, and suggest which section to move. " +
                   "Tag the courses, then click the eye beside the tag under Access watch. See the Help section for more. \n" +
            "  •  Smaller improvements: see a section's tag context easily via a right-click on the section, " +
                          "select 'Show sections with same tags', week ranges in Custom frequency, a mark on sections " +
                          "that carry more than one of the tags you're showing, and Clear all tags.",
            LinkText     : "Using Access Watches",
            LinkUrl      : "access.html")
    ];
}
