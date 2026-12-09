using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NightPursuit.Web;

[assembly: SupportedOSPlatform("browser")]   // this app only ever runs in a web browser

// Blazor loads the .NET runtime; there are no Razor components. The page (wwwroot/js/main.js and the modules it imports)
// replays the game's drawing on a canvas and handles tilt and touches, calling into GameInterop.
var host = WebAssemblyHostBuilder.CreateDefault(args).Build();
await JSHost.ImportAsync("main", "../js/main.js");   // relative to _framework/
GameInterop.Start();
await host.RunAsync();
