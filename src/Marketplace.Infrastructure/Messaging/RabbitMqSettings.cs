namespace Marketplace.Infrastructure.Messaging;

public sealed class RabbitMqSettings
{
    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = "marketlane";
    public string Password { get; set; } = string.Empty;
    public string QueueName { get; set; } = "marketplace.account-registered";
}
