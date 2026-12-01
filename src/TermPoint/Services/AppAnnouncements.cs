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
/// Optional URL opened when the user clicks the link.
/// Typically a GitHub release page or wiki article.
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
        // (HistoryText.WhatsNew, Greg 2026-11-26) and the access-watch bullet (Greg, 2026-11-24; its last sentence
        // 2026-12-01, when one Mark all conflicts box became a switch per watch).
        new VersionedAnnouncement(
            SinceVersion: new Version(1,2,5),
            Message     : "New in TermPoint 1.2.5:\n" +
            "  •  " + HistoryText.WhatsNew + "\n" +
            "  •  Access watches now mark only conflicts that cost students something: " +
                          "a section no one taking the watch's courses can use, or no way to take every course. " +
                          "To see every conflict of a watch, turn on its conflict switch (→←) in the Access tab.")
    ];
}
