using IntegrationTests.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NotificationService.Application.Interfaces;
using Shared.Domain.ValueObjects;
using Shared.Infrastructure.Options;
using Shared.Infrastructure.Services;
using Shared.Tests.Dtos;
using Shared.Tests.Services;
using TUnit.Core.Interfaces;

namespace IntegrationTests;

public sealed class NotificationServiceTestsFixture<T> : WebApplicationFactory<NotificationService.Program>,
    IAsyncInitializer
{
    public readonly string TestUsername = typeof(T).Name + "_test_user";
    public UserId TestUserId;
    public TestThreadAccessReader ThreadAccessReader { get; } = new();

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

        var keycloakAdminClient = new KeycloakAdminClient(
            httpClient,
            new OptionsWrapper<KeycloakOptions>(InfrastructureFixture.KeycloakOptions)
        );

        TestUserId = await keycloakAdminClient.CreateUserAsync(
            new CreateUserRequestBody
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
            },
            CancellationToken.None
        );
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
            ["InternalApiOptions:CoreServiceClientId"] = InfrastructureFixture.InternalApiOptions.CoreServiceClientId,
            ["InternalApiOptions:NotificationServiceClientId"] = InfrastructureFixture.InternalApiOptions.NotificationServiceClientId,
            ["InternalApiOptions:ProvisioningServiceClientId"] = InfrastructureFixture.InternalApiOptions.ProvisioningServiceClientId,
            ["ServiceAccountOptions:ClientId"] = InfrastructureFixture.NotificationServiceAccountOptions.ClientId,
            ["ServiceAccountOptions:ClientSecret"] = InfrastructureFixture.NotificationServiceAccountOptions.ClientSecret,
            ["RabbitMqOptions:Host"] = InfrastructureFixture.RabbitMqOptions.Host,
            ["RabbitMqOptions:Username"] = InfrastructureFixture.RabbitMqOptions.Username,
            ["RabbitMqOptions:Password"] = InfrastructureFixture.RabbitMqOptions.Password,
            ["ValkeyOptions:ConnectionString"] = "localhost:6379,password=12345678",
            ["NotificationServiceOptions:ReadonlyConnectionString"] = _connectionStrings.ReadDbContext.ConnectionString,
            ["NotificationServiceOptions:WritableConnectionString"] = _connectionStrings.WriteDbContext.ConnectionString,
        });
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IThreadAccessReader>();
            services.AddSingleton<IThreadAccessReader>(ThreadAccessReader);
        });
    }

    public NotificationServiceClient GetNotificationServiceClient(string username)
    {
        var handler = new UserTokenService.Handler(InfrastructureFixture.UserTokenService, () => username);
        return new NotificationServiceClient(CreateDefaultClient(handler));
    }
}
