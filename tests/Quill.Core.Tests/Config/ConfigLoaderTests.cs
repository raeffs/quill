using System.Text.Json;
using Quill.Core.Config;
using Shouldly;

namespace Quill.Core.Tests.Config;

public class ConfigLoaderTests
{
    [Fact]
    public void Load_ValidJson_ReturnsConfig()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active", "New"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var config = ConfigLoader.Load(tempDir);

            config.ServerUrl.ShouldBe("https://myserver.com/tfs");
            config.Collection.ShouldBe("DefaultCollection");
            config.Project.ShouldBe("MyProject");
            config.AllowedStates.ShouldBe(["Active", "New"], ignoreOrder: true);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_MissingFile_ThrowsUsageException()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var fallbackDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            Directory.CreateDirectory(fallbackDir);

            var act = () => ConfigLoader.Load(tempDir, fallbackDir);

            Should.Throw<UsageException>(act)
                .Message.ShouldContain(".quill.json");
        }
        finally
        {
            Directory.Delete(tempDir, true);
            Directory.Delete(fallbackDir, true);
        }
    }

    [Fact]
    public void Load_MissingFileInDirectory_FallsBackToFallbackDirectory()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active", "New"],
          "allowedParentStates": ["New"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var fallbackDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            Directory.CreateDirectory(fallbackDir);
            File.WriteAllText(Path.Combine(fallbackDir, ".quill.json"), json);

            var config = ConfigLoader.Load(tempDir, fallbackDir);

            config.ServerUrl.ShouldBe("https://myserver.com/tfs");
            config.Collection.ShouldBe("DefaultCollection");
            config.Project.ShouldBe("MyProject");
        }
        finally
        {
            Directory.Delete(tempDir, true);
            Directory.Delete(fallbackDir, true);
        }
    }

    [Fact]
    public void Load_FileInBothDirectories_PrefersWorkingDirectory()
    {
        var workingDirJson = """
        {
          "serverUrl": "https://working.com/tfs",
          "collection": "WorkingCollection",
          "project": "WorkingProject",
          "allowedStates": ["Active"],
          "allowedParentStates": ["Approved"]
        }
        """;

        var fallbackJson = """
        {
          "serverUrl": "https://fallback.com/tfs",
          "collection": "FallbackCollection",
          "project": "FallbackProject",
          "allowedStates": ["New"],
          "allowedParentStates": ["New"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var fallbackDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            Directory.CreateDirectory(fallbackDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), workingDirJson);
            File.WriteAllText(Path.Combine(fallbackDir, ".quill.json"), fallbackJson);

            var config = ConfigLoader.Load(tempDir, fallbackDir);

            config.ServerUrl.ShouldBe("https://working.com/tfs");
            config.Collection.ShouldBe("WorkingCollection");
        }
        finally
        {
            Directory.Delete(tempDir, true);
            Directory.Delete(fallbackDir, true);
        }
    }

    [Fact]
    public void Load_HttpUrl_ThrowsUsageException()
    {
        var json = """
        {
          "serverUrl": "http://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active"],
          "allowedParentStates": ["New"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var act = () => ConfigLoader.Load(tempDir);

            Should.Throw<UsageException>(act)
                .Message.ShouldContain("HTTPS");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_UnparsableUrl_ThrowsUsageException()
    {
        var json = """
        {
          "serverUrl": "https://exa mple/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var act = () => ConfigLoader.Load(tempDir);

            Should.Throw<UsageException>(act)
                .Message.ShouldBe("serverUrl is not a valid URL: https://exa mple/tfs");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_WithoutAllowedParentStates_Loads()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var config = ConfigLoader.Load(tempDir);

            config.AllowedStates.ShouldBe(["Active"]);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_WithLeftoverAllowedParentStates_Loads()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active"],
          "allowedParentStates": ["New"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var config = ConfigLoader.Load(tempDir);

            config.Project.ShouldBe("MyProject");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_MissingRequiredField_ThrowsUsageException()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs"
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var act = () => ConfigLoader.Load(tempDir);

            Should.Throw<UsageException>(act);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_MalformedJson_ThrowsUsageException()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), "{ \"serverUrl\": ");

            var act = () => ConfigLoader.Load(tempDir);

            var ex = Should.Throw<UsageException>(act);
            ex.Message.ShouldBe($"Failed to parse {Path.Combine(tempDir, ".quill.json")}: the JSON is not valid at line 1, column 16 ($.serverUrl).");
            ex.InnerException.ShouldBeOfType<JsonException>();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_WrongValueType_ThrowsUsageException()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": "Active"
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            var act = () => ConfigLoader.Load(tempDir);

            var ex = Should.Throw<UsageException>(act);
            ex.Message.ShouldStartWith($"Failed to parse {Path.Combine(tempDir, ".quill.json")}: the JSON is not valid at line ");
            ex.Message.ShouldEndWith("($.allowedStates).");
            ex.Message.ShouldNotContain("System.");
            ex.InnerException.ShouldBeOfType<JsonException>();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_FileHoldsNull_ThrowsUsageExceptionThatNamesThePath()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            var path = Path.Combine(tempDir, ".quill.json");
            File.WriteAllText(path, "null");

            Should.Throw<UsageException>(() => ConfigLoader.Load(tempDir))
                .Message.ShouldBe($"Failed to parse {path}: the JSON is not valid.");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Theory]
    [InlineData("https://ado.contoso.example/my tfs")]
    [InlineData("https://ado.contoso.example/tfs/{team}")]
    public void Load_UrlWithSpaceOrBracesInThePath_Loads(string serverUrl)
    {
        var json = $$"""
        {
          "serverUrl": "{{serverUrl}}",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            File.WriteAllText(Path.Combine(tempDir, ".quill.json"), json);

            ConfigLoader.Load(tempDir).ServerUrl.ShouldBe(serverUrl);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void Load_FileCannotBeRead_NamesThePath()
    {
        var json = """
        {
          "serverUrl": "https://myserver.com/tfs",
          "collection": "DefaultCollection",
          "project": "MyProject",
          "allowedStates": ["Active"]
        }
        """;

        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            Directory.CreateDirectory(tempDir);
            var path = Path.Combine(tempDir, ".quill.json");
            File.WriteAllText(path, json);

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Should.Throw<UsageException>(() => ConfigLoader.Load(tempDir))
                    .Message.ShouldStartWith($"Cannot read {path}: ");
            }
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}
