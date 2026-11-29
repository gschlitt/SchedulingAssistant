using System.Collections.ObjectModel;
using System.Collections.Specialized;
using TermPoint.Helpers;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="CollectionReconciler.Reconcile{T}"/>: the bound list ends up equal to the fresh one in every case, and
/// unchanged items keep their instance (that is the whole point: their controls are not rebuilt).
/// </summary>
public sealed class CollectionReconcilerTests
{
    /// <summary>A test item: a key, displayed content, and a view-only flag that the carry-over copies.</summary>
    private sealed record Item(string Key, string Content)
    {
        public bool Expanded { get; set; }
    }

    /// <summary>Reconciles <paramref name="target"/> to <paramref name="fresh"/> by key and content, carrying Expanded.</summary>
    private static void Run(ObservableCollection<Item> target, params Item[] fresh) =>
        CollectionReconciler.Reconcile(target, fresh, i => i.Key, (a, b) => a.Content == b.Content,
            (old, @new) => @new.Expanded = old.Expanded);

    /// <summary>Builds a collection of items with content "x" for each key.</summary>
    private static ObservableCollection<Item> Of(params string[] keys) => new(keys.Select(k => new Item(k, "x")));

    /// <summary>Nothing changed: no notification at all, every instance kept.</summary>
    [Fact]
    public void Unchanged_RaisesNothingAndKeepsInstances()
    {
        var target = Of("a", "b", "c");
        var before = target.ToList();
        int events = 0;
        target.CollectionChanged += (_, _) => events++;

        Run(target, new Item("a", "x"), new Item("b", "x"), new Item("c", "x"));

        Assert.Equal(0, events);
        Assert.Equal(before, target, ReferenceEqualityComparer.Instance);
    }

    /// <summary>One changed item: one Replace, the others kept, view state carried over.</summary>
    [Fact]
    public void OneChanged_ReplacesOnlyIt_AndCarriesViewState()
    {
        var target = Of("a", "b", "c");
        target[1].Expanded = true;
        var (a, c) = (target[0], target[2]);
        var actions = new List<NotifyCollectionChangedAction>();
        target.CollectionChanged += (_, e) => actions.Add(e.Action);

        Run(target, new Item("a", "x"), new Item("b", "changed"), new Item("c", "x"));

        Assert.Equal([NotifyCollectionChangedAction.Replace], actions);
        Assert.Same(a, target[0]);
        Assert.Same(c, target[2]);
        Assert.Equal("changed", target[1].Content);
        Assert.True(target[1].Expanded);
    }

    /// <summary>Inserts, removals, moves and a shrink all end in the fresh order and content.</summary>
    [Theory]
    [InlineData(new[] { "a", "b", "c" }, new[] { "a", "x", "b", "c" })]   // insert in the middle
    [InlineData(new[] { "a", "b", "c" }, new[] { "z", "a", "b", "c" })]   // insert at the front
    [InlineData(new[] { "a", "b", "c" }, new[] { "a", "c" })]             // remove from the middle
    [InlineData(new[] { "a", "b", "c" }, new[] { "c" })]                  // remove from the front
    [InlineData(new[] { "a", "b", "c" }, new[] { "c", "b", "a" })]        // reverse
    [InlineData(new[] { "a", "b", "c" }, new string[0])]                  // empty
    [InlineData(new string[0], new[] { "a", "b" })]                       // from empty
    [InlineData(new[] { "a", "b", "c", "d" }, new[] { "b", "e", "d", "a" })]
    public void AnyChange_EndsInTheFreshOrder(string[] before, string[] after)
    {
        var target = Of(before);

        Run(target, after.Select(k => new Item(k, "x")).ToArray());

        Assert.Equal(after, target.Select(i => i.Key));
    }

    /// <summary>A removal in the middle keeps the instances on both sides.</summary>
    [Fact]
    public void RemovalInTheMiddle_KeepsTheOthers()
    {
        var target = Of("a", "b", "c");
        var (a, c) = (target[0], target[2]);

        Run(target, new Item("a", "x"), new Item("c", "x"));

        Assert.Same(a, target[0]);
        Assert.Same(c, target[1]);
    }
}
