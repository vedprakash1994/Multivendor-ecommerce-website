using Marketplace.Contracts.Accounts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Marketplace.Infrastructure.Messaging;

public sealed class AccountRegisteredConsumer(IOptions<RabbitMqSettings> options, ILogger<AccountRegisteredConsumer> logger)
    : RabbitMqConsumer<AccountRegistered>(options, logger)
{
    protected override Task HandleAsync(AccountRegistered message, CancellationToken cancellationToken)
    {
        // A real system would send a welcome email here.
        Logger.LogInformation("Consumed AccountRegistered for user {UserId}", message.UserId);
        return Task.CompletedTask;
    }
}
