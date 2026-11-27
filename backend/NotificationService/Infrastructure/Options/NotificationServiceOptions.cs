using FluentValidation;
using Shared.Infrastructure.Interfaces;

namespace NotificationService.Infrastructure.Options;

public sealed class NotificationServiceOptions : IDbOptions
{
    public string ReadonlyConnectionString { get; set; } = null!;
    public string WritableConnectionString { get; set; } = null!;
    public Uri CoreServiceGrpcAddress { get; set; } = null!;
    public Uri UserServiceGrpcAddress { get; set; } = null!;
}

public sealed class NotificationServiceOptionsValidator : AbstractValidator<NotificationServiceOptions>
{
    public NotificationServiceOptionsValidator()
    {
        RuleFor(e => e.ReadonlyConnectionString)
            .NotEmpty();

        RuleFor(e => e.WritableConnectionString)
            .NotEmpty();

        RuleFor(e => e.CoreServiceGrpcAddress)
            .Must(address => address is { IsAbsoluteUri: true });

        RuleFor(e => e.UserServiceGrpcAddress)
            .Must(address => address is { IsAbsoluteUri: true });
    }
}
