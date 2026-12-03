namespace Marketplace.Contracts.Accounts;

public sealed record AccountRegistered(Guid UserId, string Email, DateTimeOffset RegisteredAt);
