using Microsoft.Extensions.AI;

namespace Marketplace.UnitTests.Fakes;

/// <summary>Plays back a script of model responses (tool calls, then text) and records every request.</summary>
public sealed class SequenceChatClient : IChatClient
{
    private readonly Queue<ChatResponse> _script = new();
    public List<List<ChatMessage>> Requests { get; } = [];
    public List<ChatOptions?> Options { get; } = [];
    /// <summary>Returned when the script is empty (null = repeat the last response).</summary>
    public ChatResponse? Fallback { get; set; }
    public Exception? Failure { get; set; }
    private ChatResponse? _last;

    public static ChatResponse Call(string name, Dictionary<string, object?> arguments) =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(Guid.NewGuid().ToString("N"), name, arguments)]));
    public static ChatResponse Text(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    public SequenceChatClient Then(ChatResponse response) { _script.Enqueue(response); return this; }

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Requests.Add(messages.ToList());
        Options.Add(options);
        if (Failure is not null) throw Failure;
        _last = _script.Count > 0 ? _script.Dequeue() : Fallback ?? _last ?? Text("");
        return Task.FromResult(_last);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
