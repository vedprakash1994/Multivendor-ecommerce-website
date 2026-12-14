using Marketplace.Application.Ai.Rag;
using Marketplace.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Knowledge;

/// <summary>One row per chunk. The vector is stored as raw float32 bytes (768 floats = 3 KB for nomic-embed-text).</summary>
public sealed class KnowledgeChunkRecord
{
    public const int KeyMaxLength = 200;
    public const int SourceTypeMaxLength = 20;
    public const int SourceIdMaxLength = 100;
    public const int TitleMaxLength = 300;
    public const int ModelMaxLength = 100;

    public string Key { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public string SourceId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string ContentHash { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public int Dimensions { get; set; }
    public byte[] Vector { get; set; } = [];
    public DateTimeOffset UpdatedAt { get; set; }

    public KnowledgeChunk ToChunk() => new(Key, SourceType, SourceId, Title, Content, ContentHash);
    public static byte[] ToBytes(float[] vector) { var bytes = new byte[vector.Length * sizeof(float)]; Buffer.BlockCopy(vector, 0, bytes, 0, bytes.Length); return bytes; }
    public static float[] ToFloats(byte[] bytes) { var vector = new float[bytes.Length / sizeof(float)]; Buffer.BlockCopy(bytes, 0, vector, 0, vector.Length * sizeof(float)); return vector; }
}

/// <summary>
/// Vectors kept in memory between requests, so a question does not load every vector from SQL.
/// The cache is rebuilt when the row count or the newest UpdatedAt for the model changes.
/// </summary>
public sealed class KnowledgeVectorCache
{
    private readonly Lock _gate = new();
    private Snapshot? _snapshot;

    public sealed record Snapshot(string Model, int Count, DateTimeOffset? Latest, IReadOnlyList<(KnowledgeChunk Chunk, float[] Vector)> Items);

    public Snapshot? Get(string model, int count, DateTimeOffset? latest)
    {
        lock (_gate)
            return _snapshot is { } current && current.Model == model && current.Count == count && current.Latest == latest ? current : null;
    }

    public void Set(Snapshot snapshot)
    {
        lock (_gate) _snapshot = snapshot;
    }
}

public sealed class SqlKnowledgeStore(MarketplaceDbContext dbContext, KnowledgeVectorCache cache) : IKnowledgeStore
{
    public async Task<IReadOnlyList<StoredChunkInfo>> ListAsync(CancellationToken cancellationToken) =>
        await dbContext.KnowledgeChunks.AsNoTracking()
            .Select(row => new StoredChunkInfo(row.Key, row.ContentHash, row.Model))
            .ToListAsync(cancellationToken);

    public async Task UpsertAsync(IReadOnlyList<IndexedChunk> chunks, string model, CancellationToken cancellationToken)
    {
        if (chunks.Count == 0) return;
        var keys = chunks.Select(item => item.Chunk.Key).ToArray();
        var existing = await dbContext.KnowledgeChunks.Where(row => keys.Contains(row.Key)).ToDictionaryAsync(row => row.Key, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        foreach (var (chunk, vector) in chunks)
        {
            if (!existing.TryGetValue(chunk.Key, out var row))
            {
                row = new KnowledgeChunkRecord { Key = chunk.Key };
                dbContext.KnowledgeChunks.Add(row);
            }
            row.SourceType = chunk.SourceType;
            row.SourceId = chunk.SourceId;
            row.Title = chunk.Title.Length > KnowledgeChunkRecord.TitleMaxLength ? chunk.Title[..KnowledgeChunkRecord.TitleMaxLength] : chunk.Title;
            row.Content = chunk.Content;
            row.ContentHash = chunk.ContentHash;
            row.Model = model;
            row.Dimensions = vector.Length;
            row.Vector = KnowledgeChunkRecord.ToBytes(vector);
            row.UpdatedAt = now;
        }
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        if (keys.Count == 0) return;
        await dbContext.KnowledgeChunks.Where(row => keys.Contains(row.Key)).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RetrievedChunk>> SearchAsync(float[] queryVector, string model, int top, CancellationToken cancellationToken)
    {
        var rows = dbContext.KnowledgeChunks.AsNoTracking().Where(row => row.Model == model);
        var count = await rows.CountAsync(cancellationToken);
        var latest = await rows.MaxAsync(row => (DateTimeOffset?)row.UpdatedAt, cancellationToken);

        var snapshot = cache.Get(model, count, latest);
        if (snapshot is null)
        {
            var loaded = await rows.ToListAsync(cancellationToken);
            snapshot = new KnowledgeVectorCache.Snapshot(model, count, latest,
                loaded.Select(row => (row.ToChunk(), KnowledgeChunkRecord.ToFloats(row.Vector))).ToArray());
            cache.Set(snapshot);
        }
        return VectorMath.TopMatches(snapshot.Items, queryVector, top);
    }
}

/// <summary>Reads the Markdown help pages from a folder (one file per article; file name = slug).</summary>
public sealed class FileHelpArticleSource(string directory) : IHelpArticleSource
{
    public async Task<IReadOnlyList<HelpArticle>> ListAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(directory)) return [];
        var articles = new List<HelpArticle>();
        foreach (var path in Directory.GetFiles(directory, "*.md").Order(StringComparer.OrdinalIgnoreCase))
            articles.Add(KnowledgeText.ParseArticle(Path.GetFileNameWithoutExtension(path).ToLowerInvariant(), await File.ReadAllTextAsync(path, cancellationToken)));
        return articles;
    }
}
