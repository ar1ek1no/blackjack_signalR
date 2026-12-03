using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using WEB_453504_ASP_NET.BlazorWasm;
using WEB_453504_ASP_NET.BlazorWasm.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// адрес API берётся из wwwroot/appsettings.json (секция Api)
var apiUri = builder.Configuration["Api:ApiUri"] ?? "https://localhost:7002/";
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiUri) });

builder.Services.AddScoped<IDataService, DataService>();

builder.Services.AddOidcAuthentication(options =>
{
    // Configure your authentication provider options here.
    // For more information, see https://aka.ms/blazor-standalone-auth
    builder.Configuration.Bind("Keycloak", options.ProviderOptions);
});

await builder.Build().RunAsync();
