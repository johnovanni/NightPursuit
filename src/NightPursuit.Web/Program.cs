using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using NightPursuit.Web;

[assembly: SupportedOSPlatform("browser")]   // this app only ever runs in a web browser

// Blazor loads the .NET runtime; there are no Razor components. The page (wwwroot/js/main.js and the modules it imports)
// replays the game's drawing on a canvas and handles tilt and touches, calling into GameInterop.
var host = WebAssemblyHostBuilder.CreateDefault(args).Build();
// The page's modules are not fingerprinted as the .NET files are, and GitHub Pages lets a phone keep any file for 10
// minutes. So main.js is imported with this build's version (Version+commit) in its address, and it imports the other
// modules with the same: a new build never runs with modules from the phone's cache of an older one (D238).
var build = typeof(GameInterop).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
await JSHost.ImportAsync("main", $"../js/main.js?v={Uri.EscapeDataString(build)}");   // relative to _framework/
GameInterop.Start();
await host.RunAsync();
