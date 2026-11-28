using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quill.AzureDevOps;
using Quill.Core;
using Quill.Core.Models;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class LogStreamTests : IDisposable
{
#pragma warning disable CA2213 // The process owns the original writers; this class only puts them back
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
#pragma warning restore CA2213
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public LogStreamTests()
    {
        Console.SetOut(_output);
        Console.SetError(_error);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        Console.SetError(_originalError);
        Environment.ExitCode = 0;
        _output.Dispose();
        _error.Dispose();
    }

    [Theory]
    [InlineData(LogLevel.Warning)]
    [InlineData(LogLevel.Error)]
    [InlineData(LogLevel.Critical)]
    public async Task Logger_EachLevel_WritesToStderrOnly(LogLevel level)
    {
        using var handler = new LinkHandler();
        var provider = BuildProvider(handler);

        provider.GetRequiredService<ILogger<LogStreamTests>>().Log(level, "marker-text");
        await provider.DisposeAsync();

        _output.ToString().ShouldBeEmpty();
        _error.ToString().ShouldContain("marker-text");
    }

    [Fact]
    public async Task WiView_LinkLookupFails_StdoutHoldsOnlyTheRow()
    {
        using var handler = new LinkHandler();
        var provider = BuildProvider(handler);

        var exitCode = await CliHost.InvokeAsync(["wi", "view", "1"], provider);
        await provider.DisposeAsync();

        exitCode.ShouldBe(0);
        _error.ToString().ShouldContain("Could not look up work item 2 for a link");
        _output.ToString().ShouldStartWith("{");
        using var row = JsonDocument.Parse(_output.ToString());
        row.RootElement.GetProperty("id").GetInt32().ShouldBe(1);
    }

    private static ServiceProvider BuildProvider(HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddQuillServices();
        services.AddSingleton<IPersonStore>(new InMemoryPersonStore());
        services.AddSingleton<IQuillConfigProvider>(new StubConfigProvider());
        services.AddSingleton<IPatProvider>(new StubPatProvider());
        services.AddHttpClient(nameof(AzureDevOpsServer)).ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    private sealed class StubConfigProvider : IQuillConfigProvider
    {
        public QuillConfig Load() => new()
        {
            ServerUrl = "https://devops.example.com",
            Collection = "COL",
            Project = "PROJ",
            AllowedStates = ["Done"],
        };
    }

    private sealed class StubPatProvider : IPatProvider
    {
        public string GetPat() => "test-pat";
    }

    private sealed class LinkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/_apis/wit/workitems/1", StringComparison.Ordinal))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"id":1,"rev":1,"fields":{"System.Title":"Fix the login","System.WorkItemType":"Task","System.State":"New","System.Description":"<a href=\"https://devops.example.com/COL/PROJ/_workitems/edit/2\">the parent</a>"}}"""),
                });
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
