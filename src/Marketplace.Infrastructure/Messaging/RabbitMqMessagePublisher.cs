using System.Text.Json;
using Marketplace.Application.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Marketplace.Infrastructure.Messaging;

/// <summary>
/// Publishes each message type to its own durable queue (see <see cref="MessageQueues"/>).
/// Publishing is best effort: the database change (order, account) is already saved,
/// so a broker outage is logged instead of failing the user's request.
/// The production-grade fix is the transactional outbox pattern (see docs/13-cart-and-checkout.md).
/// </summary>
public sealed class RabbitMqMessagePublisher : IMessagePublisher, IAsyncDisposable
{
    private readonly RabbitMqSettings _settings;
    private readonly ILogger<RabbitMqMessagePublisher> _logger;
    private readonly ConnectionFactory _connectionFactory;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private IConnection? _connection;

    public RabbitMqMessagePublisher(IOptions<RabbitMqSettings> options, ILogger<RabbitMqMessagePublisher> logger)
    {
        _settings = options.Value;
        _logger = logger;
        _connectionFactory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            AutomaticRecoveryEnabled = true,
            NetworkRecoveryInterval = TimeSpan.FromSeconds(5),
            ClientProvidedName = "marketplace-api-publisher"
        };
    }

    public async Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : class
    {
        var queue = MessageQueues.For<TMessage>();
        try
        {
            if (string.IsNullOrWhiteSpace(_settings.Password))
                throw new InvalidOperationException("Configure RabbitMq:Password before publishing messages.");

            var connection = await GetConnectionAsync(cancellationToken);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
            await channel.QueueDeclareAsync(queue: queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);

            var properties = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                Type = typeof(TMessage).Name
            };
            var body = JsonSerializer.SerializeToUtf8Bytes(message);
            await channel.BasicPublishAsync(exchange: string.Empty, routingKey: queue, mandatory: true,
                basicProperties: properties, body: body, cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Could not publish {MessageType} to queue {Queue}; the message was not delivered.", typeof(TMessage).Name, queue);
        }
    }

    private async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true }) return _connection;

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true }) return _connection;
            if (_connection is not null) await _connection.DisposeAsync();
            _connection = await _connectionFactory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null) await _connection.DisposeAsync();
        _connectionLock.Dispose();
    }
}
