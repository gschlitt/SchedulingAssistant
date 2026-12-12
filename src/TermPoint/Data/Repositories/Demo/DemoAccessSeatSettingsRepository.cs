namespace TermPoint.Data.Repositories.Demo;

/// <summary>
/// In-memory demo implementation of <see cref="IAccessSeatSettingsRepository"/>. Starts at 0; the value lives only
/// until the page reloads.
/// </summary>
public class DemoAccessSeatSettingsRepository : IAccessSeatSettingsRepository
{
    private int _percent;

    /// <inheritdoc/>
    public int GetOveragePercent() => _percent;

    /// <inheritdoc/>
    public void SetOveragePercent(int percent, System.Data.Common.DbTransaction? tx = null)
    {
        if (percent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(percent), "The overage is a percent from 0 to 100.");
        _percent = percent;
    }
}
