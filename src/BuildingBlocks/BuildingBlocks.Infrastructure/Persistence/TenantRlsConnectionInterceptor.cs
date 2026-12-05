using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BookingHub.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Sets PostgreSQL session variables <c>app.tenant_id</c> and <c>app.bypass_rls</c> on each
/// database connection so PostgreSQL Row-Level Security (RLS) policies enforce tenant isolation
/// at the database engine level (T58).
/// </summary>
public sealed class TenantRlsConnectionInterceptor(ITenantContext tenantContext) : DbCommandInterceptor
{
    private sealed record RlsSessionState(string TenantId, string BypassRls);

    private static readonly ConditionalWeakTable<DbConnection, RlsSessionState> ConnectionStates = new();

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        EnsureRlsSessionConfigured(command.Connection, command.Transaction);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureRlsSessionConfiguredAsync(command.Connection, command.Transaction, cancellationToken);
        return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> NonQueryExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result)
    {
        EnsureRlsSessionConfigured(command.Connection, command.Transaction);
        return base.NonQueryExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureRlsSessionConfiguredAsync(command.Connection, command.Transaction, cancellationToken);
        return await base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
    }

    public override InterceptionResult<object> ScalarExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result)
    {
        EnsureRlsSessionConfigured(command.Connection, command.Transaction);
        return base.ScalarExecuting(command, eventData, result);
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default)
    {
        await EnsureRlsSessionConfiguredAsync(command.Connection, command.Transaction, cancellationToken);
        return await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
    }

    private RlsSessionState BuildDesiredState()
    {
        string tenantId = tenantContext.HasTenant
            ? tenantContext.TenantId!.Value.ToString()
            : string.Empty;

        // Platform admins without a specific tenant scope, or background startup tasks (migrations/seeding),
        // bypass RLS; any request carrying a concrete tenant_id is strictly scoped to that tenant.
        string bypassRls = !tenantContext.HasTenant ? "true" : "false";
        return new RlsSessionState(tenantId, bypassRls);
    }

    private void EnsureRlsSessionConfigured(DbConnection? connection, DbTransaction? transaction)
    {
        if (connection is null || connection.State != ConnectionState.Open)
        {
            return;
        }

        RlsSessionState desired = BuildDesiredState();
        if (ConnectionStates.TryGetValue(connection, out RlsSessionState? current) && current == desired)
        {
            return;
        }

        using DbCommand cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT set_config('app.tenant_id', @tenant_id, false), set_config('app.bypass_rls', @bypass_rls, false);";

        AddParameter(cmd, "@tenant_id", desired.TenantId);
        AddParameter(cmd, "@bypass_rls", desired.BypassRls);

        cmd.ExecuteNonQuery();
        ConnectionStates.AddOrUpdate(connection, desired);
    }

    private async Task EnsureRlsSessionConfiguredAsync(
        DbConnection? connection,
        DbTransaction? transaction,
        CancellationToken cancellationToken)
    {
        if (connection is null || connection.State != ConnectionState.Open)
        {
            return;
        }

        RlsSessionState desired = BuildDesiredState();
        if (ConnectionStates.TryGetValue(connection, out RlsSessionState? current) && current == desired)
        {
            return;
        }

        await using DbCommand cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT set_config('app.tenant_id', @tenant_id, false), set_config('app.bypass_rls', @bypass_rls, false);";

        AddParameter(cmd, "@tenant_id", desired.TenantId);
        AddParameter(cmd, "@bypass_rls", desired.BypassRls);

        await cmd.ExecuteNonQueryAsync(cancellationToken);
        ConnectionStates.AddOrUpdate(connection, desired);
    }

    private static void AddParameter(DbCommand command, string name, string value)
    {
        DbParameter param = command.CreateParameter();
        param.ParameterName = name;
        param.Value = value;
        command.Parameters.Add(param);
    }
}
