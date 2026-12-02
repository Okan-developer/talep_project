using System.Data.Common;

namespace TalepYonetim.SharedKernel;

/// <summary>
/// The database transaction of the current request, shared across modules (one scoped instance per
/// request). The module that starts a business operation sets <see cref="Current"/>; event handlers of
/// other modules join it, so their writes commit or roll back together with the operation
/// (docs/architecture.md: event handlers run in the same transaction).
/// </summary>
public sealed class ModuleTransaction
{
    private DbTransaction? _current;

    /// <summary>The open transaction, or <c>null</c> outside an operation.</summary>
    public DbTransaction? Current => _current;

    /// <summary>Makes <paramref name="transaction"/> the current one until the returned scope ends.</summary>
    public IDisposable Begin(DbTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (_current is not null)
        {
            throw new InvalidOperationException("A module transaction is already open in this scope.");
        }

        _current = transaction;
        return new Scope(this);
    }

    /// <summary>The open transaction; a handler that must write atomically with its operation calls this.</summary>
    public DbTransaction Require() =>
        _current ?? throw new InvalidOperationException("This write must run inside a module transaction.");

    private sealed class Scope(ModuleTransaction owner) : IDisposable
    {
        public void Dispose() => owner._current = null;
    }
}
