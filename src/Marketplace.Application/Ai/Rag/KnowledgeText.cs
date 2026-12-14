using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Marketplace.Application.Products.ListProducts;

namespace Marketplace.Application.Ai.Rag;

/// <summary>Turns products and help articles into chunks of text to embed ("chunking").</summary>
public static partial class KnowledgeText
{
    public const int MaxChunkLength = 1500;

    /// <summary>
    /// One chunk per product with the facts that rarely change. Price and stock are left out on purpose:
    /// they change often, so the assistant reads them live from the database when it answers.
    /// A price change therefore never needs a new embedding.
    /// </summary>
    public static KnowledgeChunk ForProduct(ProductListItem product)
    {
        var content = $"Product: {product.Name}\nCategory: {product.CategoryName}\nShop: {product.ShopName}\n{product.Description}".Trim();
        if (content.Length > MaxChunkLength) content = content[..MaxChunkLength];
        return Create($"{KnowledgeSourceTypes.Product}:{product.Id}", KnowledgeSourceTypes.Product, product.Id.ToString(), product.Name, content);
    }

    /// <summary>One chunk per "## " section, so an answer cites the exact part of a help page.</summary>
    public static IReadOnlyList<KnowledgeChunk> ForArticle(HelpArticle article)
    {
        var text = HtmlComment().Replace(article.Markdown.Replace("\r\n", "\n"), string.Empty);
        var chunks = new List<KnowledgeChunk>();
        var heading = (string?)null;
        var lines = new List<string>();

        void Flush()
        {
            var body = string.Join("\n", lines).Trim();
            lines.Clear();
            if (body.Length == 0) return;
            var title = heading is null ? article.Title : $"{article.Title}: {heading}";
            var content = $"Help article: {title}\n{body}";
            if (content.Length > MaxChunkLength) content = content[..MaxChunkLength];
            chunks.Add(Create($"{KnowledgeSourceTypes.Help}:{article.Slug}#{chunks.Count + 1}", KnowledgeSourceTypes.Help, article.Slug, title, content));
        }

        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal)) continue;   // the article title is already known
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                heading = line[3..].Trim();
                continue;
            }
            lines.Add(line);
        }
        Flush();
        return chunks;
    }

    /// <summary>Reads a Markdown help file: the title is the first "# " line, the slug is the file name.</summary>
    public static HelpArticle ParseArticle(string slug, string markdown)
    {
        var titleLine = markdown.Replace("\r\n", "\n").Split('\n').FirstOrDefault(line => line.StartsWith("# ", StringComparison.Ordinal));
        var title = titleLine is null ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(slug.Replace('-', ' ')) : titleLine[2..].Trim();
        return new HelpArticle(slug, title, markdown);
    }

    public static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static KnowledgeChunk Create(string key, string type, string id, string title, string content) =>
        new(key, type, id, title, content, Hash(content));

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex HtmlComment();
}

public static class VectorMath
{
    /// <summary>Cosine similarity: 1 = same direction (same meaning), 0 = unrelated.</summary>
    public static double Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length == 0 || a.Length != b.Length) return 0;
        double dot = 0, lengthA = 0, lengthB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            lengthA += a[i] * a[i];
            lengthB += b[i] * b[i];
        }
        return lengthA == 0 || lengthB == 0 ? 0 : dot / (Math.Sqrt(lengthA) * Math.Sqrt(lengthB));
    }

    /// <summary>Brute-force nearest neighbours: compares the question with every chunk.</summary>
    public static IReadOnlyList<RetrievedChunk> TopMatches(IEnumerable<(KnowledgeChunk Chunk, float[] Vector)> items, float[] query, int top) =>
        items.Select(item => new RetrievedChunk(item.Chunk, Cosine(item.Vector, query)))
            .OrderByDescending(match => match.Score)
            .Take(Math.Max(1, top))
            .ToArray();
}

/// <summary>A store kept in memory: used by the evals and unit tests (and fine for a single small server).</summary>
public sealed class InMemoryKnowledgeStore : IKnowledgeStore
{
    private readonly Dictionary<string, (IndexedChunk Item, string Model)> _items = [];
    private readonly Lock _gate = new();

    public Task<IReadOnlyList<StoredChunkInfo>> ListAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
            return Task.FromResult<IReadOnlyList<StoredChunkInfo>>(_items.Values
                .Select(entry => new StoredChunkInfo(entry.Item.Chunk.Key, entry.Item.Chunk.ContentHash, entry.Model)).ToArray());
    }

    public Task UpsertAsync(IReadOnlyList<IndexedChunk> chunks, string model, CancellationToken cancellationToken)
    {
        lock (_gate)
            foreach (var chunk in chunks) _items[chunk.Chunk.Key] = (chunk, model);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        lock (_gate)
            foreach (var key in keys) _items.Remove(key);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<RetrievedChunk>> SearchAsync(float[] queryVector, string model, int top, CancellationToken cancellationToken)
    {
        lock (_gate)
            return Task.FromResult(VectorMath.TopMatches(
                _items.Values.Where(entry => entry.Model == model).Select(entry => (entry.Item.Chunk, entry.Item.Vector)).ToArray(),
                queryVector, top));
    }
}
