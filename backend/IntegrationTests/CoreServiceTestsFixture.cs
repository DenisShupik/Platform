using CoreService.Application.Interfaces;
using CoreService.Application.UseCases;
using IntegrationTests.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Options;
using Shared.Infrastructure.Services;
using Shared.Tests.Dtos;
using Shared.Tests.Services;
using TUnit.Core.Interfaces;

namespace IntegrationTests;

public sealed class CoreServiceTestsFixture<T> : WebApplicationFactory<CoreService.Program>, IAsyncInitializer
{
    public readonly string TestModeratorUsername = typeof(T).Name + "_test_moderator";
    public UserId TestModeratorUserId;
    public readonly string TestUsername = typeof(T).Name + "_test_user";
    public UserId TestUserId;
    public TestUserStatusReader UserStatusReader { get; private set; } = null!;

    [ClassDataSource<InfrastructureFixture>(Shared = SharedType.PerAssembly)]
    public required InfrastructureFixture InfrastructureFixture { get; init; }

    private DbContextConnectionStrings? _connectionStrings;

    public async Task InitializeAsync()
    {
        _connectionStrings = await InfrastructureFixture.CreateDatabaseAsync($"{typeof(T).Name.ToLower()}_platform_db");

        var httpClientHandler = new HttpClientHandler();
        var serviceTokenHandler = new KeycloakAdminTokenService.Handler(
            InfrastructureFixture.KeycloakAdminTokenService)
        {
            InnerHandler = httpClientHandler
        };
        using var httpClient = new HttpClient(serviceTokenHandler);

        var keycloakAdminClient =
            new KeycloakAdminClient(httpClient,
                new OptionsWrapper<KeycloakOptions>(InfrastructureFixture.KeycloakOptions));

        TestUserId = await keycloakAdminClient.CreateUserAsync(new CreateUserRequestBody
        {
            Username = TestUsername,
            FirstName = "Иван",
            LastName = "Иванов",
            Email = $"{TestUsername}@app.com",
            Enabled = true,
            Credentials =
            [
                new()
                {
                    Type = "password",
                    Value = "12345678",
                    Temporary = false
                }
            ]
        }, CancellationToken.None);

        TestModeratorUserId = await keycloakAdminClient.CreateUserAsync(new CreateUserRequestBody
        {
            Username = TestModeratorUsername,
            FirstName = "Петр",
            LastName = "Петров",
            Email = $"{TestModeratorUsername}@app.com",
            Enabled = true,
            Credentials =
            [
                new()
                {
                    Type = "password",
                    Value = "12345678",
                    Temporary = false
                }
            ]
        }, CancellationToken.None);

        await using var scope = Services.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<BootstrapPlatformAdministratorsCommandHandler>();
        await handler.HandleAsync(
            new BootstrapPlatformAdministratorsCommand
            {
                UserIds = [TestModeratorUserId],
                BootstrappedAt = DateTime.UtcNow
            },
            CancellationToken.None);
    }

    protected override void ConfigureWebApplicationBuilder(IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(_connectionStrings);

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["KeycloakOptions:MetadataAddress"] = InfrastructureFixture.KeycloakOptions.MetadataAddress,
            ["KeycloakOptions:Issuer"] = InfrastructureFixture.KeycloakOptions.Issuer,
            ["KeycloakOptions:Audience"] = InfrastructureFixture.KeycloakOptions.Audience,
            ["KeycloakOptions:InternalAudience"] = InfrastructureFixture.KeycloakOptions.InternalAudience,
            ["KeycloakOptions:Realm"] = InfrastructureFixture.KeycloakOptions.Realm,
            ["ServiceAccountOptions:ClientId"] = InfrastructureFixture.InternalApiOptions.CoreServiceClientId,
            ["ServiceAccountOptions:ClientSecret"] = "core-service-development-secret",
            ["RabbitMqOptions:Host"] = InfrastructureFixture.RabbitMqOptions.Host,
            ["RabbitMqOptions:Username"] = InfrastructureFixture.RabbitMqOptions.Username,
            ["RabbitMqOptions:Password"] = InfrastructureFixture.RabbitMqOptions.Password,
            ["CoreServiceOptions:ReadonlyConnectionString"] = _connectionStrings.ReadDbContext.ConnectionString,
            ["CoreServiceOptions:WritableConnectionString"] = _connectionStrings.WriteDbContext.ConnectionString,
            ["InternalApiOptions:CoreServiceClientId"] = InfrastructureFixture.InternalApiOptions.CoreServiceClientId,
            ["InternalApiOptions:NotificationServiceClientId"] = InfrastructureFixture.InternalApiOptions.NotificationServiceClientId,
            ["InternalApiOptions:ProvisioningServiceClientId"] = InfrastructureFixture.InternalApiOptions.ProvisioningServiceClientId,
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            UserStatusReader = new TestUserStatusReader([TestUserId, TestModeratorUserId]);
            services.Replace(ServiceDescriptor.Singleton<IUserStatusReader>(UserStatusReader));
        });
    }

    public CoreServiceClient GetCoreServiceClient(string? username = null)
    {
        HttpClient client;
        if (username == null)
        {
            client = CreateClient();
        }
        else
        {
            var handler = new UserTokenService.Handler(InfrastructureFixture.UserTokenService, () => username);
            client = CreateDefaultClient(handler);
        }

        return new CoreServiceClient(client);
    }

    public CoreServiceClient GetCoreServiceClientForService()
    {
        var handler = new ServiceTokenService.Handler(InfrastructureFixture.ServiceTokenService);
        return new CoreServiceClient(CreateDefaultClient(handler));
    }
}
