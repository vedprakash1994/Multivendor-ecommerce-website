using System.Text.Json;
using Marketplace.Contracts.Accounts;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Marketplace.Infrastructure.Messaging;

public sealed class AccountRegisteredConsumer(
    IOptions<RabbitMqSettings> options,
    ILogger<AccountRegisteredConsumer> logger) : BackgroundService
{
    private readonly RabbitMqSettings _settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.Password))
        {
            logger.LogWarning("RabbitMQ consumer is idle. Configure RabbitMq:Password to enable it.");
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
            ClientProvidedName = "marketplace-api-account-consumer"
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(stoppingToken);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await channel.QueueDeclareAsync(queue: _settings.QueueName, durable: true, exclusive: false,
                    autoDelete: false, cancellationToken: stoppingToken);
                await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += async (_, delivery) =>
                {
                    try
                    {
                        var message = JsonSerializer.Deserialize<AccountRegistered>(delivery.Body.Span)
                            ?? throw new JsonException("The account-registered event was empty.");
                        logger.LogInformation("Consumed AccountRegistered for user {UserId} ({Email})", message.UserId, message.Email);
                        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                    }
                    catch (Exception exception)
                    {
                        logger.LogError(exception, "Could not process account-registered message {DeliveryTag}", delivery.DeliveryTag);
                        await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken: stoppingToken);
                    }
                };

                await channel.BasicConsumeAsync(queue: _settings.QueueName, autoAck: false, consumer: consumer,
                    cancellationToken: stoppingToken);
                logger.LogInformation("Consuming RabbitMQ queue {QueueName}", _settings.QueueName);
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "RabbitMQ connection failed; retrying in five seconds.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
