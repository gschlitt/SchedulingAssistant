using System.Collections.ObjectModel;

namespace TermPoint.Helpers;

/// <summary>
/// Brings a bound <see cref="ObservableCollection{T}"/> in line with a freshly built list while touching as few items
/// as possible. Replacing a bound collection wholesale makes the ItemsControl throw away and rebuild every item's
/// controls, and the layout pass that follows measures them all again: on the Workload panel that cost about 650 ms
/// per grid drop with many subjects in focus (2026-11-28). Items that are unchanged keep their instance, so their
/// controls survive; only changed, added and removed items raise collection notifications.
/// </summary>
public static class CollectionReconciler
{
    /// <summary>
    /// Makes <paramref name="target"/> hold, in order, an item for every item of <paramref name="fresh"/>: an
    /// existing item with the same key whose content is the same is kept; one whose content differs is replaced by
    /// the fresh item (after <paramref name="carryOver"/> copies view state such as an expanded note); anything else
    /// is inserted, and items no longer present are removed.
    /// </summary>
    /// <typeparam name="T">The item type.</typeparam>
    /// <param name="target">The bound collection to update in place.</param>
    /// <param name="fresh">The newly built items, in display order; keys must be unique.</param>
    /// <param name="key">An item's identity (for example an instructor ID).</param>
    /// <param name="sameContent">True when the existing item (first) shows exactly what the fresh item (second) would.</param>
    /// <param name="carryOver">Optional: copies view-only state from the replaced item (first) to its replacement (second).</param>
    /// <exception cref="ArgumentNullException">Any argument other than <paramref name="carryOver"/> is null.</exception>
    public static void Reconcile<T>(ObservableCollection<T> target, IReadOnlyList<T> fresh, Func<T, string> key,
        Func<T, T, bool> sameContent, Action<T, T>? carryOver = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(fresh);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(sameContent);

        for (int i = 0; i < fresh.Count; i++)
        {
            var item = fresh[i];
            var itemKey = key(item);

            if (i < target.Count && key(target[i]) != itemKey)
            {
                // Is this item further down the old list? Then the rows in between were removed (or moved: a moved
                // row is simply inserted again when its turn comes). Otherwise it is new here.
                int found = -1;
                for (int j = i + 1; j < target.Count; j++)
                    if (key(target[j]) == itemKey) { found = j; break; }

                if (found < 0) { target.Insert(i, item); continue; }
                for (int j = found - 1; j >= i; j--) target.RemoveAt(j);
            }

            if (i == target.Count) { target.Add(item); continue; }

            var existing = target[i];
            if (sameContent(existing, item)) continue;
            carryOver?.Invoke(existing, item);
            target[i] = item;
        }

        while (target.Count > fresh.Count) target.RemoveAt(target.Count - 1);
    }
}
