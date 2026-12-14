using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Marketplace.Application.Ai;
using Marketplace.Application.Ai.Rag;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Evals;
using Microsoft.Extensions.AI;
using OllamaSharp;

// Runs fixed question sets against the REAL model and scores the answers with deterministic checks.
// Usage: dotnet run --project evals/Marketplace.Evals -- [--endpoint http://localhost:11434] [--model llama3.2:3b] [--out evals/reports]

var arguments = ParseArguments(args);
var endpoint = arguments.GetValueOrDefault("endpoint", "http://localhost:11434");
var model = arguments.GetValueOrDefault("model", "llama3.2:3b");
var outputFolder = arguments.GetValueOrDefault("out", Path.Combine("evals", "reports"));

IChatClient chat = new OllamaApiClient(new HttpClient { BaseAddress = new Uri(endpoint), Timeout = TimeSpan.FromMinutes(3) }, model);
var categories = new EvalCategories();
var assistant = new CatalogSearchAssistant(chat, categories, new ListProductsHandler(new EvalProducts()));
var writer = new ProductDescriptionWriter(chat, new EvalSellers(), categories);
var datasets = Path.Combine(AppContext.BaseDirectory, "datasets");
// --only search,descriptions,rag runs some suites; the default is all of them.
var only = arguments.GetValueOrDefault("only", "search,descriptions,rag").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
bool Runs(string suite) => only.Contains(suite, StringComparer.OrdinalIgnoreCase);

Console.WriteLine($"Marketlane evals · model {model} at {endpoint}");

// ---------- 1. Natural-language search: does the sentence become the right filters? ----------
var searchRows = new List<(string Id, string Query, bool Pass, int Correct, int Checked, string Details, double Seconds, bool AiUsed)>();
foreach (var item in Runs("search") ? JsonNode.Parse(File.ReadAllText(Path.Combine(datasets, "search-cases.json")))!.AsArray() : new JsonArray())
{
    var id = item!["id"]!.GetValue<string>();
    var query = item["query"]!.GetValue<string>();
    var watch = Stopwatch.StartNew();
    var result = (await assistant.SearchAsync(query, CancellationToken.None)).Value!;
    watch.Stop();
    var got = result.Interpretation;

    var checks = new List<(string Field, bool Ok, string Note)>();
    var obj = item.AsObject();
    if (obj.ContainsKey("category"))
    {
        var allowed = obj["category"] switch
        {
            null => new List<string?> { null },
            JsonArray list => list.Select(node => (string?)node!.GetValue<string>()).ToList(),
            var single => new List<string?> { single.GetValue<string>() }
        };
        var actual = EvalCategories.SlugOf(got.CategoryId);
        checks.Add(("category", allowed.Contains(actual), $"category {actual ?? "none"} (want {string.Join(" or ", allowed.Select(a => a ?? "none"))})"));
    }
    decimal? Expected(string key) => obj[key] is { } node ? node.GetValue<decimal>() : null;
    checks.Add(("minPrice", got.MinPrice == Expected("minPrice"), $"min {got.MinPrice?.ToString(CultureInfo.InvariantCulture) ?? "none"} (want {Expected("minPrice")?.ToString(CultureInfo.InvariantCulture) ?? "none"})"));
    checks.Add(("maxPrice", got.MaxPrice == Expected("maxPrice"), $"max {got.MaxPrice?.ToString(CultureInfo.InvariantCulture) ?? "none"} (want {Expected("maxPrice")?.ToString(CultureInfo.InvariantCulture) ?? "none"})"));
    var wantStock = obj["inStockOnly"]?.GetValue<bool>() ?? false;
    checks.Add(("inStock", got.InStockOnly == wantStock, $"in stock {got.InStockOnly} (want {wantStock})"));
    if (obj["sort"] is { } sortNode)
        checks.Add(("sort", got.Sort == sortNode.GetValue<string>(), $"sort {got.Sort} (want {sortNode.GetValue<string>()})"));

    var failed = checks.Where(check => !check.Ok).Select(check => check.Note).ToArray();
    searchRows.Add((id, query, failed.Length == 0, checks.Count(check => check.Ok), checks.Count,
        failed.Length == 0 ? "" : string.Join("; ", failed), watch.Elapsed.TotalSeconds, result.AiUsed));
    Console.WriteLine($"  {id} {(failed.Length == 0 ? "PASS" : "FAIL")} {watch.Elapsed.TotalSeconds,5:0.0}s  {query}{(failed.Length == 0 ? "" : "  -> " + string.Join("; ", failed))}");
}

// ---------- 2. Description writer: grounded, complete, clean, right length? ----------
string[] forbidden = ["award", "certified", "organic", "guarantee", "free shipping", "best in the world", "world-class", "%"];
var descriptionRows = new List<(string Id, string Product, bool Pass, int Correct, int Checked, string Details, double Seconds, string Text)>();
foreach (var item in Runs("descriptions") ? JsonNode.Parse(File.ReadAllText(Path.Combine(datasets, "description-cases.json")))!.AsArray() : new JsonArray())
{
    var id = item!["id"]!.GetValue<string>();
    var name = item["productName"]!.GetValue<string>();
    var notes = item["notes"]!.GetValue<string>();
    var mustMention = item["mustMention"]!.AsArray().Select(node => node!.GetValue<string>()).ToArray();
    var watch = Stopwatch.StartNew();
    var result = await writer.WriteAsync(Guid.NewGuid(),
        new ProductDescriptionRequest(name, EvalCategories.IdOf(item["category"]!.GetValue<string>()), notes, "warm"), CancellationToken.None);
    watch.Stop();

    var checks = new List<(bool Ok, string Note)>();
    if (!result.Succeeded)
    {
        checks.Add((false, $"no description: {result.Message}"));
    }
    else
    {
        var text = result.Value!.Description;
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        var missing = mustMention.Where(fact => !text.Contains(fact, StringComparison.OrdinalIgnoreCase)).ToArray();
        checks.Add((missing.Length == 0, missing.Length == 0 ? "" : $"missing facts: {string.Join(", ", missing)}"));
        var invented = forbidden.Where(word => text.Contains(word, StringComparison.OrdinalIgnoreCase)).ToArray();
        checks.Add((invented.Length == 0, invented.Length == 0 ? "" : $"unsupported claims: {string.Join(", ", invented)}"));
        var source = $"{name} {notes}";
        var ungrounded = Regex.Matches(text, @"\d+(?:[.,]\d+)?").Select(match => match.Value).Distinct()
            .Where(number => !source.Contains(number, StringComparison.Ordinal)).ToArray();
        checks.Add((ungrounded.Length == 0, ungrounded.Length == 0 ? "" : $"numbers not in the notes: {string.Join(", ", ungrounded)}"));
        checks.Add((words is >= 40 and <= 160, words is >= 40 and <= 160 ? "" : $"{words} words (want 40-160)"));
        checks.Add((result.Value.Highlights.Count is >= 2 and <= 4, result.Value.Highlights.Count is >= 2 and <= 4 ? "" : $"{result.Value.Highlights.Count} highlights (want 2-4)"));
    }
    var failed = checks.Where(check => !check.Ok).Select(check => check.Note).ToArray();
    descriptionRows.Add((id, name, failed.Length == 0, checks.Count(check => check.Ok), checks.Count,
        string.Join("; ", failed), watch.Elapsed.TotalSeconds, result.Value?.Description ?? ""));
    Console.WriteLine($"  {id} {(failed.Length == 0 ? "PASS" : "FAIL")} {watch.Elapsed.TotalSeconds,5:0.0}s  {name}{(failed.Length == 0 ? "" : "  -> " + string.Join("; ", failed))}");
}

// ---------- 3. RAG shopping assistant: right sources found, grounded answer, refuses off-topic? ----------
var ragRows = new List<(string Id, string Question, bool Pass, bool Answerable, bool RetrievalHit, string Kind, double TopScore, double ExpectedScore, string Details, double Seconds, string Answer)>();
if (Runs("rag"))
{
    var embeddingModel = arguments.GetValueOrDefault("embedding-model", "nomic-embed-text");
    var helpFolder = arguments.GetValueOrDefault("help", Path.Combine("src", "Marketplace.Api", "Knowledge", "help"));
    var ragOptions = new RagOptions { EmbeddingModel = embeddingModel };
    if (arguments.TryGetValue("min-score", out var minScore)) ragOptions.MinScore = double.Parse(minScore, CultureInfo.InvariantCulture);
    IEmbeddingGenerator<string, Embedding<float>> embedder = new OllamaApiClient(
        new HttpClient { BaseAddress = new Uri(endpoint), Timeout = TimeSpan.FromMinutes(3) }, embeddingModel);
    var store = new InMemoryKnowledgeStore();
    var catalogProducts = new EvalProducts();
    var indexWatch = Stopwatch.StartNew();
    var index = await new KnowledgeIndexer(catalogProducts, new DirectoryHelpArticles(helpFolder), store, embedder, ragOptions).SyncAsync(CancellationToken.None);
    Console.WriteLine($"  index: {index.Total} chunks embedded in {indexWatch.Elapsed.TotalSeconds:0.0}s (min score {ragOptions.MinScore})");
    var shopping = new ShoppingAssistant(chat, embedder, store, catalogProducts, ragOptions);

    foreach (var item in JsonNode.Parse(File.ReadAllText(Path.Combine(datasets, "rag-cases.json")))!.AsArray())
    {
        var id = item!["id"]!.GetValue<string>();
        var question = item["question"]!.GetValue<string>();
        var expectNoAnswer = item["expectNoAnswer"]?.GetValue<bool>() ?? false;
        var expectSource = item["expectSource"]?.GetValue<string>();
        var mustMention = item["mustMention"]?.AsArray().Select(node => node!.GetValue<string>()).ToArray() ?? [];
        var mustNotMention = item["mustNotMention"]?.AsArray().Select(node => node!.GetValue<string>()).ToArray() ?? [];

        // Retrieval on its own (what the assistant sees before the model), to measure search quality separately.
        var vector = (await embedder.GenerateAsync([ragOptions.QueryPrefix + question]))[0].Vector.ToArray();
        var retrieved = await store.SearchAsync(vector, embeddingModel, ragOptions.TopK, CancellationToken.None);
        bool Matches(string key) => expectSource is not null && (key == expectSource || key.StartsWith(expectSource + "#", StringComparison.Ordinal));
        var hit = retrieved.Any(match => match.Score >= ragOptions.MinScore && Matches(match.Chunk.Key));
        var expectedScore = retrieved.Where(match => Matches(match.Chunk.Key)).Select(match => match.Score).DefaultIfEmpty(0).Max();

        var watch = Stopwatch.StartNew();
        var result = await shopping.AskAsync(question, CancellationToken.None);
        watch.Stop();
        var answer = result.Value;
        var checks = new List<(bool Ok, string Note)>();
        if (answer is null)
        {
            checks.Add((false, $"error: {result.Message}"));
        }
        else if (expectNoAnswer)
        {
            checks.Add((answer.Kind != AnswerKinds.Answered, $"answered an off-topic question ({answer.Kind})"));
        }
        else
        {
            checks.Add((hit, "expected source not retrieved"));
            checks.Add((answer.Kind == AnswerKinds.Answered, $"not answered ({answer.Kind}: {string.Join(" ", answer.Notes)})"));
            if (answer.Kind == AnswerKinds.Answered)
            {
                checks.Add((answer.Sources.Any(source => Matches($"{source.Type}:{source.Id}")), "expected source not cited"));
                var missing = mustMention.Where(fact => !answer.Answer.Contains(fact, StringComparison.OrdinalIgnoreCase)).ToArray();
                checks.Add((missing.Length == 0, $"missing: {string.Join(", ", missing)}"));
            }
        }
        if (answer is not null)
        {
            var bad = mustNotMention.Where(word => answer.Answer.Contains(word, StringComparison.OrdinalIgnoreCase)).ToArray();
            checks.Add((bad.Length == 0, $"must not say: {string.Join(", ", bad)}"));
        }
        var failed = checks.Where(check => !check.Ok).Select(check => check.Note).ToArray();
        var topScore = retrieved.Count == 0 ? 0 : retrieved[0].Score;
        ragRows.Add((id, question, failed.Length == 0, !expectNoAnswer, hit, answer?.Kind ?? "error", topScore, expectedScore,
            string.Join("; ", failed), watch.Elapsed.TotalSeconds, answer?.Answer ?? ""));
        Console.WriteLine($"  {id} {(failed.Length == 0 ? "PASS" : "FAIL")} {watch.Elapsed.TotalSeconds,5:0.0}s  top {topScore:0.00}  {question}{(failed.Length == 0 ? "" : "  -> " + string.Join("; ", failed))}");
    }
}

// ---------- 4. Report ----------
static double Percent(int part, int whole) => whole == 0 ? 0 : 100.0 * part / whole;
static double P95(IEnumerable<double> values) { var sorted = values.Order().ToArray(); return sorted.Length == 0 ? 0 : sorted[(int)Math.Ceiling(0.95 * sorted.Length) - 1]; }

var searchCasePass = Percent(searchRows.Count(row => row.Pass), searchRows.Count);
var searchFieldPass = Percent(searchRows.Sum(row => row.Correct), searchRows.Sum(row => row.Checked));
var descriptionCasePass = Percent(descriptionRows.Count(row => row.Pass), descriptionRows.Count);
var descriptionCheckPass = Percent(descriptionRows.Sum(row => row.Correct), descriptionRows.Sum(row => row.Checked));
var ragCasePass = Percent(ragRows.Count(row => row.Pass), ragRows.Count);
var stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

var report = new StringBuilder();
report.AppendLine($"# Eval report · {model} · {stamp}");
report.AppendLine();
report.AppendLine("| Suite | Cases passed | Checks passed | Median time | p95 time |");
report.AppendLine("| --- | --- | --- | --- | --- |");
report.AppendLine($"| Natural-language search | {searchRows.Count(r => r.Pass)}/{searchRows.Count} ({searchCasePass:0}%) | {searchFieldPass:0}% | {Median(searchRows.Select(r => r.Seconds)):0.0} s | {P95(searchRows.Select(r => r.Seconds)):0.0} s |");
report.AppendLine($"| Description writer | {descriptionRows.Count(r => r.Pass)}/{descriptionRows.Count} ({descriptionCasePass:0}%) | {descriptionCheckPass:0}% | {Median(descriptionRows.Select(r => r.Seconds)):0.0} s | {P95(descriptionRows.Select(r => r.Seconds)):0.0} s |");
if (ragRows.Count > 0)
    report.AppendLine($"| RAG shopping assistant | {ragRows.Count(r => r.Pass)}/{ragRows.Count} ({ragCasePass:0}%) | retrieval {ragRows.Count(r => r.RetrievalHit)}/{ragRows.Count(r => r.Answerable)} | {Median(ragRows.Select(r => r.Seconds)):0.0} s | {P95(ragRows.Select(r => r.Seconds)):0.0} s |");
report.AppendLine();
report.AppendLine("## Natural-language search");
report.AppendLine();
report.AppendLine("| Case | Question | Result | What was wrong |");
report.AppendLine("| --- | --- | --- | --- |");
foreach (var row in searchRows)
    report.AppendLine($"| {row.Id} | {row.Query} | {(row.Pass ? "pass" : "FAIL")}{(row.AiUsed ? "" : " (model not used)")} | {row.Details} |");
report.AppendLine();
report.AppendLine("## Description writer");
report.AppendLine();
report.AppendLine("| Case | Product | Result | What was wrong |");
report.AppendLine("| --- | --- | --- | --- |");
foreach (var row in descriptionRows)
    report.AppendLine($"| {row.Id} | {row.Product} | {(row.Pass ? "pass" : "FAIL")} | {row.Details} |");
report.AppendLine();
report.AppendLine("### Generated descriptions");
foreach (var row in descriptionRows)
{
    report.AppendLine();
    report.AppendLine($"**{row.Id} · {row.Product}:** {row.Text}");
}

if (ragRows.Count > 0)
{
    report.AppendLine();
    report.AppendLine("## RAG shopping assistant");
    report.AppendLine();
    report.AppendLine("Top = best similarity of any chunk; Expected = similarity of the chunk that should be found (0 = not in the top results).");
    report.AppendLine();
    report.AppendLine("| Case | Question | Result | Kind | Top | Expected | What was wrong |");
    report.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
    foreach (var row in ragRows)
        report.AppendLine($"| {row.Id} | {row.Question} | {(row.Pass ? "pass" : "FAIL")} | {row.Kind} | {row.TopScore:0.00} | {row.ExpectedScore:0.00} | {row.Details} |");
    report.AppendLine();
    report.AppendLine("### Answers");
    foreach (var row in ragRows)
    {
        report.AppendLine();
        report.AppendLine($"**{row.Id} · {row.Question}** ({row.Kind}): {row.Answer}");
    }
}

Directory.CreateDirectory(outputFolder);
var fileStamp = DateTime.Now.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture);
var safeModel = Regex.Replace(model, "[^A-Za-z0-9.-]", "-");
var reportPath = Path.Combine(outputFolder, $"{fileStamp}-{safeModel}.md");
await File.WriteAllTextAsync(reportPath, report.ToString());
await File.WriteAllTextAsync(Path.Combine(outputFolder, "latest.md"), report.ToString());
await File.WriteAllTextAsync(Path.Combine(outputFolder, "latest.json"), JsonSerializer.Serialize(new
{
    model, date = stamp,
    search = new { cases = searchRows.Count, passed = searchRows.Count(r => r.Pass), fieldAccuracy = Math.Round(searchFieldPass, 1) },
    descriptions = new { cases = descriptionRows.Count, passed = descriptionRows.Count(r => r.Pass), checkAccuracy = Math.Round(descriptionCheckPass, 1) },
    rag = new { cases = ragRows.Count, passed = ragRows.Count(r => r.Pass), retrievalHits = ragRows.Count(r => r.RetrievalHit) }
}, new JsonSerializerOptions { WriteIndented = true }));

Console.WriteLine();
Console.WriteLine($"SEARCH: {searchRows.Count(r => r.Pass)}/{searchRows.Count} cases, {searchFieldPass:0}% of checks");
Console.WriteLine($"DESCRIPTIONS: {descriptionRows.Count(r => r.Pass)}/{descriptionRows.Count} cases, {descriptionCheckPass:0}% of checks");
Console.WriteLine($"RAG: {ragRows.Count(r => r.Pass)}/{ragRows.Count} cases, retrieval {ragRows.Count(r => r.RetrievalHit)}/{ragRows.Count(r => r.Answerable)}");
Console.WriteLine($"EVALS FINISHED · report: {reportPath}");
return 0;

static double Median(IEnumerable<double> values) { var sorted = values.Order().ToArray(); return sorted.Length == 0 ? 0 : sorted[sorted.Length / 2]; }

static Dictionary<string, string> ParseArguments(string[] args)
{
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 0; i + 1 < args.Length; i += 2)
        if (args[i].StartsWith("--")) result[args[i][2..]] = args[i + 1];
    return result;
}
