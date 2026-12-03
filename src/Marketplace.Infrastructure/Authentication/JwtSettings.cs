namespace Marketplace.Infrastructure.Authentication;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "Marketlane.Api";
    public string Audience { get; set; } = "Marketlane.Client";
    public string SigningKey { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 30;
}
