using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TalepYonetim.Requests.Domain;

namespace TalepYonetim.Requests.Infrastructure;

/// <summary>
/// Gives out the next number of a year inside the caller's transaction (BR-13; plan 0004, risk 2). The
/// upsert locks the year's counter row until the transaction ends, so concurrent requests queue up and
/// get consecutive numbers; a rolled-back request gives its number back. Raw SQL because EF cannot
/// express an upsert with RETURNING; the only value is a parameter.
/// </summary>
public sealed class RequestNumberGenerator(RequestsDbContext db)
{
    public async Task<RequestNumber> NextAsync(int year, CancellationToken cancellationToken)
    {
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction()
            ?? throw new InvalidOperationException("A request number is taken only inside the creating transaction.");

        await using var command = transaction.Connection!.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            """
            INSERT INTO requests.request_number_counter (year, last_value) VALUES (@year, 1)
            ON CONFLICT (year) DO UPDATE SET last_value = request_number_counter.last_value + 1
            RETURNING last_value
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "year";
        parameter.Value = year;
        command.Parameters.Add(parameter);

        var next = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
        return new RequestNumber(year, next);
    }
}
