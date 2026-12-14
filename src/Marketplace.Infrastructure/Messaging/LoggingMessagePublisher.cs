using Marketplace.Application.Messaging;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.Messaging;

public sealed class LoggingMessagePublisher(ILogger<LoggingMessagePublisher> logger) : IMessagePublisher
{
    public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        logger.LogInformation("Development mode skipped broker publish for {MessageType}; configure RabbitMQ to deliver it.", typeof(TMessage).Name);
        return Task.CompletedTask;
    }
}
