using Microsoft.Extensions.AI;

namespace Marketplace.UnitTests.Fakes;

/// <summary>
/// A scripted stand-in for an LLM. Tests decide what "the model" answers (or how it fails)
/// and can inspect exactly what was sent to it.
/// </summary>
public sealed class FakeChatClient : IChatClient
{
    public string Reply { get; set; } = """{"description":"A sturdy mug.","highlights":["Hand-thrown"]}""";
    public Exception? Failure { get; set; }
    public List<ChatMessage> LastMessages { get; } = [];
    public int Calls { get; private set; }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Calls++;
        LastMessages.Clear();
        LastMessages.AddRange(messages);
        if (Failure is not null) throw Failure;
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Reply)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
