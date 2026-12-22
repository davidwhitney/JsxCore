using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using JsxCore.Compilation;
using JsxCore.Compilation.Assets;
using JsxCore.Compilation.Provisioning.PackageManagement.Native;
using JsxCore.Rendering;
using JsxCore.Serialization;
using JsxCore.TypeScript;
using Shouldly;

namespace JsxCore.Tests.Unit.Serialization;

public class SourceGeneratedJsonTests
{
    [Fact]
    public void ViewManifest_RoundTripsModulesStylesAndStringRenderModes()
    {
        var manifest = new ViewManifest
        {
            Modules = new Dictionary<string, ViewModule>(StringComparer.OrdinalIgnoreCase)
            {
                ["views/Shared/Layout.js"] = new(
                    Imports: [],
                    Styles: ["/base.css"],
                    Mode: null),
                ["views/Home/Index.js"] = new(
                    Imports: ["views/Shared/Layout.js"],
                    Styles: ["/base.css", "/index.css"],
                    Mode: RenderMode.Server),
                ["views/Account/Profile.js"] = new(
                    Imports: ["views/Shared/Layout.js"],
                    Styles: [],
                    Mode: RenderMode.Client),
                ["views/Error/NotFound.js"] = new(
                    Imports: [],
                    Styles: ["/404.css"],
                    Mode: RenderMode.ServerAndClient)
            }
        };

        manifest.HasContent.ShouldBeTrue();

        var json = manifest.ToJson();
        json.ShouldContain("\"Server\"");
        json.ShouldContain("\"Client\"");
        json.ShouldContain("\"ServerAndClient\"");
        json.ShouldNotContain("hasContent");

        var parsed = ViewManifest.Parse(json);
        parsed.ModeFor("views/Shared/Layout.js").ShouldBeNull();
        parsed.ModeFor("views/Home/Index.js").ShouldBe(RenderMode.Server);
        parsed.ModeFor("VIEWS\\HOME\\INDEX.JS").ShouldBe(RenderMode.Server);
        parsed.ModeFor("views/Account/Profile.js").ShouldBe(RenderMode.Client);
        parsed.ModeFor("views/Error/NotFound.js").ShouldBe(RenderMode.ServerAndClient);
        parsed.ModeFor("views/Missing.js").ShouldBeNull();
        parsed.ModeFor(string.Empty).ShouldBeNull();

        // Dependency styles come first and duplicates are removed case-insensitively.
        parsed.StylesFor("views/Home/Index.js").ShouldBe(["/base.css", "/index.css"]);
        parsed.StylesFor("\\views\\Home\\Index.js").ShouldBe(["/base.css", "/index.css"]);
        parsed.StylesFor("views/Missing.js").ShouldBeEmpty();
        parsed.StylesFor(string.Empty).ShouldBeEmpty();
    }

    [Fact]
    public void ViewManifest_CyclicImports_TerminatesWithoutDuplicatingStyles()
    {
        var manifest = new ViewManifest
        {
            Modules = new Dictionary<string, ViewModule>(StringComparer.OrdinalIgnoreCase)
            {
                ["a.js"] = new(Imports: ["b.js"], Styles: ["/a.css"]),
                ["b.js"] = new(Imports: ["a.js"], Styles: ["/b.css", "/A.css"])
            }
        };

        var parsed = ViewManifest.Parse(manifest.ToJson());

        parsed.StylesFor("a.js").ShouldBe(["/b.css", "/A.css"]);
    }

    [Theory]
    [InlineData("{not valid json")]
    [InlineData("null")]
    public void ViewManifest_MalformedOrNullJson_ReturnsEmptyManifest(string json)
    {
        var parsed = ViewManifest.Parse(json);

        parsed.Modules.ShouldBeEmpty();
        parsed.HasContent.ShouldBeFalse();
        parsed.ModeFor("Home/Index.js").ShouldBeNull();
        parsed.StylesFor("Home/Index.js").ShouldBeEmpty();
    }

    [Fact]
    public void ViewManifest_ReadFromDirectory_LoadsWrittenManifestAndHandlesMissingFile()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), "jsxcore-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);

        try
        {
            ViewManifest.ReadFrom(tempDirectory).Modules.ShouldBeEmpty();

            var manifest = new ViewManifest
            {
                Modules = new Dictionary<string, ViewModule>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Home/Index.js"] = new([], ["/site.css"], RenderMode.Server)
                }
            };

            File.WriteAllText(
                Path.Combine(tempDirectory, ViewAssets.ManifestFileName),
                manifest.ToJson());

            var loaded = ViewManifest.ReadFrom(tempDirectory);
            loaded.ModeFor("Home/Index.js").ShouldBe(RenderMode.Server);
            loaded.StylesFor("Home/Index.js").ShouldBe(["/site.css"]);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ServerRenderJsonContext_DeserialisesServerRenderResultWithFullHead()
    {
        const string json = """
            {
                "html": "<h1>Hello</h1>",
                "head": {
                    "title": "Home",
                    "meta": [{ "name": "description", "content": "Welcome" }],
                    "links": [{ "rel": "canonical", "href": "https://example.com/" }],
                    "scripts": [{ "src": "/analytics.js", "defer": "defer" }]
                }
            }
            """;

        var result = JsonSerializer.Deserialize(json, ServerRenderJsonContext.Default.ServerRenderResult);

        result.ShouldNotBeNull();
        result.Html.ShouldBe("<h1>Hello</h1>");
        result.Head.ShouldNotBeNull();
        result.Head.Title.ShouldBe("Home");
        result.Head.Meta.ShouldHaveSingleItem()["content"].ShouldBe("Welcome");
        result.Head.Links.ShouldHaveSingleItem()["href"].ShouldBe("https://example.com/");
        result.Head.Scripts.ShouldHaveSingleItem()["src"].ShouldBe("/analytics.js");
    }

    [Fact]
    public void ServerRenderJsonContext_DeserialisesServerRenderResultWithoutHead()
    {
        const string json = """{"html":"<p>Plain</p>","head":null}""";

        var result = JsonSerializer.Deserialize(json, ServerRenderJsonContext.Default.ServerRenderResult);

        result.ShouldNotBeNull();
        result.Html.ShouldBe("<p>Plain</p>");
        result.Head.ShouldBeNull();
    }

    [Fact]
    public void ServerRenderJsonContext_SerialisesContextDictionariesWithPrimitiveAndCollectionValues()
    {
        var tags = new[] { "aot", "ssr" };
        var context = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["path"] = "/articles/1",
            ["authenticated"] = true,
            ["count"] = 42,
            ["ratio"] = 1.5,
            ["tags"] = tags,
            ["theme"] = null
        };
        IReadOnlyDictionary<string, object?> readOnlyContext = context;

        var dictJson = JsonSerializer.Serialize(
            context,
            (JsonTypeInfo)ServerRenderJsonContext.Default.DictionaryStringObject);
        var readOnlyJson = JsonSerializer.Serialize(
            readOnlyContext,
            (JsonTypeInfo)ServerRenderJsonContext.Default.IReadOnlyDictionaryStringObject);

        const string expected = """{"path":"/articles/1","authenticated":true,"count":42,"ratio":1.5,"tags":["aot","ssr"],"theme":null}""";
        dictJson.ShouldBe(expected);
        readOnlyJson.ShouldBe(expected);
    }

    [Fact]
    public void ServerRenderJsonContext_SerialisesImportMapAndMountPayloadsInCamelCase()
    {
        var imports = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["@jsxcore/client"] = "/_jsx/v1/runtime/client.js",
            ["preact"] = "/_jsx/v1/vendor/preact.js"
        };

        var importMapJson = JsonSerializer.Serialize(
            new ImportMapPayload(imports),
            ServerRenderJsonContext.Default.ImportMapPayload);
        importMapJson.ShouldBe(
            """{"imports":{"@jsxcore/client":"/_jsx/v1/runtime/client.js","preact":"/_jsx/v1/vendor/preact.js"}}""");

        var clientMountJson = JsonSerializer.Serialize(
            new MountViewConfig("jsxcore-root", "jsxcore-model", Hydrate: false),
            ServerRenderJsonContext.Default.MountViewConfig);
        clientMountJson.ShouldBe("""{"containerId":"jsxcore-root","modelId":"jsxcore-model","hydrate":false}""");

        var hydrateMountJson = JsonSerializer.Serialize(
            new MountViewConfig("app", "state", Hydrate: true),
            ServerRenderJsonContext.Default.MountViewConfig);
        hydrateMountJson.ShouldBe("""{"containerId":"app","modelId":"state","hydrate":true}""");
    }

    [Fact]
    public void ServerRenderJsonContext_SerialisesHotReloadPayloadsAndEscapedStrings()
    {
        var configJson = JsonSerializer.Serialize(
            new HotReloadConfig("/_jsx/hmr", "/_jsx/v1/views/Home/Index.js"),
            ServerRenderJsonContext.Default.HotReloadConfig);
        configJson.ShouldBe("""{"endpoint":"/_jsx/hmr","entry":"/_jsx/v1/views/Home/Index.js"}""");

        var nullEndpointJson = JsonSerializer.Serialize(
            new HotReloadConfig(null, "/_jsx/v1/views/Home/Index.js"),
            ServerRenderJsonContext.Default.HotReloadConfig);
        nullEndpointJson.ShouldBe("""{"endpoint":null,"entry":"/_jsx/v1/views/Home/Index.js"}""");

        var updateJson = JsonSerializer.Serialize(
            new HotReloadUpdatePayload("update", "abc123"),
            ServerRenderJsonContext.Default.HotReloadUpdatePayload);
        updateJson.ShouldBe("""{"type":"update","version":"abc123"}""");

        var errorJson = JsonSerializer.Serialize(
            new HotReloadErrorPayload("error", "TypeScript compilation failed", "TS2322: Type 'number' is not assignable"),
            ServerRenderJsonContext.Default.HotReloadErrorPayload);
        errorJson.ShouldBe("""{"type":"error","title":"TypeScript compilation failed","detail":"TS2322: Type \u0027number\u0027 is not assignable"}""");

        var stringJson = JsonSerializer.Serialize(
            "/_jsx/v1/views/Home/\"Index\".js",
            ServerRenderJsonContext.Default.String);
        stringJson.ShouldBe("""
            "/_jsx/v1/views/Home/\u0022Index\u0022.js"
            """);
    }

    [Fact]
    public void TypeShape_AndModelMembers_InspectPublicPropertiesFieldsAndMethods()
    {
        var methods = TypeShape.CallableMethods(typeof(SampleGlobal)).Select(m => m.Name).ToList();
        methods.ShouldBe(["Compute", "Format"]);

        var properties = TypeShape.ReadableProperties(typeof(SampleGlobal)).Select(p => p.Name).ToList();
        properties.ShouldBe(["Label"]);

        var withoutFields = new ModelMembers(new TypeDefinitionOptions { IncludeFields = false }, new JsonSerializerOptions());
        withoutFields.Described(typeof(SampleModel)).Select(m => m.Name).ShouldBe(["Title", "Subtitle"]);

        var withFields = new ModelMembers(new TypeDefinitionOptions { IncludeFields = true }, new JsonSerializerOptions());
        var members = withFields.Described(typeof(SampleModel)).ToList();
        members.Select(m => m.Name).ShouldBe(["Title", "Subtitle", "Count", "OptionalTag"]);

        withFields.TypeOf(members[0]).ShouldBe((typeof(string), false));
        withFields.TypeOf(members[1]).ShouldBe((typeof(string), true));
        withFields.TypeOf(members[2]).ShouldBe((typeof(int), false));
        withFields.TypeOf(members[3]).ShouldBe((typeof(int), true));
    }

    [Fact]
    public void TsConfigWriter_SerialisesUserCompilerOptionsWithoutReflection()
    {
        var tempDirectory = Path.Combine(Path.GetTempPath(), "jsxcore-tsconfig-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);

        try
        {
            using var elementDoc = JsonDocument.Parse("""{"custom":true}""");
            var options = new JsxCoreOptions();
            options.CompilerOptions["strict"] = false;
            options.CompilerOptions["maxNodeModuleJsDepth"] = 2;
            options.CompilerOptions["lib"] = new[] { "es2022", "dom" };
            options.CompilerOptions["paths"] = new Dictionary<string, string[]>
            {
                ["@components/*"] = ["./Components/*"]
            };
            options.CompilerOptions["plugins"] = new JsonArray(new JsonObject { ["name"] = "ts-plugin" });
            options.CompilerOptions["extra"] = elementDoc.RootElement.Clone();

            var layout = CompilationLayout.Create(options, tempDirectory);
            TsConfigWriter.WriteIfChanged(options, layout).ShouldBeTrue();

            var written = File.ReadAllText(layout.TsConfigPath);
            written.ShouldContain("\"@components/*\"");
            written.ShouldContain("\"dotnet:rendering\"");
            written.ShouldContain("\"strict\": false");
            written.ShouldContain("\"maxNodeModuleJsDepth\": 2");
            written.ShouldContain("\"ts-plugin\"");
            written.ShouldContain("\"custom\": true");
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LockFile_FormatJson_WritesIndentedJsonNodeWithoutReflection()
    {
        var root = new JsonObject
        {
            ["name"] = "sample-app",
            ["lockfileVersion"] = 3,
            ["requires"] = true,
            ["packages"] = new JsonObject
            {
                [""] = new JsonObject { ["name"] = "sample-app" }
            }
        };

        var formatted = LockFile.FormatJson(root);

        formatted.ShouldContain("\"lockfileVersion\": 3");
        formatted.ShouldContain("\"sample-app\"");
        JsonNode.Parse(formatted)!["requires"]!.GetValue<bool>().ShouldBeTrue();
    }

    private sealed class SampleGlobal
    {
        private readonly string _prefix = "v1";

        public string Label => _prefix;
        public string WriteOnly { set => _ = value + _prefix; }
        public string this[int index] => _prefix + index;
        public string Format(string input) => _prefix + input;
        public int Compute() => _prefix.Length;
        public T Echo<T>(T value) => _prefix.Length > 0 ? value : value;
    }

    private sealed class SampleModel
    {
        public string Title { get; init; } = string.Empty;
        public string? Subtitle { get; init; }

        [JsonIgnore]
        public string Hidden { get; init; } = string.Empty;

        public int Count = 0;
        public int? OptionalTag = null;
    }
}
