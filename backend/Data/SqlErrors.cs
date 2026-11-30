using Microsoft.Data.SqlClient;

namespace HumanitarianCrisis.Api.Data;

/// <summary>
/// Finds SQL Server errors anywhere in an exception chain. EF Core's retrying execution strategy
/// wraps transient errors (such as a deadlock victim) in InvalidOperationException or
/// DbUpdateException, so matching only the outer exception type misses them.
/// </summary>
public static class SqlErrors
{
    public const int Deadlock = 1205;
    public const int LockTimeout = 1222;
    public const int ForeignKeyViolation = 547;
    public const int UniqueIndexViolation = 2601;
    public const int UniqueConstraintViolation = 2627;
    public const int ArithmeticOverflow = 8115;

    public static int? Number(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
            if (current is SqlException sql) return sql.Number;
        return null;
    }

    /// <summary>True when the operation lost a concurrency race and can safely be retried by the user.</summary>
    public static bool IsConcurrencyConflict(Exception exception) =>
        Number(exception) is Deadlock or LockTimeout;

    /// <summary>True when a unique index or unique/primary-key constraint rejected the write.</summary>
    public static bool IsUniqueViolation(Exception exception) =>
        Number(exception) is UniqueIndexViolation or UniqueConstraintViolation;

    /// <summary>True when a foreign-key (or other REFERENCE) constraint rejected the write.</summary>
    public static bool IsForeignKeyViolation(Exception exception) =>
        Number(exception) == ForeignKeyViolation;

    /// <summary>True when a value overflowed its SQL Server column type.</summary>
    public static bool IsArithmeticOverflow(Exception exception) =>
        Number(exception) == ArithmeticOverflow;
}
