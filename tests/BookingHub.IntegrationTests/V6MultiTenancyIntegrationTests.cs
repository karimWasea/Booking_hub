using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Modules.Tenants.Contracts;
using BookingHub.Testing.Shared;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Shouldly;

namespace BookingHub.IntegrationTests;

/// <summary>
/// End-to-end verification of V6 Tasks T53 through T60:
/// Roles & Policies, Tenants onboarding, User invites, Tenant resolution,
/// EF Global Query Filters, PostgreSQL Row-Level Security (Raw SQL),
/// Per-tenant search markup, and Per-tenant Rate Limiting (429).
/// </summary>
public sealed class V6MultiTenancyIntegrationTests(BookingApiFactory factory) : IClassFixture<BookingApiFactory>
{
    [Fact]
    public async Task T53_T54_PlatformAdmin_CanOnboardTenant_WhileOtherRolesAreForbidden()
    {
        using HttpClient adminClient = factory.CreateClientWithRoles(BookingHubRoles.PlatformAdmin);
        using HttpClient tenantAdminClient = factory.CreateClientForTenant(
            BookingApiFactory.DefaultTestTenantId,
            BookingHubRoles.TenantAdmin);
        using HttpClient agentClient = factory.CreateClientForTenant(
            BookingApiFactory.DefaultTestTenantId,
            BookingHubRoles.Agent);
        using HttpClient guestClient = factory.CreateClientForTenant(
            BookingApiFactory.DefaultTestTenantId,
            BookingHubRoles.Guest);

        string slug = $"oasis-{Guid.NewGuid():N}"[..20];
        object payload = new { name = "Oasis Travel", slug, plan = "Enterprise" };

        (await tenantAdminClient.PostAsJsonAsync("/tenants", payload)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await agentClient.PostAsJsonAsync("/tenants", payload)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await guestClient.PostAsJsonAsync("/tenants", payload)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        HttpResponseMessage createdResp = await adminClient.PostAsJsonAsync("/tenants", payload);
        createdResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        TenantResponse? tenant = await createdResp.Content.ReadFromJsonAsync<TenantResponse>(BookingApiFactory.JsonOptions);
        tenant.ShouldNotBeNull();
        tenant.Slug.ShouldBe(slug);
        tenant.Plan.ShouldBe("Enterprise");
        tenant.Status.ShouldBe("Active");

        // Duplicate slug returns 409 Conflict
        (await adminClient.PostAsJsonAsync("/tenants", payload)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task T55_TenantAdmin_CanInviteAgent_AndMembershipIsPersisted()
    {
        using HttpClient adminClient = factory.CreateClientWithRoles(BookingHubRoles.PlatformAdmin);
        string slug = $"invite-{Guid.NewGuid():N}"[..20];
        HttpResponseMessage createTenantResp = await adminClient.PostAsJsonAsync("/tenants", new
        {
            name = "Invite Agency",
            slug,
            plan = "Professional"
        });
        createTenantResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        TenantResponse tenant = (await createTenantResp.Content.ReadFromJsonAsync<TenantResponse>(BookingApiFactory.JsonOptions))!;

        using HttpClient tenantAdminClient = factory.CreateClientForTenant(tenant.Id, BookingHubRoles.TenantAdmin);
        using HttpClient agentClient = factory.CreateClientForTenant(tenant.Id, BookingHubRoles.Agent);

        // Agents cannot invite other members (403)
        HttpResponseMessage forbiddenInvite = await agentClient.PostAsJsonAsync("/tenants/members/invite", new
        {
            email = "blocked@inviteagency.com",
            firstName = "No",
            lastName = "Perm",
            role = "agent"
        });
        forbiddenInvite.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Tenant admin invites an agent (201)
        HttpResponseMessage inviteResp = await tenantAdminClient.PostAsJsonAsync("/tenants/members/invite", new
        {
            email = "sara.agent@inviteagency.com",
            firstName = "Sara",
            lastName = "Ali",
            role = "agent"
        });
        inviteResp.StatusCode.ShouldBe(HttpStatusCode.Created);

        TenantMembershipResponse? membership =
            await inviteResp.Content.ReadFromJsonAsync<TenantMembershipResponse>(BookingApiFactory.JsonOptions);
        membership.ShouldNotBeNull();
        membership.TenantId.ShouldBe(tenant.Id);
        membership.Email.ShouldBe("sara.agent@inviteagency.com");
        membership.Role.ShouldBe("agent");

        // Verify GET /tenants/members returns the invited member
        HttpResponseMessage listResp = await tenantAdminClient.GetAsync("/tenants/members");
        listResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        List<TenantMembershipResponse>? members =
            await listResp.Content.ReadFromJsonAsync<List<TenantMembershipResponse>>(BookingApiFactory.JsonOptions);
        members.ShouldNotBeNull();
        members.ShouldContain(m => m.Email == "sara.agent@inviteagency.com");
    }

    [Fact]
    public async Task T56_TenantScopedEndpoint_WithoutTenantClaim_Returns403TenantRequired()
    {
        // Authenticated agent token WITHOUT tenant_id claim
        using HttpClient noTenantAgent = factory.CreateClientWithRoles(BookingHubRoles.Agent);

        HttpResponseMessage response = await noTenantAgent.GetAsync($"/bookings/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync();
        body.ShouldContain("Tenant.Required");
    }

    [Fact]
    public async Task T57_T58_BookingIsolation_EfGlobalFilterReturns404_AndPostgresRlsBlocksRawSql()
    {
        using HttpClient adminClient = factory.CreateClientWithRoles(BookingHubRoles.PlatformAdmin);

        // Create a hotel & room type as platform-admin
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(adminClient, "IsolationCity", stars: 5);
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(adminClient, hotel.Id, 200m, 5);

        Guid tenantA = Guid.CreateVersion7();
        Guid tenantB = Guid.CreateVersion7();

        using HttpClient clientA = factory.CreateClientForTenant(tenantA, BookingHubRoles.Agent);
        using HttpClient clientB = factory.CreateClientForTenant(tenantB, BookingHubRoles.Agent);

        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 14);
        DateOnly checkOut = checkIn.AddDays(2);

        // Tenant A creates a booking
        HttpResponseMessage createResp = await BookingTestHelpers.PostBookingAsync(
            clientA,
            roomType.Id,
            checkIn,
            checkOut,
            guests: 2,
            guestName: "Tenant A Traveler",
            guestEmail: "traveler@tenanta.com");
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse bookingA = (await createResp.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;

        // T57: Tenant A can read its own booking (200 OK)
        (await clientA.GetAsync($"/bookings/{bookingA.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // T57: Tenant B CANNOT read Tenant A's booking by ID -> 404 Not Found
        (await clientB.GetAsync($"/bookings/{bookingA.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // T58: Raw SQL test using a non-superuser PostgreSQL role proves DB-engine RLS isolation!
        await using NpgsqlConnection adminConn = new(factory.PostgresConnectionString);
        await adminConn.OpenAsync();

        await using (NpgsqlCommand setupRole = new("""
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'bookinghub_rls_tester') THEN
                    CREATE ROLE bookinghub_rls_tester LOGIN PASSWORD 'rls_test_pwd' NOSUPERUSER NOBYPASSRLS;
                END IF;
            END $$;
            GRANT USAGE ON SCHEMA booking TO bookinghub_rls_tester;
            GRANT SELECT ON booking.bookings TO bookinghub_rls_tester;
            """, adminConn))
        {
            await setupRole.ExecuteNonQueryAsync();
        }

        NpgsqlConnectionStringBuilder rlsConnBuilder = new(factory.PostgresConnectionString)
        {
            Username = "bookinghub_rls_tester",
            Password = "rls_test_pwd"
        };

        await using NpgsqlConnection rlsConn = new(rlsConnBuilder.ConnectionString);
        await rlsConn.OpenAsync();

        // As Tenant A -> sees bookingA
        await using (NpgsqlCommand setA = new(
            "SELECT set_config('app.bypass_rls', 'false', false), set_config('app.tenant_id', @tid, false);",
            rlsConn))
        {
            setA.Parameters.AddWithValue("@tid", tenantA.ToString());
            await setA.ExecuteNonQueryAsync();
        }

        await using (NpgsqlCommand countA = new(
            """SELECT COUNT(*) FROM booking.bookings WHERE "Id" = @id;""",
            rlsConn))
        {
            countA.Parameters.AddWithValue("@id", bookingA.Id);
            long visibleToA = Convert.ToInt64(await countA.ExecuteScalarAsync());
            visibleToA.ShouldBe(1L);
        }

        // As Tenant B -> PostgreSQL RLS hides bookingA even on raw SQL!
        await using (NpgsqlCommand setB = new(
            "SELECT set_config('app.bypass_rls', 'false', false), set_config('app.tenant_id', @tid, false);",
            rlsConn))
        {
            setB.Parameters.AddWithValue("@tid", tenantB.ToString());
            await setB.ExecuteNonQueryAsync();
        }

        await using (NpgsqlCommand countB = new(
            """SELECT COUNT(*) FROM booking.bookings WHERE "Id" = @id;""",
            rlsConn))
        {
            countB.Parameters.AddWithValue("@id", bookingA.Id);
            long visibleToB = Convert.ToInt64(await countB.ExecuteScalarAsync());
            visibleToB.ShouldBe(0L);
        }
    }

    [Fact]
    public async Task T59_PerTenantSettings_SearchAppliesTenantMarkupAndCurrency()
    {
        using HttpClient adminClient = factory.CreateClientWithRoles(BookingHubRoles.PlatformAdmin);

        // Onboard a tenant
        string slug = $"markup-{Guid.NewGuid():N}"[..20];
        HttpResponseMessage tenantResp = await adminClient.PostAsJsonAsync("/tenants", new
        {
            name = "Markup Agency",
            slug,
            plan = "Professional"
        });
        tenantResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        TenantResponse tenant = (await tenantResp.Content.ReadFromJsonAsync<TenantResponse>(BookingApiFactory.JsonOptions))!;

        // Create a hotel in a unique city with base price 100.00 USD
        string city = $"MarkupCity-{Guid.NewGuid():N}"[..24];
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(adminClient, city, stars: 4);
        await BookingTestHelpers.CreateRoomTypeAsync(adminClient, hotel.Id, pricePerNight: 100.00m, count: 5);

        // Tenant Admin updates settings to 20% markup and EUR currency
        using HttpClient tenantAdminClient = factory.CreateClientForTenant(tenant.Id, BookingHubRoles.TenantAdmin);
        HttpResponseMessage putResp = await tenantAdminClient.PutAsJsonAsync("/tenant/settings", new
        {
            currency = "EUR",
            markupPercent = 20.0m,
            language = "en",
            enabledProviders = new[] { "direct", "hotelbeds" }
        });
        putResp.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Verify GET /tenant/settings reflects the update
        TenantSettingsDto? settings = await tenantAdminClient.GetFromJsonAsync<TenantSettingsDto>(
            "/tenant/settings",
            BookingApiFactory.JsonOptions);
        settings.ShouldNotBeNull();
        settings.Currency.ShouldBe("EUR");
        settings.MarkupPercent.ShouldBe(20.0m);

        // Anonymous search sees base price 100.00 USD
        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 21);
        DateOnly checkOut = checkIn.AddDays(2);
        using HttpClient anonClient = factory.CreateUnauthenticatedClient();
        PagedResponse<HotelSearchItemResponse> anonSearch =
            await BookingTestHelpers.SearchAsync(anonClient, city, checkIn, checkOut, guests: 2);
        anonSearch.Items.ShouldHaveSingleItem();
        anonSearch.Items[0].RoomTypes[0].PricePerNight.ShouldBe(100.00m);
        anonSearch.Items[0].RoomTypes[0].Currency.ShouldBe("USD");

        // Tenant agent search sees 120.00 EUR (+20% markup)
        using HttpClient agentClient = factory.CreateClientForTenant(tenant.Id, BookingHubRoles.Agent);
        PagedResponse<HotelSearchItemResponse> tenantSearch =
            await BookingTestHelpers.SearchAsync(agentClient, city, checkIn, checkOut, guests: 2);
        tenantSearch.Items.ShouldHaveSingleItem();
        tenantSearch.Items[0].RoomTypes[0].PricePerNight.ShouldBe(120.00m);
        tenantSearch.Items[0].RoomTypes[0].Currency.ShouldBe("EUR");
    }

    [Fact]
    public async Task T60_PerTenantRateLimiting_Returns429WithRetryAfter_WithoutAffectingOtherTenants()
    {
        using WebApplicationFactory<Program> rateLimitedFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("RateLimiting:Enabled", "true");
            builder.UseSetting("RateLimiting:PermitLimitPerMinute", "3");
            builder.UseSetting("RateLimiting:WindowSeconds", "60");
        });

        Guid tenantA = Guid.CreateVersion7();
        Guid tenantB = Guid.CreateVersion7();

        using HttpClient clientA = rateLimitedFactory.CreateClient();
        clientA.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            factory.CreateJwtToken([BookingHubRoles.Agent], tenantId: tenantA.ToString()));

        using HttpClient clientB = rateLimitedFactory.CreateClient();
        clientB.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            factory.CreateJwtToken([BookingHubRoles.Agent], tenantId: tenantB.ToString()));

        // First 3 requests for Tenant A succeed
        for (int i = 0; i < 3; i++)
        {
            (await clientA.GetAsync("/hotels")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        // 4th request for Tenant A is rate-limited -> 429 Too Many Requests
        HttpResponseMessage limitedResp = await clientA.GetAsync("/hotels");
        limitedResp.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limitedResp.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        limitedResp.Headers.Contains("Retry-After").ShouldBeTrue();

        // Tenant B has its own partition -> still succeeds (200 OK)!
        (await clientB.GetAsync("/hotels")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
