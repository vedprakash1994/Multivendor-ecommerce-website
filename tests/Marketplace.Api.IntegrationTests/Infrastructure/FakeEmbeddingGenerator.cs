using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace Marketplace.Api.IntegrationTests.Infrastructure;

/// <summary>
/// A deterministic "bag of words" embedding: each word adds 1 to one of 1024 dimensions.
/// Texts that share words get a high cosine similarity; unrelated texts get 0. Good enough to test RAG plumbing.
/// </summary>
public sealed partial class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public const int Dimensions = 1024;
    public bool Fail { get; set; }
    public int Calls { get; private set; }
    public List<string> Inputs { get; } = [];

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (Fail) throw new HttpRequestException("Embedding model offline");
        var list = values.ToList();
        Inputs.AddRange(list);
        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(list.Select(value => new Embedding<float>(Embed(value)))));
    }

    public static float[] Embed(string text)
    {
        var vector = new float[Dimensions];
        var clean = text.Replace("search_query: ", "").Replace("search_document: ", "").ToLowerInvariant();
        foreach (Match word in Word().Matches(clean))
        {
            var hash = 23;
            foreach (var character in word.Value) hash = unchecked(hash * 31 + character);
            vector[(hash & 0x7fffffff) % Dimensions] += 1;
        }
        return vector;
    }

    [GeneratedRegex("[a-z0-9]+")] private static partial Regex Word();
    public object? GetService(Type serviceType, object? serviceKey = null) => null;
    public void Dispose() { }
}
