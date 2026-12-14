using System.Text;

namespace Marketplace.Infrastructure.Messaging;

/// <summary>
/// One durable queue per message type, named by convention:
/// AccountRegistered -> "marketplace.account-registered", OrderPlaced -> "marketplace.order-placed".
/// Publisher and consumer use the same rule, so they can never disagree on a queue name.
/// </summary>
public static class MessageQueues
{
    public static string For<TMessage>() => For(typeof(TMessage));

    public static string For(Type messageType)
    {
        var name = new StringBuilder("marketplace.");
        for (var i = 0; i < messageType.Name.Length; i++)
        {
            var character = messageType.Name[i];
            if (char.IsUpper(character) && i > 0) name.Append('-');
            name.Append(char.ToLowerInvariant(character));
        }
        return name.ToString();
    }
}
