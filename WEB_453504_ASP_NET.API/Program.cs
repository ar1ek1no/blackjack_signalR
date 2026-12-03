using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using WEB_453504_ASP_NET.API;
using WEB_453504_ASP_NET.API.Data;
using WEB_453504_ASP_NET.API.Endpoints;
using WEB_453504_ASP_NET.API.Game;
using WEB_453504_ASP_NET.API.Hubs;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddOpenApi();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();


builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<AppDbContext>());

// SignalR для игры: строго типизированный Hub, состояние столов живёт в памяти
builder.Services.AddSignalR()
    .AddJsonProtocol(o => o.PayloadSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
builder.Services.AddSingleton<GameManager>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAllClients", policy =>
    {
        policy.WithOrigins("http://localhost:8080", "https://localhost:7004", "http://localhost:5004")
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});
builder.AddSwaggerWithKeycloak();

var connectionString = builder.Configuration.GetConnectionString("Postgres");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

var authServer = builder.Configuration.GetSection("Keycloak").Get<AuthServerData>();


builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, o =>
{
    o.MetadataAddress = $"{authServer.Host}/realms/{authServer.Realm}/.well-known/openid-configuration";
    o.Authority = $"{authServer.Host}/realms/{authServer.Realm}";
    o.Audience = "account";
    o.RequireHttpsMetadata = false;
});
builder.Services.AddAuthorization(opt =>
{
    opt.AddPolicy("admin", p => p.RequireRole("POWER-USER"));
});

builder.Services.AddHybridCache();
builder.Services.AddStackExchangeRedisCache(opt =>
{
    opt.InstanceName = "labs_";
    opt.Configuration = builder
    .Configuration
    .GetConnectionString("Redis");
});

var app = builder.Build();
await DbInitializer.SeedData(app);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwagger().UseSwaggerUI(options =>
    {
        options.OAuthClientId(builder.Configuration["Keycloak:ClientId"]!); 
        options.OAuthClientSecret(builder.Configuration["Keycloak:ClientSecret"]!);
        options.OAuthUsePkce();
    });
    app.MapGet("/", async (context) => context.Response.Redirect("/swagger"));
}

app.UseAuthentication();
app.UseAuthorization();

app.UseCors("AllowAllClients");

app.MapControllers();
app.UseStaticFiles();
app.MapStaticAssets();
app.UseHttpsRedirection();

app.MapMusicalInstrumentEndpoints();
app.MapHub<BlackjackHub>("/hubs/blackjack");

app.Run();
