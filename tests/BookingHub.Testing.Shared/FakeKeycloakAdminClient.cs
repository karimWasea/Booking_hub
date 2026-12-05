using BookingHub.Modules.Tenants.Application.Abstractions;

namespace BookingHub.Testing.Shared;

/// <summary>
/// Deterministic in-memory stub for <see cref="IKeycloakAdminClient"/> used in integration tests (T55).
/// </summary>
public sealed class FakeKeycloakAdminClient : IKeycloakAdminClient
{
    public Task<string> CreateAndInviteUserAsync(
        Guid tenantId,
        string email,
        string firstName,
        string lastName,
        string role,
        CancellationToken cancellationToken = default) =>
        Task.FromResult($"kc-{Guid.CreateVersion7():N}");
}
