using Marketplace.Contracts.Orders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Marketplace.Infrastructure.Messaging;

/// <summary>Reacts to new orders outside the checkout request, so checkout stays fast.</summary>
public sealed class OrderPlacedConsumer(IOptions<RabbitMqSettings> options, ILogger<OrderPlacedConsumer> logger)
    : RabbitMqConsumer<OrderPlaced>(options, logger)
{
    protected override Task HandleAsync(OrderPlaced message, CancellationToken cancellationToken)
    {
        // A real system would email each seller and the customer here.
        foreach (var part in message.Sellers)
            Logger.LogInformation("Notify seller {SellerId}: new order {OrderNumber} with {ItemCount} item(s), subtotal {Subtotal}",
                part.SellerId, message.OrderNumber, part.ItemCount, part.Subtotal);
        return Task.CompletedTask;
    }
}
