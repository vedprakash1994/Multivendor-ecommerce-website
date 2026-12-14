using Marketplace.Application.Products.ListProducts;

namespace Marketplace.Application.Ai.Rag;

public static class KnowledgeSourceTypes
{
    public const string Product = "product";
    public const string Help = "help";
}

/// <summary>
/// One searchable piece of text. <see cref="Key"/> is unique: "product:{id}" or "help:{slug}#{n}".
/// <see cref="ContentHash"/> lets the indexer skip text that has not changed.
/// </summary>
public sealed record KnowledgeChunk(string Key, string SourceType, string SourceId, string Title, string Content, string ContentHash);

/// <summary>What the store already holds for a chunk: enough to decide whether it must be embedded again.</summary>
public sealed record StoredChunkInfo(string Key, string ContentHash, string Model);

public sealed record IndexedChunk(KnowledgeChunk Chunk, float[] Vector);

public sealed record RetrievedChunk(KnowledgeChunk Chunk, double Score);

/// <summary>A help page written in Markdown: "# Title", then "## Section" headings.</summary>
public sealed record HelpArticle(string Slug, string Title, string Markdown);

public interface IHelpArticleSource
{
    Task<IReadOnlyList<HelpArticle>> ListAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Stores chunks with their embedding vectors and finds the closest ones to a question.
/// Today: SQL Server table + in-memory cosine search (fine for thousands of chunks).
/// Later: SQL Server 2025 VECTOR columns or Azure AI Search, behind the same interface.
/// </summary>
public interface IKnowledgeStore
{
    Task<IReadOnlyList<StoredChunkInfo>> ListAsync(CancellationToken cancellationToken);
    Task UpsertAsync(IReadOnlyList<IndexedChunk> chunks, string model, CancellationToken cancellationToken);
    Task RemoveAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);
    Task<IReadOnlyList<RetrievedChunk>> SearchAsync(float[] queryVector, string model, int top, CancellationToken cancellationToken);
}

/// <summary>Settings for retrieval-augmented generation ("Ai:Rag" in appsettings.json).</summary>
public sealed class RagOptions
{
    /// <summary>Ollama embedding model. Changing it re-embeds everything on the next index run.</summary>
    public string EmbeddingModel { get; set; } = "nomic-embed-text";

    /// <summary>nomic-embed-text was trained with these task prefixes; other models can use "".</summary>
    public string DocumentPrefix { get; set; } = "search_document: ";
    public string QueryPrefix { get; set; } = "search_query: ";

    /// <summary>How many chunks to retrieve, and the lowest cosine similarity that still counts as relevant.</summary>
    public int TopK { get; set; } = 5;
    public double MinScore { get; set; } = 0.55;

    /// <summary>The background indexer runs this often; 0 switches it off.</summary>
    public int IndexIntervalSeconds { get; set; } = 60;

    public string HelpArticlesPath { get; set; } = Path.Combine("Knowledge", "help");
}
