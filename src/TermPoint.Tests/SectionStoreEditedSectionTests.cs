using Moq;
using TermPoint.Data.Repositories;
using TermPoint.Models;
using TermPoint.Services;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="SectionStore.EditedSectionId"/>: the hint a grid save passes so the section list replaces one card
/// instead of rebuilding them all. It must be readable only while <see cref="SectionStore.SectionsChanged"/> runs, so
/// a later plain reload (an insert, a delete, an external writer) is never mistaken for a one-section edit.
/// </summary>
public sealed class SectionStoreEditedSectionTests
{
    /// <summary>The hint is seen during the event, null after it, and null for a reload that names no section.</summary>
    [Fact]
    public void EditedSectionId_IsSeenDuringTheEventOnly()
    {
        var repo = new Mock<ISectionRepository>();
        repo.Setup(r => r.GetAll("sem")).Returns([new Section { Id = "s1", SemesterId = "sem" }]);
        var store = new SectionStore();
        var seen = new List<string?>();
        store.SectionsChanged += () => seen.Add(store.EditedSectionId);

        store.Reload(repo.Object, ["sem"], "s1");
        Assert.Null(store.EditedSectionId);

        store.Reload(repo.Object, ["sem"]);

        Assert.Equal(["s1", null], seen);
    }

    /// <summary>A subscriber that throws still leaves the hint cleared, so it cannot leak into the next reload.</summary>
    [Fact]
    public void EditedSectionId_IsClearedWhenASubscriberThrows()
    {
        var repo = new Mock<ISectionRepository>();
        repo.Setup(r => r.GetAll(It.IsAny<string>())).Returns([]);
        var store = new SectionStore();
        store.SectionsChanged += () => throw new InvalidOperationException("subscriber failed");

        Assert.Throws<InvalidOperationException>(() => store.Reload(repo.Object, ["sem"], "s1"));
        Assert.Null(store.EditedSectionId);
    }
}
