using System.Text.Json.Serialization;
using FinRag.Api;
using FinRag.Core;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddFinRag(builder.Configuration);
builder.Services.AddSingleton<ChatStream>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
app.MapFinRagApi();

// Собранный фронтенд (web/dist) раздаётся тем же сервером; в разработке — Vite с proxy на /api.
var dist = RepoPaths.Resolve("web/dist");
if (Directory.Exists(dist))
{
    var files = new PhysicalFileProvider(dist);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
    app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = files });
}

app.Run();
