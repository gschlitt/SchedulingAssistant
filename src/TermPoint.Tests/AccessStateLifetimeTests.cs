using Microsoft.Extensions.DependencyInjection;
using TermPoint.Data;
using TermPoint.Data.Repositories;
using TermPoint.Services;
using TermPoint.Services.Access;
using Xunit;

namespace TermPoint.Tests;

/// <summary>
/// <see cref="AccessState"/> lives only as long as the services of one database. The checkout service's save signals
/// outlive them (one <c>App.Checkout</c> for the whole run), so the state must stop listening when its container is
/// disposed. Otherwise the first save after a rebuild (the wizard's finish, a database switch) reaches the old state,
/// whose listeners read the old, closed connection: "ExecuteScalar can only be called when the connection is open"
/// (field crash, 2026-12-03, at the end of the startup wizard).
/// <para>
/// Each test builds a container the way <c>App.ConfigureServices</c> does: the database context and the state are
/// made by factories, so disposing the container closes the connection and disposes the state. A listener on
/// <see cref="AccessState.Changed"/> reads the access-checks set-up flag, as <c>AccessCheckViewModel</c> does.
/// The save signals' <c>SaveCompleted</c> is posted to the UI thread by the checkout service; <see cref="_posted"/>
/// stands in for that queue, so a test can dispose the container between the post and the run.
/// </para>
/// </summary>
public sealed class AccessStateLifetimeTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"access_lifetime_{Guid.NewGuid():N}");
    private readonly SectionHistoryTests.FakeSignals _signals = new();
    private readonly List<Action> _posted = new();

    /// <summary>Creates the temp folder the tests' databases go in.</summary>
    public AccessStateLifetimeTests() => Directory.CreateDirectory(_tempDir);

    /// <summary>Deletes the temp folder.</summary>
    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>One database's services, and how many times its state said it changed.</summary>
    private sealed class Session(ServiceProvider services, AccessState state)
    {
        /// <summary>The container (disposing it closes the database, as <c>App.ReleaseServices</c> does).</summary>
        public ServiceProvider Services { get; } = services;
        /// <summary>The database's access state.</summary>
        public AccessState State { get; } = state;
        /// <summary>The number of <see cref="AccessState.Changed"/> events heard.</summary>
        public int ChangedCount { get; set; }
    }

    /// <summary>
    /// Builds one database's container, registered as the app registers it, resolves its state and adds the
    /// listener that reads the database on every change.
    /// </summary>
    /// <param name="name">The database file's name, inside the temp folder.</param>
    /// <returns>The session.</returns>
    private Session Open(string name)
    {
        var path = Path.Combine(_tempDir, name);
        var services = new ServiceCollection();
        services.AddSingleton<IDatabaseContext>(_ => new DatabaseContext(path));
        services.AddSingleton<SectionStore>();
        services.AddSingleton<GridChangeNotifier>();
        services.AddSingleton<ISectionRepository>(sp => new SectionRepository(sp.GetRequiredService<IDatabaseContext>()));
        services.AddSingleton<ICourseRepository>(sp => new CourseRepository(sp.GetRequiredService<IDatabaseContext>()));
        services.AddSingleton<ISchedulingEnvironmentRepository>(sp =>
            new SchedulingEnvironmentRepository(sp.GetRequiredService<IDatabaseContext>()));
        services.AddSingleton<IAccessChecksSetupRepository>(sp =>
            new AccessChecksSetupRepository(sp.GetRequiredService<IDatabaseContext>()));
        services.AddSingleton<ISaveSignals>(_signals);
        services.AddSingleton<AccessState>(sp => new AccessState(
            sp.GetRequiredService<SectionStore>(),
            sp.GetRequiredService<GridChangeNotifier>(),
            sp.GetRequiredService<ISectionRepository>(),
            sp.GetRequiredService<ICourseRepository>(),
            sp.GetRequiredService<ISchedulingEnvironmentRepository>(),
            sp.GetRequiredService<IAccessChecksSetupRepository>(),
            sp.GetService<ISaveSignals>(),
            sp.GetRequiredService<IDatabaseContext>().ChangeLog));

        var provider = services.BuildServiceProvider();
        var session = new Session(provider, provider.GetRequiredService<AccessState>());
        var setup = provider.GetRequiredService<IAccessChecksSetupRepository>();
        session.State.Changed += () =>
        {
            session.ChangedCount++;
            _ = setup.IsSetUp();   // what AccessCheckViewModel.OnStateChanged reads
        };
        return session;
    }

    /// <summary>A save finishes: its <c>SaveCompleted</c> is posted, as the checkout service posts it.</summary>
    private void PostSaveCompleted() => _posted.Add(_signals.RaiseSaveCompleted);

    /// <summary>Runs what was posted, in order, as the UI thread would.</summary>
    private void RunPosted()
    {
        var jobs = _posted.ToList();
        _posted.Clear();
        foreach (var job in jobs) job();
    }

    [Fact]
    public void WhileOpen_ASave_ReachesTheState()
    {
        var session = Open("a.db");

        PostSaveCompleted();
        RunPosted();

        Assert.Equal(1, session.ChangedCount);
        session.Services.Dispose();
    }

    [Fact]
    public void TheWizardsFinish_SaveThenRebuild_OldStateIsNotReached()
    {
        // The wizard's finish: a save of the wizard's database, then its services are disposed and rebuilt before the
        // save's posted SaveCompleted runs.
        var wizard = Open("a.db");
        PostSaveCompleted();
        wizard.Services.Dispose();
        var reopened = Open("a.db");

        var ex = Record.Exception(RunPosted);

        Assert.Null(ex);
        Assert.Equal(0, wizard.ChangedCount);
        Assert.Equal(1, reopened.ChangedCount);
        reopened.Services.Dispose();
    }

    [Fact]
    public void AfterADatabaseSwitch_EveryLaterSave_ReachesOnlyTheNewState()
    {
        var first = Open("a.db");
        first.Services.Dispose();
        var second = Open("b.db");

        for (var i = 0; i < 2; i++)
        {
            PostSaveCompleted();
            var ex = Record.Exception(RunPosted);
            Assert.Null(ex);
        }

        Assert.Equal(0, first.ChangedCount);
        Assert.Equal(2, second.ChangedCount);
        second.Services.Dispose();
    }

    [Fact]
    public void DisposingTheContainer_DisposesTheState_AndASecondDisposeIsHarmless()
    {
        var session = Open("a.db");
        session.Services.Dispose();

        Assert.True(session.State.IsDisposed);
        var ex = Record.Exception(session.State.Dispose);
        Assert.Null(ex);
    }
}
