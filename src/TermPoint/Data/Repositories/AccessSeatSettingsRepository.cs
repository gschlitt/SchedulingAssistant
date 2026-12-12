using System.Globalization;

namespace TermPoint.Data.Repositories;

/// <summary>
/// SQLite-backed <see cref="IAccessSeatSettingsRepository"/>: one row of <c>AppConfiguration</c> (already a readable
/// key/value table, so no new columns or tables).
/// </summary>
public class AccessSeatSettingsRepository(IDatabaseContext db) : IAccessSeatSettingsRepository
{
    /// <inheritdoc/>
    public int GetOveragePercent()
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "SELECT value FROM AppConfiguration WHERE key = $k";
        cmd.AddParam("$k", IAccessSeatSettingsRepository.OverageKey);
        var text = (cmd.ExecuteScalar() as string)?.Trim();
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var percent) ? Math.Max(0, percent) : 0;
    }

    /// <inheritdoc/>
    public void SetOveragePercent(int percent, System.Data.Common.DbTransaction? tx = null)
    {
        if (percent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(percent), "The overage is a percent from 0 to 100.");
        db.MarkDirty();
        using var cmd = db.Connection.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO AppConfiguration (key, value) VALUES ($k, $v)
            ON CONFLICT(key) DO UPDATE SET value = $v
            """;
        cmd.AddParam("$k", IAccessSeatSettingsRepository.OverageKey);
        cmd.AddParam("$v", percent.ToString(CultureInfo.InvariantCulture));
        cmd.ExecuteNonQuery();
    }
}
