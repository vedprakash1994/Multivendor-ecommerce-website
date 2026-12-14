# 16. Evals: scoring the AI features

## What an eval is and why we need one

Unit tests check our **code** with a fake model, so they always give the same answer. They cannot tell us
whether the **real** model gives good answers. An eval does that: a fixed list of inputs with expected
results, run against the real model, scored automatically and saved as a report.

We use evals to:

- measure a prompt or code change with numbers instead of "it looks better";
- catch regressions when the model, prompt or library version changes;
- compare providers before switching (Ollama `llama3.2:3b` today, Azure OpenAI later): run the same
  eval on both and compare the reports.

## How to run it

1. Run `dev-setup.cmd` once (it starts Ollama and pulls the model).
2. Double-click `run-evals.cmd` in the repo root (or run `scripts\run-evals.ps1`).
3. Read `evals/reports/latest.md`. Every run also keeps a timestamped copy
   (`<yyyyMMdd-HHmm>-<model>.md`) and `latest.json` for tools. The console log goes to
   `.local-setup/evals-log.txt` (UTF-8).

Options: `dotnet run --project evals/Marketplace.Evals -- --endpoint http://localhost:11434 --model llama3.2:3b --out evals/reports`.

## How it is built

| Part | File | What it does |
|---|---|---|
| Runner | `evals/Marketplace.Evals/Program.cs` | Console app. Calls the real `CatalogSearchAssistant` and `ProductDescriptionWriter` with a real `OllamaApiClient`, scores every case, writes the reports. |
| Stubs | `evals/Marketplace.Evals/EvalStubs.cs` | In-memory categories (same ids as the seed), an approved test shop and a product repository, so no SQL Server is needed. |
| Search cases | `datasets/search-cases.json` | 20 questions (S01–S20) with the expected category, min/max price, in-stock and sort. |
| Description cases | `datasets/description-cases.json` | 6 products (D01–D06) with notes and the facts that must appear. |

Because the runner calls the same Application classes as the API, the eval tests the **whole AI feature**:
prompt, model, and our guardrail code together.

### What is checked

**Search:** category (or "no category" for vague questions), min price, max price, in-stock flag, sort.

**Descriptions:**

- every `mustMention` fact from the notes is present (for example `350`, `2 cm`, `medium`);
- no forbidden claims (`award`, `certified`, `organic`, `guarantee`, `free shipping`, `%` …);
- every number in the text appears in the product name or notes (no invented numbers);
- 40–160 words, 2–4 highlights.

## Results (llama3.2:3b, 14 Dec 2026)

| Run | Search cases | Search checks | Description cases | Description checks | Description median |
|---|---|---|---|---|---|
| Baseline (16:42) | 18/20 (90%) | 96% | 2/6 (33%) | 87% | 11.0 s |
| After changes (16:59) | **20/20 (100%)** | **100%** | **5/6 (83%)** | **93%** | 23.6 s |

Search latency stayed the same (median 3.8 s).

### What the baseline found, and what we changed

| Finding | Change |
|---|---|
| "cheap gifts" was sorted by name; the model also chose the catch-all category "Other". | Code now maps price words (cheap, budget, affordable / premium, luxury) to a price sort when the model gives none, and never uses "Other" as a filter. |
| "a gift for my sister" was filtered to Jewellery. | Prompt: use a category only when the request names a kind of product; vague requests get none. |
| Descriptions dropped sizes and weights (350 ml, 250 g, 2 cm, 45 x 45 cm). | Prompt: mention every fact and copy numbers with units exactly. |
| Invented numbers and claims ("100% linen", "hand-picked"), shop name, filler words. | Prompt rules, plus a **code check with one retry** (below). |

### The check-and-retry step

`ProductDescriptionWriter.FindProblems` checks each draft in code: every number from the notes must
appear, no other number may appear, and the text must have at least 50 words. If there are problems,
the writer asks the model **once** more with the problems listed, then keeps whichever draft has fewer
problems. If the retry fails, the first draft is returned (the seller reviews it anyway).

Only numbers are echoed back to the model, never free text from the notes, so the feedback cannot carry
a prompt injection outside the `<notes>` fence.

**Trade-off:** many drafts from the 3B model need the retry, so the median description time went from
11 s to 24 s. That is acceptable for a seller tool with a "Suggest with AI" button; a bigger model
(Azure OpenAI) should rarely need the retry.

## Known gaps

- **D04** still fails: the model writes "100% natural linen" even after the retry. We report it instead of
  silently editing model text.
- Invented phrases without numbers (for example "carefully crafted in small batches") pass the code checks;
  they would need a second model as judge ("LLM-as-judge"), which is a later step.
- 26 cases is a small set. Add a case every time a real user query goes wrong.
- One run per change; small models vary between runs, so compare a few runs before trusting a 1-case difference.

## Next

Run the same eval against Azure OpenAI when we switch providers, and keep the reports side by side.
