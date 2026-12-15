# 18. Seller operations agent (tool calling with human approval)

## What it does

On **My shop → Assistant** (`/seller/assistant`) a seller asks in plain words:

- "Which products are running low on stock?" / "Which orders do I still need to ship?" / "What sold best this month?"
- "Set the stock of the speckled mug to 30." / "Hide every product that is sold out." / "Make the mango pickle 8.50."

The model decides which **tools** to call, reads the results and answers. It can **look things up** on its own,
but it can **never change anything**: changes come back as *proposals*, and the seller presses **Approve** or
**Dismiss** on each one.

This is an **agent**: a model in a loop that picks tools, sees their results and decides the next step. The
difference from steps 1–4 (one model call, fixed flow) is that the model now controls the flow. So the safety
has to come from **what the tools allow**, not from what the prompt asks.

| Where | What |
|---|---|
| Web | `/seller/assistant` ("Assistant" link on My products and Orders to ship) |
| API | `POST /api/seller/agent` `{ "message": "..." }` → message, proposals, steps, notes (SellerOnly, AI rate limit) |
| API | `POST /api/seller/agent/apply` `{ kind, productId, before, after }` → applies ONE approved proposal |
| Code | `src/Marketplace.Application/Ai/Agents/SellerAgent.cs`, `SellerAgentActions.cs` |

## The tools

| Tool | Kind | What it does |
|---|---|---|
| `list_my_products(low_stock_threshold?)` | read | id, name, price, stock, visible |
| `list_orders_to_ship()` | read | order number, date, items, subtotal of orders not shipped yet (no customer e-mail) |
| `sales_summary(days?)` | read | units and revenue per product over the last N days |
| `propose_stock_change(product_id, new_stock, reason?)` | propose | validated proposal, not saved |
| `propose_price_change(product_id, new_price, reason?)` | propose | validated proposal, warning if the price changes by 50 % or more |
| `propose_visibility_change(product_id, visible, reason?)` | propose | show or hide, not saved |

Tools are declared with `AIFunctionFactory.Create` (Microsoft.Extensions.AI), which turns the parameters and
`[Description]` attributes into the JSON schema the model sees. Ollama's `llama3.2:3b` supports tool calling;
Azure OpenAI models do too, with no code change.

## The loop (`SellerAgent.RunAsync`)

```
messages = [system prompt, seller's request]
repeat at most 6 times:
    response = model(messages, tools)
    no tool calls?  → that text is the answer, stop
    for each tool call:
        run it in C# as THIS seller  →  add the result as a "tool" message
checks on the final message → reply { message, proposals, steps, notes }
```

We run the tool calls ourselves instead of using the `UseFunctionInvocation()` middleware, so the code
controls every step: the seller id, validation, the step limit and the trace that is shown to the seller.

## Safety by design

| Risk | What stops it |
|---|---|
| The model changes data on its own | There is no write tool. `propose_*` only builds a proposal; saving happens only in `SellerAgentActions` after the seller presses Approve. Evals check that nothing is saved. |
| Acting on another shop | Tools never take a seller id: it comes from the JWT. They use `SellerProductService` / `OrderService`, so the existing ownership checks apply (another shop's product = "not found"). |
| Wrong or invented values | Every proposal is validated in code: product must be this shop's (id or exact name), stock 0–100,000, price > 0 with 2 decimals, no "change" to the current value. Errors go back to the model as text so it can correct itself. |
| An old proposal overwrites newer data | A proposal carries the value it was based on (`before`). Approve refuses with 409 if the product changed since, and a second Approve of the same proposal also gets 409. |
| Dangerous requests (delete, refund, e-mail customers) | No tool exists for them, so the agent cannot do them whatever the prompt says. |
| Endless loops / cost | At most 6 model calls per request, plus the per-user AI rate limit. |
| Personal data | Customer e-mail addresses are never sent to the model (data minimisation). |
| Invented numbers in the answer | Every number in the final message must appear in a tool result or the request; otherwise the message is replaced by a neutral summary. |
| "It's done!" when it isn't | The prompt says changes are only proposed; the evals check the message never claims a change was made. |
| The seller can't see why | Every tool call is returned as a step ("How I worked this out"). |

## Tests and evals

- **Unit tests** (`tests/Marketplace.UnitTests/Application/Agents/SellerAgentTests.cs`, 19 tests) use a scripted
  fake model (`SequenceChatClient`) that plays back tool calls. They cover: results go back to the model,
  proposals are never saved, names and text numbers are accepted, another shop's product, invalid values,
  large price change warning, unknown tools, the step limit, no e-mails sent, sales totals, invented numbers,
  model outage, non-sellers, and approve / outdated / not-yours / hide.
- **Integration tests** (`SellerAgentTests`): SellerOnly on both endpoints; propose → product unchanged →
  approve → stock changed → approve again = 409; another seller's approve = 404.
- **Smoke tests** (`dev-setup.cmd`) with the real model: a low-stock question calls `list_my_products`;
  "Set the stock of … to 7" proposes 3 → 7 without saving; Approve applies it once.
- **Evals** (`datasets/agent-cases.json`, 10 requests on a fixed shop): right tools called, exactly the
  expected proposals (no more, no less), nothing saved, facts in the message, and nothing it must not say
  ("has been updated", customer e-mails). Includes requests it must refuse: delete, e-mail a customer, set every price to 0.

### Eval results (llama3.2:3b)

See the table below and `evals/reports/latest.md`.

## Limits and next steps

- One request at a time (no chat history yet).
- A 3B model sometimes needs two tries to pick the right tool; a larger model (Azure OpenAI) is expected to do
  better. The evals let us compare the two with numbers.
- Bulk changes ("restock everything under 5") create one proposal per product; for large shops this needs a
  bulk-approve screen.
- Next: observability (log every model call and tool call with duration and token counts), then Azure OpenAI.
