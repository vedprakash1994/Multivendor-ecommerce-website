# AI product description writer (FDE track, step 1)

## What

On the seller's product form, **Suggest with AI** writes a draft description from the product name, category, the seller's notes (facts like size and material) and a tone (warm, professional, playful). The draft fills the description box; the seller edits it and saves as usual. **Nothing is saved automatically**: a human always reviews AI output.

`POST /api/seller/ai/product-description` (SellerOnly, rate limited)
```json
{ "productName": "Stoneware mug", "categoryId": "c0000000-0000-0000-0000-000000000002",
  "notes": "hand-thrown, 350 ml, speckled glaze", "tone": "warm" }
→ 200 { "description": "...", "highlights": ["...", "..."] }
```

## The model: Ollama now, Azure OpenAI later

| Setting | Value | Where |
|---|---|---|
| Provider | Ollama (local, free, runs in Docker: `marketlane-ollama`) | `compose.yaml` |
| Model | `llama3.2:3b` (about 2 GB, downloaded by `dev-setup.cmd`) | `Ai:Ollama:Model` |
| Endpoint | `http://localhost:11434` | `Ai:Ollama:Endpoint` (User Secrets) |
| Timeout | 120 s | `Ai:TimeoutSeconds` |
| Rate limit | 10 requests per minute per seller | `Ai:RequestsPerMinute` |

The application code only knows **`IChatClient`** (Microsoft.Extensions.AI). `Program.cs` decides which model is behind it, with one `AddChatClient(...)` line. Moving to Azure OpenAI means replacing that line (OllamaSharp → Azure OpenAI client) and the settings; `ProductDescriptionWriter` and its tests do not change.

On a laptop CPU the first answer takes about 30–60 s (the model loads into memory); later ones are faster. A GPU or Azure OpenAI answers in a few seconds.

## Guardrails (the part interviewers ask about)

| Risk | Guardrail | Where |
|---|---|---|
| Anyone burning AI capacity or cost | SellerOnly policy + approved shop + 10 requests/minute per user (429) | `SellerAiController`, `AiRateLimit` |
| Junk or huge input | Name 2–200 chars, notes ≤ 500, tone from a fixed list; invalid input never reaches the model | API validation + `ProductDescriptionWriter` |
| Prompt injection via notes | Instructions live in the system message; notes are fenced in `<notes>` tags, the model is told to ignore instructions inside them, and a `</notes>` typed by the seller is removed | `ProductDescriptionWriter` |
| Made-up facts (hallucination) | The prompt forbids inventing materials, sizes, certifications, origins, health claims, prices; the seller must review (UI says so) | System prompt + UI |
| Unparseable output | Structured output (`GetResponseAsync<ModelOutput>`) with a JSON schema; failure → friendly 503, never a crash | `ProductDescriptionWriter` |
| Messy output | Markdown symbols and HTML tags stripped, whitespace collapsed, max 1200 chars, max 4 unique highlights | `ProductDescriptionWriter.Clean` |
| Model down or slow | Timeout, then 503 "not available right now"; the seller can still type a description | catch blocks + UI |
| Leaking internals | Error messages never include exception text | unit test `A_model_that_is_down...` |

## Testing AI code

- **Unit tests** (`ProductDescriptionWriterTests`) use a scripted `FakeChatClient`: they check the prompt content and the notes fence, cleaning, highlight limits, bad JSON, outages, and that invalid input never calls the model.
- **Integration tests** (`AiDescriptionTests`) replace `IChatClient` with `ScriptedChatClient` in `WebApplicationFactory`: 200 for sellers, 403/401 for others, 400 for invalid input, 503 on outage, and the per-user 10/minute rate limit.
- **The setup script** makes one call to the **real** local model and logs the sample description in `.local-setup\setup-log.txt`.

Fakes test *our* code (prompt, guardrails, error handling). They cannot tell whether the model's writing is good. That needs **evals**: a fixed set of products with checks such as "mentions only facts from the notes", scored on every model or prompt change. That is a later step in the FDE track.

## First real output (llama3.2:3b, CPU, 54 s)

> A hand-thrown stoneware mug with a speckled glaze, perfect for your daily cup of coffee or tea. Made from high-quality ceramic materials, this mug is both functional and decorative. Its unique speckled design adds a touch of personality to any room. The 350 ml capacity is ideal for a single serving. With its durable construction, this mug is also dishwasher safe.

Every fact came from the notes, but "high-quality" and "durable construction" are filler a small model adds. This is exactly why the seller reviews the draft, and why evals come next.
