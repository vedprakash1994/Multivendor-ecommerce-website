# Natural-language search (FDE track, step 2)

## What

On the home page, **Ask in your own words** turns a sentence into normal catalog filters:

> "cheapest coffee under 20" → category **Coffee & Tea**, max price **20**, sort **cheapest first** → 1 product

The filters then appear in the usual filter bar, so the shopper sees exactly what was understood and can change it. `POST /api/products/ai-search` `{ "query": "…" }` (public, rate limited) returns `{ query, aiUsed, interpretation, notes, results }`.

## Design: the AI translates, the tested code executes

```
shopper sentence ──► LLM (llama3.2:3b) ──► SearchIntent JSON
                                              │  validate against real categories, sorts, limits
                     PriceHints (plain code) ─┤  prices from the text, grounding check
                                              ▼
                                  SearchInterpretation ──► existing catalog search (Step 4) ──► results
```

- The model **never touches the database** and never sees hidden products or other users' data. The Step 4 search applies every rule (active products, approved shops, parameters against SQL injection).
- Everything the model returns is **validated**: unknown category → dropped, unknown sort → `name`, keyword that only repeats the category → dropped (it would hide that category's products).
- **Graceful degradation:** model down, slow or answering non-JSON → search still works as a plain text search (200 with `aiUsed: false` and a note), never an error.
- **Relaxation:** keywords too strict (0 results) while category or price still apply → keywords dropped, with a note "here are the closest products".

## The lesson from the first real run

The fake-model tests all passed, but the first call to the **real** model for *"cheapest coffee under 20"* returned:

```json
{"category":"coffee-and-tea","minPrice":20,"maxPrice":2000,"inStockOnly":true,"sort":"price_asc"}
```

Three mistakes: "under 20" became a **minimum**, **2000 was copied from the example in the prompt**, and **in-stock was switched on** without being asked. Result: 0 products.

The fix follows a core rule for production AI: **use plain code for anything with clear rules; use the model only for the fuzzy part.**

| Field | Decided by | Why |
|---|---|---|
| Price range | `PriceHints` (regular expressions: under/below/less than/up to, over/above/at least, between X and Y, ₹/Rs/$, "2k") | Clear grammar; code is exact and testable |
| A price only the model found | Used only if that number is **written in the shopper's text** (grounding check) | Stops invented or copied numbers |
| In stock only | Only if the text says "in stock", "available", "ready to ship" | Small models switch it on unasked |
| Category, keywords, sort | The model (then validated) | Fuzzy language: "a present for a tea lover" |

The prompt examples were also changed to contain no numbers the model could copy. After the fix the same question gives `maxPrice: 20`, no minimum, no stock filter, sort cheapest first: 1 result.

The exact wrong answer is now a unit test (`The_real_models_mistake_is_corrected_by_code`), so it can never come back.

## Tests

- `PriceHintsTests`: 12 phrasings, including "₹2000", "Rs. 1,500", "2k", "between 1500 to 500" and "toys under 2 kids can share" (the "k" of "kids" is not "thousand").
- `CatalogSearchAssistantTests`: intent mapping, invalid values dropped, grounding, stock words, fallback on outage and non-JSON, relaxation, prompt content.
- `AiSearchTests` (integration): real catalog results, hidden products never returned, outage still answers 200, 400 for empty or 200+ character questions.
- `dev-setup.cmd`: asks the real model "cheapest coffee under 20" and requires max price 20, no minimum, at least one result.

## Why this matters for FDE work

Clients rarely need "a chatbot". They need AI that fits into systems that already work, with the existing rules still enforced, and a clear answer to "what happens when the model is wrong or down?". This feature shows all three: translate-then-execute, validation and grounding, and graceful degradation. And the story of the first real run is the reason **evals** (a fixed set of questions scored against expected filters on every prompt or model change) are the next step.
