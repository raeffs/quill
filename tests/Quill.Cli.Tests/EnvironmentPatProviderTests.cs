using Quill.Core;
using Shouldly;

namespace Quill.Cli.Tests;

[Collection(nameof(ProcessStateCollection))]
public sealed class EnvironmentPatProviderTests : IDisposable
{
    private const string Variable = "QUILL_PAT";

    private readonly string? _original = Environment.GetEnvironmentVariable(Variable);

    public void Dispose() => Environment.SetEnvironmentVariable(Variable, _original);

    [Fact]
    public void GetPat_VariableNotSet_ThrowsUsage()
    {
        Environment.SetEnvironmentVariable(Variable, null);

        Should.Throw<UsageException>(() => new EnvironmentPatProvider().GetPat())
            .Message.ShouldBe("QUILL_PAT environment variable is not set.");
    }

    [Fact]
    public void GetPat_VariableSet_ReturnsIt()
    {
        Environment.SetEnvironmentVariable(Variable, "made-up-token");

        new EnvironmentPatProvider().GetPat().ShouldBe("made-up-token");
    }
}
