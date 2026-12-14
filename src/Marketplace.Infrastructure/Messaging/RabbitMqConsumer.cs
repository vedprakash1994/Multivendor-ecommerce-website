using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Marketplace.Infrastructure.Messaging;

/// <summary>
/// Reusable background consumer for one message type. Subclasses only implement HandleAsync;
/// connecting, reconnecting, JSON parsing, ack (success) and nack (failure) live here once.
/// </summary>
public abstract class RabbitMqConsumer<TMessage>(IOptions<RabbitMqSettings> options, ILogger logger) : BackgroundService
    where TMessage : class
{
    private readonly RabbitMqSettings _settings = options.Value;
    protected ILogger Logger { get; } = logger;

    protected abstract Task HandleAsync(TMessage message, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var queue = MessageQueues.For<TMessage>();
        if (string.IsNullOrWhiteSpace(_settings.Password))
        {
            Logger.LogWarning("RabbitMQ consumer for {Queue} is idle. Configure RabbitMq:Password to enable it.", queue);
            return;
        }

        var factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
            ClientProvidedName = $"marketplace-api-{queue}"
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(queue: queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);
                await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<TMessage>(delivery.Body.Span)
                            ?? throw new JsonException($"The {typeof(TMessage).Name} message was empty.");
                        await HandleAsync(message, stoppingToken);
                        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                    }
                    catch (Exception exception)
                    {
                        Logger.LogError(exception, "Could not process message {DeliveryTag} from {Queue}", delivery.DeliveryTag, queue);
                        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(queue: queue, autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
                Logger.LogInformation("Consuming RabbitMQ queue {Queue}", queue);
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                Logger.LogWarning(exception, "RabbitMQ connection for {Queue} failed; retrying in five seconds.", queue);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
