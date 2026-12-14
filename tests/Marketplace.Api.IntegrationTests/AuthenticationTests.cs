using System.Net;
using System.Net.Http.Json;
using Marketplace.Api.IntegrationTests.Infrastructure;
using Marketplace.Contracts.Accounts;

namespace Marketplace.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AuthenticationTests(MarketplaceApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Register_returns_a_customer_token_and_publishes_an_event()
    {
        var email = UniqueEmail();

        var auth = await RegisterAsync(email);

        Assert.Equal("Customer", auth.Role);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        Assert.Contains(Factory.Messages.Published, message => message is AccountRegistered registered && registered.Email == email);
    }

    [Fact]
    public async Task The_same_email_cannot_register_twice()
    {
        var email = UniqueEmail();
        await RegisterAsync(email);

        var second = await Anonymous.PostAsJsonAsync("/api/auth/register", new { email, password = Password });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email", "Correct-Horse-Battery-9")]
    [InlineData("short@test.local", "short")]
    public async Task Register_validates_input(string email, string password)
    {
        var response = await Anonymous.PostAsJsonAsync("/api/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_gets_401_with_a_generic_message()
    {
        var email = UniqueEmail();
        await RegisterAsync(email);

        var response = await Anonymous.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong-Password-123" });
        var unknownUser = await Anonymous.PostAsJsonAsync("/api/auth/login", new { email = UniqueEmail(), password = "Wrong-Password-123" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        // Same answer for "wrong password" and "no such user", so attackers cannot discover accounts.
        Assert.Equal(await response.Content.ReadAsStringAsync(), await unknownUser.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Me_requires_a_token()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Anonymous.GetAsync("/api/auth/me")).StatusCode);

        var auth = await RegisterAsync();
        Assert.Equal(HttpStatusCode.OK, (await ClientWith(auth.AccessToken).GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task A_tampered_token_is_rejected()
    {
        var auth = await RegisterAsync();
        var tampered = auth.AccessToken[..^4] + (auth.AccessToken.EndsWith("AAAA") ? "BBBB" : "AAAA");

        var response = await ClientWith(tampered).GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
