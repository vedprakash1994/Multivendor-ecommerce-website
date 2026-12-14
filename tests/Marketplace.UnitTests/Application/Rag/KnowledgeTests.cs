using Marketplace.Application.Ai.Rag;
using Marketplace.Application.Products.ListProducts;
using Marketplace.UnitTests.Fakes;

namespace Marketplace.UnitTests.Application.Rag;

public sealed class KnowledgeTextTests
{
    private static ProductListItem Mug(decimal price = 18m, int stock = 12, string description = "Hand-thrown stoneware mug, 350 ml.") =>
        new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"), Guid.NewGuid(), "Clay Studio", Guid.NewGuid(), "Ceramics", "Stoneware mug", description, price, stock);

    [Fact]
    public void Product_chunk_holds_stable_facts_but_not_price_or_stock()
    {
        var chunk = KnowledgeText.ForProduct(Mug());

        Assert.Equal("product:aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2", chunk.Key);
        Assert.Contains("Stoneware mug", chunk.Content);
        Assert.Contains("Ceramics", chunk.Content);
        Assert.Contains("Clay Studio", chunk.Content);
        Assert.Contains("350 ml", chunk.Content);
        Assert.DoesNotContain("18", chunk.Content);
        Assert.Equal(64, chunk.ContentHash.Length);
    }

    [Fact]
    public void A_price_change_does_not_need_a_new_embedding_but_a_description_change_does()
    {
        var original = KnowledgeText.ForProduct(Mug()).ContentHash;
        Assert.Equal(original, KnowledgeText.ForProduct(Mug(price: 25m, stock: 0)).ContentHash);
        Assert.NotEqual(original, KnowledgeText.ForProduct(Mug(description: "Now 400 ml.")).ContentHash);
    }

    [Fact]
    public void Articles_are_split_by_section_and_comments_are_dropped()
    {
        var article = KnowledgeText.ParseArticle("returns",
            "# Returns\n<!-- internal note -->\nIntro text.\n\n## Time limit\nReturn within 14 days.\n## Exceptions\nFood cannot be returned.\n");

        var chunks = KnowledgeText.ForArticle(article);

        Assert.Equal("Returns", article.Title);
        Assert.Equal(new[] { "help:returns#1", "help:returns#2", "help:returns#3" }, chunks.Select(chunk => chunk.Key));
        Assert.Equal(new[] { "Returns", "Returns: Time limit", "Returns: Exceptions" }, chunks.Select(chunk => chunk.Title));
        Assert.Contains("14 days", chunks[1].Content);
        Assert.All(chunks, chunk => Assert.DoesNotContain("internal note", chunk.Content));
    }

    [Fact]
    public void Cosine_similarity_basics()
    {
        Assert.Equal(1, VectorMath.Cosine([1f, 2f, 3f], [2f, 4f, 6f]), 6);
        Assert.Equal(0, VectorMath.Cosine([1f, 0f], [0f, 1f]), 6);
        Assert.Equal(0, VectorMath.Cosine([1f, 0f], [1f, 0f, 0f]));   // different sizes never match
        Assert.Equal(0, VectorMath.Cosine([0f, 0f], [1f, 0f]));
    }
}

public sealed class KnowledgeIndexerTests
{
    private readonly FakeProductRepository _products = new();
    private readonly FakeHelpArticles _help = new();
    private readonly InMemoryKnowledgeStore _store = new();
    private readonly FakeEmbeddingGenerator _embeddings = new();
    private readonly RagOptions _options = new();
    private static readonly CancellationToken None = CancellationToken.None;

    private KnowledgeIndexer Indexer() => new(_products, _help, _store, _embeddings, _options);

    public KnowledgeIndexerTests()
    {
        _products.PublicItems.Add(new ProductListItem(Guid.NewGuid(), Guid.NewGuid(), "Clay Studio", Guid.NewGuid(), "Ceramics", "Stoneware mug", "350 ml", 18m, 3));
        _products.PublicItems.Add(new ProductListItem(Guid.NewGuid(), Guid.NewGuid(), "Roastery", Guid.NewGuid(), "Coffee & Tea", "Coffee beans", "250 g", 14.5m, 9));
        _help.Articles.Add(KnowledgeText.ParseArticle("returns", "# Returns\n## Time limit\nWithin 14 days.\n## Refunds\n5 to 7 working days."));
    }

    [Fact]
    public async Task The_first_run_embeds_everything_and_the_second_run_nothing()
    {
        var first = await Indexer().SyncAsync(None);
        var second = await Indexer().SyncAsync(None);

        Assert.Equal(new IndexReport(4, 4, 0, 0), first);
        Assert.Equal(new IndexReport(4, 0, 0, 4), second);
        Assert.Equal(1, _embeddings.Calls);                                     // one batch, then nothing
        Assert.All(_embeddings.Inputs, input => Assert.StartsWith("search_document: ", input));
    }

    [Fact]
    public async Task Changed_products_are_re_embedded_and_hidden_ones_removed()
    {
        await Indexer().SyncAsync(None);
        _products.PublicItems[0] = _products.PublicItems[0] with { Description = "Now 400 ml" };
        _products.PublicItems.RemoveAt(1);                                       // hidden, deleted or shop suspended

        var report = await Indexer().SyncAsync(None);

        Assert.Equal(new IndexReport(3, 1, 1, 2), report);
        Assert.Equal(3, (await _store.ListAsync(None)).Count);
    }

    [Fact]
    public async Task A_new_embedding_model_re_embeds_everything()
    {
        await Indexer().SyncAsync(None);
        _options.EmbeddingModel = "another-model";

        var report = await Indexer().SyncAsync(None);

        Assert.Equal(4, report.Embedded);
        Assert.All(await _store.ListAsync(None), item => Assert.Equal("another-model", item.Model));
    }
}

public sealed class FakeHelpArticles : IHelpArticleSource
{
    public List<HelpArticle> Articles { get; } = [];
    public Task<IReadOnlyList<HelpArticle>> ListAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<HelpArticle>>(Articles);
}
