using System.Security.Cryptography;
using System.Text;
using Marketplace.Api.Authorization;
using Marketplace.Api.Development;
using Marketplace.Application.Authentication;
using Marketplace.Application.Carts;
using Marketplace.Application.Categories;
using Marketplace.Application.Messaging;
using Marketplace.Application.Orders;
using Marketplace.Application.Persistence;
using Marketplace.Application.Sellers;
using Marketplace.Application.Products;
using Marketplace.Application.Products.ListProducts;
using Marketplace.Application.Products.SellerProducts;
using Marketplace.Infrastructure.Authentication;
using Marketplace.Infrastructure.Carts;
using Marketplace.Infrastructure.Categories;
using Marketplace.Infrastructure.Messaging;
using Marketplace.Infrastructure.Orders;
using Marketplace.Infrastructure.Persistence;
using Marketplace.Infrastructure.Products;
using Marketplace.Infrastructure.Sellers;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
if (string.IsNullOrWhiteSpace(jwtSettings.SigningKey))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Configure Jwt:SigningKey using a secure production secret store.");

    jwtSettings.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
}
if (Encoding.UTF8.GetByteCount(jwtSettings.SigningKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 bytes.");

builder.Services.AddSingleton(Options.Create(jwtSettings));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorizationBuilder().AddMarketplacePolicies();
var databaseConnection = builder.Configuration.GetConnectionString("MarketplaceDb")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:MarketplaceDb using a secure local secret or environment variable.");
builder.Services.AddDbContext<MarketplaceDbContext>(options => options.UseSqlServer(databaseConnection));
builder.Services.Configure<RabbitMqSettings>(builder.Configuration.GetSection("RabbitMq"));
if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration["RabbitMq:Password"]))
    builder.Services.AddSingleton<IMessagePublisher, LoggingMessagePublisher>();
else
    builder.Services.AddSingleton<IMessagePublisher, RabbitMqMessagePublisher>();
builder.Services.AddHostedService<AccountRegisteredConsumer>();
builder.Services.AddHostedService<OrderPlacedConsumer>();
builder.Services.AddScoped<IUserRepository, SqlUserRepository>();
builder.Services.AddSingleton<IPasswordHasher, AspNetPasswordHasher>();
builder.Services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddScoped<IProductRepository, SqlProductRepository>();
builder.Services.AddScoped<ListProductsHandler>();
builder.Services.AddScoped<IUnitOfWork>(services => services.GetRequiredService<MarketplaceDbContext>());
builder.Services.AddScoped<ISellerRepository, SqlSellerRepository>();
builder.Services.AddScoped<SellerOnboardingService>();
builder.Services.AddScoped<SellerProductService>();
builder.Services.AddScoped<ICategoryRepository, SqlCategoryRepository>();
builder.Services.AddScoped<ICartRepository, SqlCartRepository>();
builder.Services.AddScoped<IOrderRepository, SqlOrderRepository>();
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<CheckoutService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(options => options.AddPolicy("Angular", policy =>
    policy.WithOrigins(builder.Configuration["Frontend:Origin"] ?? "http://localhost:4200").AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
if (!app.Environment.IsDevelopment())
    app.UseHttpsRedirection();
app.UseCors("Angular");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
await app.SeedDevelopmentAdminAsync();
app.Run();

/// <summary>Makes Program visible to WebApplicationFactory in the integration tests.</summary>
public partial class Program;
