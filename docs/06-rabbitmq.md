# 7. RabbitMQ messaging

## What and why

RabbitMQ is a broker. A producer publishes a message; a consumer processes it later. This separates work such as email, audit, or analytics from the HTTP request and lets consumers retry independently.

Use messages for work that does not need to finish before responding. Keep customer-visible state in SQL. RabbitMQ is not the source of truth for orders; SQL remains authoritative.

## Current example

1. `AuthenticationService.RegisterAsync` saves a Customer through `IUserRepository`.
2. It publishes the `AccountRegistered` contract through `IMessagePublisher`.
3. `RabbitMqMessagePublisher` serializes JSON, declares a durable queue, sets persistent message metadata, and publishes to `marketplace.account-registered`.
4. `AccountRegisteredConsumer` receives with manual acknowledgements, logs the user ID, and acknowledges successful handling.
5. Docker Compose exposes the broker at `localhost:5672` and management at `localhost:15672`.

The event payload is in `Marketplace.Contracts`; the port is in Application; publisher/consumer adapters are in Infrastructure; DI is configured in API Program.cs.

## Reliability concepts

- **Durable queue and persistent message:** request broker retention through restart; production also needs durable broker storage/monitoring.
- **Manual acknowledgement:** acknowledge after processing; unacked messages may be redelivered.
- **Idempotency:** safely handle duplicate delivery. Use an event ID and processed-message storage for real side effects.
- **Retry/dead-letter:** retry transient failures with backoff; route poison messages to a dead-letter queue instead of looping forever.
- **Publisher confirms:** production publishers should confirm broker acceptance and handle negative confirms.
- **Transactional outbox:** this demo saves the account, then publishes. A broker outage can leave a saved account without its event. Before order/financial workflows, write an outbox record in the same SQL transaction, then dispatch and mark it delivered.
- **Schema versioning:** version event contracts deliberately; do not silently break consumers when renaming fields.

The current consumer only logs events; it is not an email service. It retries connection after failure and uses asynchronous RabbitMQ client APIs.
