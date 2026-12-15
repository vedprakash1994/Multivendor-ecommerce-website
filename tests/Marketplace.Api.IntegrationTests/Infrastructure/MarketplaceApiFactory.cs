using Marketplace.Application.Messaging;
using Marketplace.Infrastructure.Messaging;
using Marketplace.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Marketplace.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real API in memory (no network port) against a separate test database.
/// Everything is real (controllers, JWT, EF Core, SQL Server) except the message
/// broker, which is replaced by a recorder so tests can check what was published.
/// </summary>
public sealed class MarketplaceApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "test-admin@marketlane.local";
    public const string AdminPassword = "Test-Admin-Password-42!";

    /// <summary>Set by dev-setup.ps1. Falls back to SQL Server LocalDB.</summary>
    public static string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("MARKETPLACE_TEST_DB")
        ?? @"Server=(localdb)\MSSQLLocalDB;Database=MarketplaceDb_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    public RecordingMessagePublisher Messages { get; } = new();
    /// <summary>The AI model is faked in tests: fast, free, and able to simulate failures.</summary>
    public ScriptedChatClient Ai { get; } = new();
    /// <summary>Deterministic word-based embeddings, so retrieval works without Ollama.</summary>
    public FakeEmbeddingGenerator Embeddings { get; } = new();

    public async ValueTask InitializeAsync()
    {
        // Program.cs reads these while it starts; environment variables win over user secrets.
        Environment.SetEnvironmentVariable("ConnectionStrings__MarketplaceDb", ConnectionString);
        Environment.SetEnvironmentVariable("DevSeed__AdminEmail", AdminEmail);
        Environment.SetEnvironmentVariable("DevSeed__AdminPassword", AdminPassword);
        // RAG: no background indexer in tests (tests call the reindex endpoint), and a threshold that fits the fake embeddings.
        Environment.SetEnvironmentVariable("Ai__Rag__IndexIntervalSeconds", "0");
        Environment.SetEnvironmentVariable("Ai__Rag__MinScore", "0.2");

        // Fresh schema for every test run, created by the real migrations (so migrations are tested too).
        var options = new DbContextOptionsBuilder<MarketplaceDbContext>().UseSqlServer(ConnectionString).Options;
        await using (var db = new MarketplaceDbContext(options))
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }

        _ = Server; // start the app now: this runs Program.cs, including the development admin seed
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IChatClient>();
            services.AddSingleton<IChatClient>(Ai);
            services.RemoveAll<IEmbeddingGenerator<string, Embedding<float>>>();
            services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(Embeddings);
            services.RemoveAll<IMessagePublisher>();
            services.AddSingleton<IMessagePublisher>(Messages);
            // No RabbitMQ consumers in tests: remove every RabbitMqConsumer<T> background service.
            var consumers = services.Where(service => service.ImplementationType?.BaseType is { IsGenericType: true } baseType
                && baseType.GetGenericTypeDefinition() == typeof(RabbitMqConsumer<>)).ToList();
            foreach (var descriptor in consumers) services.Remove(descriptor);
        });
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<MarketplaceApiFactory>
{
    // All API test classes share one running app and one database, and run one after another.
    public const string Name = "API";
}

public sealed class RecordingMessagePublisher : IMessagePublisher
{
    private readonly List<object> _messages = [];
    public IReadOnlyList<object> Published { get { lock (_messages) return _messages.ToArray(); } }

    public Task PublishAsync<TMessage>(TMessage message, CancellationToken cancellationToken) where TMessage : class
    {
        lock (_messages) _messages.Add(message);
        return Task.CompletedTask;
    }
}

public sealed class ScriptedChatClient : IChatClient
{
    public string Reply { get; set; } = """{"description":"A sturdy everyday mug.","highlights":["Hand-thrown","Holds 350 ml"]}""";
    public bool Fail { get; set; }
    /// <summary>Responses played back in order before <see cref="Reply"/> (for tool-calling tests).</summary>
    public Queue<ChatResponse> Script { get; } = new();

    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (Fail) throw new HttpRequestException("Model offline");
        lock (Script)
            if (Script.Count > 0) return Task.FromResult(Script.Dequeue());
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, Reply)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
