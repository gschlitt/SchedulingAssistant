using System.Collections;

namespace TermPoint.Services.Access.Guidance;

/// <summary>
/// A list whose items are worked out the first time anyone looks at it (once, thread-safe), for an answer that is slow
/// and often never read. Making one costs nothing; the first read of any member does the work on the reading thread, so
/// read it off the UI thread when the work may be slow.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
/// <param name="work">
/// Works the items out. It runs at most once, possibly long after the list was made, so it must only use data that never
/// changes. An exception it throws is thrown again on every read.
/// </param>
internal sealed class DeferredList<T>(Func<IReadOnlyList<T>> work) : IReadOnlyList<T>
{
    private readonly Lazy<IReadOnlyList<T>> _items = new(work);

    /// <summary>Whether the items have been worked out.</summary>
    internal bool IsWorkedOut => _items.IsValueCreated;

    /// <inheritdoc/>
    public int Count => _items.Value.Count;

    /// <inheritdoc/>
    public T this[int index] => _items.Value[index];

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator() => _items.Value.GetEnumerator();

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
