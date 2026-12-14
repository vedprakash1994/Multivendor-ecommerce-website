using Marketplace.Application.Products;
using Microsoft.Extensions.AI;

namespace Marketplace.Application.Ai.Rag;

public sealed record IndexReport(int Total, int Embedded, int Removed, int Unchanged);

/// <summary>
/// Keeps the knowledge store in step with the catalog and the help pages ("indexing").
/// Only new or changed text is embedded (compared by hash), and products that were hidden,
/// deleted or whose shop is no longer approved are removed. Safe to run as often as we like.
/// </summary>
public sealed class KnowledgeIndexer(
    IProductRepository products,
    IHelpArticleSource helpArticles,
    IKnowledgeStore store,
    IEmbeddingGenerator<string, Embedding<float>> embeddings,
    RagOptions options)
{
    public const int BatchSize = 16;

    // One sync at a time per process (background timer and the admin "reindex now" button).
    // With several servers this would need a distributed lock or a single indexing worker.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<IndexReport> SyncAsync(CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var chunks = new List<KnowledgeChunk>();
            foreach (var product in await products.ListPublicAsync(null, cancellationToken))
                chunks.Add(KnowledgeText.ForProduct(product));
            foreach (var article in await helpArticles.ListAsync(cancellationToken))
                chunks.AddRange(KnowledgeText.ForArticle(article));

            var stored = (await store.ListAsync(cancellationToken)).ToDictionary(item => item.Key);
            var changed = chunks.Where(chunk => !stored.TryGetValue(chunk.Key, out var existing)
                || existing.ContentHash != chunk.ContentHash
                || existing.Model != options.EmbeddingModel).ToList();
            var currentKeys = chunks.Select(chunk => chunk.Key).ToHashSet();
            var removed = stored.Keys.Where(key => !currentKeys.Contains(key)).ToArray();

            foreach (var batch in changed.Chunk(BatchSize))
            {
                var generated = await embeddings.GenerateAsync(
                    batch.Select(chunk => options.DocumentPrefix + chunk.Content), cancellationToken: cancellationToken);
                if (generated.Count != batch.Length)
                    throw new InvalidOperationException("The embedding model returned a different number of vectors than texts.");
                var indexed = batch.Zip(generated, (chunk, embedding) => new IndexedChunk(chunk, embedding.Vector.ToArray())).ToArray();
                await store.UpsertAsync(indexed, options.EmbeddingModel, cancellationToken);
            }
            if (removed.Length > 0) await store.RemoveAsync(removed, cancellationToken);

            return new IndexReport(chunks.Count, changed.Count, removed.Length, chunks.Count - changed.Count);
        }
        finally
        {
            Gate.Release();
        }
    }
}
