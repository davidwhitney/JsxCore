using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JsxCore.Mvc;
using JsxCore.Rendering;
using JsxCore.Tests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace JsxCore.Tests.Component.Rendering;

/// <summary>
/// Exercises every runtime rendering path with reflection serialisation stripped from
/// <see cref="JsxCoreOptions.JsonSerializerOptions"/>, proving that JsxCore's internal manifest,
/// context, import map, mount script, and hot reload payloads rely purely on source-generated
/// metadata while model serialisation goes through the caller's <see cref="JsonSerializerContext"/>.
/// </summary>
public partial class SourceGeneratedRenderingTests
{
    private static void ConfigureSourceGeneratedOnly(JsxCoreOptions options)
    {
        // Replace the reflection-based resolver entirely: any unattributed type handed to
        // JsxCoreOptions.JsonSerializerOptions will throw NotSupportedException immediately.
        options.JsonSerializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = AotTestModelJsonContext.Default
        };
    }

    private static JsxProjectFixture CreateStyledProject()
    {
        var project = JsxProjectFixture.Create();
        project.AddFile("wwwroot/css/app.css", "body { margin: 0; }");
        project.AddView("Shared/Card.tsx", """
            import "/css/app.css";
            import type { JsxNode } from "dotnet:rendering";
            export function Card({ title, children }: { title: string; children?: JsxNode }) {
                return <section class="card"><h2>{title}</h2>{children}</section>;
            }
            """);
        project.AddView("Home/Index.tsx", """
            import { Card } from "../Shared/Card.tsx";
            import type { ViewProps } from "dotnet:rendering";
            export const head = (model: { name: string }) => ({
                title: `Page for ${model.name}`,
                meta: [{ name: "description", content: `Hello ${model.name}` }]
            });
            export default function Index({ model, context }: ViewProps<{ name: string; items: string[] }>) {
                return (
                    <Card title={`Hello ${model.name}`}>
                        <p data-path={String(context.path)}>{String(context.environment)}</p>
                        <ul>{model.items.map((item) => <li key={item}>{item}</li>)}</ul>
                    </Card>
                );
            }
            """);
        project.AddView("Home/Static.tsx", """
            export const head = { title: "Static page" };
            export default function Static({ context }: { context: Record<string, unknown> }) {
                return <main><h1>No model</h1><span>{String(context.path)}</span></main>;
            }
            """);
        return project;
    }

    private static AotViewModel SampleModel => new("Ada", ["first", "second"]);

    [Fact]
    public async Task ServerMode_ReflectionDisabled_RendersMarkupHeadStylesAndContext()
    {
        using var project = CreateStyledProject();
        await using var host = await JsxTestHost.StartAsync(
            project,
            configure: options =>
            {
                ConfigureSourceGeneratedOnly(options);
                options.HotReload = false;
                options.ContextValues["environment"] = "aot-test";
            },
            configureApp: app =>
            {
                app.MapGet("/aot/server", (HttpContext http) =>
                {
                    http.Items[JsxContextItems.Key] = new Dictionary<string, object?>
                    {
                        ["requestTag"] = "req-1",
                        ["attempt"] = 2,
                        ["verified"] = true
                    };
                    return Results.Extensions.Jsx("Home/Index", SampleModel, RenderMode.Server);
                });
            });

        var html = await host.GetStringAsync("/aot/server");

        html.ShouldContain("<title>Page for Ada</title>");
        html.ShouldContain("""<meta name="description" content="Hello Ada">""");
        html.ShouldContain("""<link rel="stylesheet" href="/css/app.css">""");
        html.ShouldContain("<h2>Hello Ada</h2>");
        html.ShouldContain("""<p data-path="/aot/server">aot-test</p>""");
        html.ShouldContain("<li>first</li>");
        html.ShouldContain("<li>second</li>");
        html.ShouldNotContain("mountView");
        html.ShouldNotContain("jsxcore-model");
    }

    [Fact]
    public async Task ClientMode_ReflectionDisabled_ReadsHeadAndEmitsModelImportMapAndMountScript()
    {
        using var project = CreateStyledProject();
        await using var host = await JsxTestHost.StartAsync(
            project,
            configure: options =>
            {
                ConfigureSourceGeneratedOnly(options);
                options.HotReload = true;
            },
            configureApp: app =>
            {
                app.MapGet("/aot/client", () =>
                    Results.Extensions.Jsx("Home/Index", SampleModel, RenderMode.Client));
            });

        var html = await host.GetStringAsync("/aot/client");

        html.ShouldContain("<title>Page for Ada</title>");
        html.ShouldContain("""<div id="jsxcore-root"></div>""");
        html.ShouldContain("""<script type="importmap">{"imports":{""");
        html.ShouldContain("""<script type="application/json" id="jsxcore-model">{"name":"Ada","items":["first","second"]}</script>""");
        html.ShouldContain("""window.__jsxcore_context = {"path":"/aot/client"};""");
        html.ShouldContain("""mountView(Component, {"containerId":"jsxcore-root","modelId":"jsxcore-model","hydrate":false});""");
        html.ShouldContain("""window.__jsxcore_hmr = {"endpoint":"/_jsx/hmr","entry":"/_jsx/v""");
        html.ShouldNotContain("<h2>Hello Ada</h2>");
    }

    [Fact]
    public async Task HybridMode_ReflectionDisabled_EmitsServerMarkupAndHydratingMountScript()
    {
        using var project = CreateStyledProject();
        await using var host = await JsxTestHost.StartAsync(
            project,
            configure: options =>
            {
                ConfigureSourceGeneratedOnly(options);
                options.HotReload = false;
            },
            configureApp: app =>
            {
                app.MapGet("/aot/hybrid", () =>
                    Results.Extensions.Jsx("Home/Index", SampleModel, RenderMode.ServerAndClient));
            });

        var html = await host.GetStringAsync("/aot/hybrid");

        html.ShouldContain("<h2>Hello Ada</h2>");
        html.ShouldContain("""<script type="application/json" id="jsxcore-model">{"name":"Ada","items":["first","second"]}</script>""");
        html.ShouldContain("""mountView(Component, {"containerId":"jsxcore-root","modelId":"jsxcore-model","hydrate":true});""");
    }

    [Fact]
    public async Task NullModel_ReflectionDisabled_RendersInBothServerAndClientModes()
    {
        using var project = CreateStyledProject();
        await using var host = await JsxTestHost.StartAsync(
            project,
            configure: options =>
            {
                ConfigureSourceGeneratedOnly(options);
                options.HotReload = false;
            },
            configureApp: app =>
            {
                app.MapGet("/aot/null-server", () =>
                    Results.Extensions.Jsx("Home/Static", model: null, RenderMode.Server));
                app.MapGet("/aot/null-client", () =>
                    Results.Extensions.Jsx("Home/Static", model: null, RenderMode.Client));
            });

        var serverHtml = await host.GetStringAsync("/aot/null-server");
        serverHtml.ShouldContain("<title>Static page</title>");
        serverHtml.ShouldContain("<main><h1>No model</h1><span>/aot/null-server</span></main>");

        var clientHtml = await host.GetStringAsync("/aot/null-client");
        clientHtml.ShouldContain("<title>Static page</title>");
        clientHtml.ShouldContain("""<script type="application/json" id="jsxcore-model">null</script>""");
    }

    [Fact]
    public async Task UnregisteredModel_ReflectionDisabled_FailsWithNotSupportedException()
    {
        using var project = CreateStyledProject();
        ConfigureSourceGeneratedOnly(project.Options);
        await project.CompileAsync();

        await Should.ThrowAsync<NotSupportedException>(
            () => project.RenderAsync("Home/Index", new UnregisteredModel("Boom")));

        await using var host = await JsxTestHost.StartAsync(
            project,
            configure: ConfigureSourceGeneratedOnly,
            configureApp: app =>
            {
                app.MapGet("/aot/unregistered", () =>
                    Results.Extensions.Jsx("Home/Index", new UnregisteredModel("Boom"), RenderMode.Server));
            });

        var response = await host.Client.GetAsync("/aot/unregistered");
        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        var body = await response.Content.ReadAsStringAsync();
        body.ShouldContain(nameof(NotSupportedException));
        body.ShouldContain(nameof(UnregisteredModel));
    }

    [Fact]
    public async Task HotReloadSocket_BrokenView_BroadcastsSourceGeneratedErrorPayload()
    {
        using var project = HostedViews.Project();
        project.Options.TypeChecking = TypeCheckingMode.Warn;

        await using var host = await JsxTestHost.StartAsync(project, options =>
        {
            ConfigureSourceGeneratedOnly(options);
            options.HotReload = true;
            options.WatchForChanges = true;
        });

        var webSocketClient = host.Server.CreateWebSocketClient();
        var uri = new Uri(host.Server.BaseAddress, "/_jsx/hmr");
        using var socket = await webSocketClient.ConnectAsync(uri, CancellationToken.None);

        project.AddView("Home/Index.tsx", """
            export default function Index() {
                const broken: number = "not a number";
                return <p>{broken}</p>;
            }
            """);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var buffer = new byte[4096];
        var received = await socket.ReceiveAsync(buffer, timeout.Token);
        var message = Encoding.UTF8.GetString(buffer, 0, received.Count);

        message.ShouldContain("\"type\":\"error\"");
        message.ShouldContain("\"title\":\"TypeScript compilation failed\"");
        message.ShouldContain("\"detail\":");
    }

    public sealed record AotViewModel(string Name, IReadOnlyList<string> Items);

    private sealed record UnregisteredModel(string Name);

    [JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
    [JsonSerializable(typeof(AotViewModel))]
    private sealed partial class AotTestModelJsonContext : JsonSerializerContext;
}
