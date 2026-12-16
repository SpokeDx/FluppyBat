using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SQFLUPPY2.Front;
using SQFLUPPY2.Front.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Адрес backend API сервера SQFLUPPY2 (см. launchSettings.json)
builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri("http://localhost:5079/")
});

builder.Services.AddScoped<LobbyApiClient>();

await builder.Build().RunAsync();
