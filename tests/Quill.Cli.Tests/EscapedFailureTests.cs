using System.CommandLine;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Quill.Core;
using Quill.Tests.Shared.Fakes;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class EscapedFailureTests : IDisposable
{
#pragma warning disable CA2213 // The process owns the original writers; this class only puts them back
    private readonly TextWriter _originalOut = Console.Out;
    private readonly TextWriter _originalError = Console.Error;
#pragma warning restore CA2213
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public EscapedFailureTests()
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

    [Fact]
    public async Task InvokeAsync_ExceptionEscapesTheFrame_PrintsTheDefectRowAndExits4()
    {
        var exitCode = await CliHost.InvokeRootAsync(Root(), ["boom"], TestContext.Current.CancellationToken);

        exitCode.ShouldBe(4);
        using var row = JsonDocument.Parse(_output.ToString().TrimEnd('\r', '\n'));
        row.RootElement.GetProperty("code").GetInt32().ShouldBe(4);
        var error = row.RootElement.GetProperty("error").GetString()!;
        error.ShouldContain("InvalidOperationException: kaput");
        error.ShouldContain(CommandHelpers.DefectAdvice);
        _error.ToString().ShouldContain("kaput");
    }

    [Fact]
    public async Task InvokeAsync_CancellationEscapesTheFrame_Exits130AndPrintsNoRow()
    {
        var exitCode = await CliHost.InvokeRootAsync(Root(), ["stop"], TestContext.Current.CancellationToken);

        exitCode.ShouldBe(130);
        _output.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_CallerCancelsARealCommand_Exits130AndPrintsNoRow()
    {
        using var source = new CancellationTokenSource();
        var fake = new ScriptedBuildClient
        {
            ListTestRuns = _ =>
            {
                source.Cancel();
                throw new OperationCanceledException(source.Token);
            },
        };
        await using var services = new ServiceCollection().AddSingleton<IAzureDevOpsBuildClient>(fake).BuildServiceProvider();

        var exitCode = await CliHost.InvokeRootAsync(CliHost.BuildRootCommand(services), ["pipeline", "tests", "4201"], source.Token);

        exitCode.ShouldBe(130);
        _output.ToString().ShouldBeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_ParseError_StillExits3()
    {
        var exitCode = await CliHost.InvokeRootAsync(Root(), ["nope"], TestContext.Current.CancellationToken);

        exitCode.ShouldBe(3);
    }

    private static RootCommand Root()
    {
        var boom = new Command("boom");
        boom.SetAction((_, _) => throw new InvalidOperationException("kaput"));

        var stop = new Command("stop");
        stop.SetAction((_, _) => throw new OperationCanceledException());

        return new RootCommand { boom, stop };
    }
}
