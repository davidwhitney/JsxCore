using System.Text.Json.Serialization;
using JsxCore;
using JsxCore.Hosting;
using JsxCore.Mvc;
using JsxCore.TypeScript;

var builder = WebApplication.CreateBuilder(args);

builder.AddJsxCore(options =>
{
    options.DefaultRenderMode = RenderMode.Server;
    options.JsonSerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
});

var app = builder.Build();
app.UseJsxCore();

app.MapGet("/", () =>
{
    var model = new IndexModel("Native AOT", DateTimeOffset.UtcNow);
    return Results.Extensions.Jsx("Home/Index", model);
});

app.Run();

[JsxModel]
public sealed record IndexModel(string Mode, DateTimeOffset RenderedAt);

[JsonSerializable(typeof(IndexModel))]
internal sealed partial class AppJsonContext : JsonSerializerContext;
