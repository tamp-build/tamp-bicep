using System.IO;
using System.Reflection;
using Tamp;
using Xunit;
using Xunit.Abstractions;

namespace Tamp.Bicep.IntegrationTests;

/// <summary>
/// Exercises the wrapper against real <c>bicep</c> + <c>az</c>
/// binaries. Sticks to local operations (compile + lint + --help
/// shapes). Real ARM deployment lives in consumer pipelines.
/// </summary>
public sealed class BicepIntegrationTests : IDisposable
{
    private readonly ITestOutputHelper _output;
    private readonly AbsolutePath _workdir;

    public BicepIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
        _workdir = AbsolutePath.Create(Path.Combine(Path.GetTempPath(), $"tamp-bicep-it-{Guid.NewGuid():N}"));
        Directory.CreateDirectory(_workdir.Value);

        // Trivial Bicep template that exercises params + outputs.
        File.WriteAllText(Path.Combine(_workdir.Value, "trivial.bicep"), """
            param location string = resourceGroup().location
            param env string = 'test'

            output loc string = location
            output environment string = env
            """);
    }

    private CaptureResult Run(CommandPlan plan)
    {
        _output.WriteLine($"$ {plan.Executable} {string.Join(' ', plan.Arguments)}");
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var result = ProcessRunner.Capture(plan);
        foreach (var line in result.Lines)
            _output.WriteLine($"  [{line.Type}] {line.Text}");
        _output.WriteLine($"  → exit {result.ExitCode} after {elapsed.Elapsed}");
        return result;
    }

    [FromPath("az")] private readonly Tool _injectedAz = null!;

    /// <summary>
    /// #20: both ways the README shows give an az that starts. On Windows, starting the bash script that is installed
    /// next to <c>az.cmd</c> fails with error 193. The other tests here also resolve their tools as the README does.
    /// </summary>
    [Theory]
    [InlineData("Bicep.Deploy.AzFromPath()")]
    [InlineData("[FromPath(\"az\")]")]
    public void The_Documented_Resolution_Starts_Az(string way)
    {
        Tool tool;
        if (way == "Bicep.Deploy.AzFromPath()") tool = Bicep.Deploy.AzFromPath();
        else
        {
            var field = GetType().GetField(nameof(_injectedAz), BindingFlags.Instance | BindingFlags.NonPublic)!;
            tool = (Tool)field.GetCustomAttribute<FromPathAttribute>()!.GetValue(field, field.FieldType)!;
        }

        var result = Run(tool.Plan("--version"));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("azure-cli", result.StdoutText);
    }

    [Fact]
    public void Version_Reports_Bicep_Version()
    {
        var bicep = Tool.FromPath("bicep");
        var plan = Bicep.Version(bicep);
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        Assert.Matches(@"\d+\.\d+\.\d+", result.StdoutText + result.StderrText);
    }

    [Fact]
    public void Build_Produces_ARM_Json()
    {
        var bicep = Tool.FromPath("bicep");
        var outPath = Path.Combine(_workdir.Value, "trivial.json");
        var plan = Bicep.Build(bicep, s => s
            .SetFile(Path.Combine(_workdir.Value, "trivial.bicep"))
            .SetOutFile(outPath));
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        Assert.True(File.Exists(outPath), $"Expected ARM output at {outPath}");
        var arm = File.ReadAllText(outPath);
        Assert.Contains("\"$schema\"", arm);
        Assert.Contains("\"outputs\"", arm);
        Assert.Contains("\"loc\"", arm);
        Assert.Contains("\"environment\"", arm);
    }

    [Fact]
    public void Build_Stdout_Returns_ARM_To_StdOut()
    {
        var bicep = Tool.FromPath("bicep");
        var plan = Bicep.Build(bicep, s => s
            .SetFile(Path.Combine(_workdir.Value, "trivial.bicep"))
            .SetStdout());
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("\"$schema\"", result.StdoutText);
        // Validate the JSON parses.
        using var doc = System.Text.Json.JsonDocument.Parse(result.StdoutText);
        Assert.True(doc.RootElement.TryGetProperty("outputs", out _));
    }

    [Fact]
    public void Build_Diagnostics_Sarif_Format()
    {
        // Write a file with an obvious lint issue — unused param.
        var dir = Path.Combine(_workdir.Value, "sarif-test");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "unused.bicep"),
            "param unused string = 'value'\noutput x string = 'hello'\n");

        var bicep = Tool.FromPath("bicep");
        var plan = Bicep.Build(bicep, s => s
            .SetFile(Path.Combine(dir, "unused.bicep"))
            .SetStdout()
            .SetDiagnosticsFormat("sarif"));
        var result = Run(plan);
        // bicep build with lint issues exits 0 (warnings) — exit > 0 only on errors.
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public void Lint_On_Clean_File_Exits_Zero()
    {
        var bicep = Tool.FromPath("bicep");
        var plan = Bicep.Lint(bicep, s => s.SetFile(Path.Combine(_workdir.Value, "trivial.bicep")));
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public void Format_Stdout_Returns_Reformatted_Source()
    {
        var bicep = Tool.FromPath("bicep");
        var plan = Bicep.Format(bicep, s => s
            .SetFile(Path.Combine(_workdir.Value, "trivial.bicep"))
            .SetStdout());
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("param location", result.StdoutText);
    }

    /// <summary>
    /// #19: the real CLI takes the option, and writes the line endings that were asked for. The file is read as
    /// bytes, because captured output comes as lines, without their endings.
    /// </summary>
    [Theory]
    [InlineData("LF", "a\r\nb\r\n", "\n")]
    [InlineData("CRLF", "a\nb\n", "\r\n")]
    public void Format_NewlineKind_Writes_The_Line_Endings_Asked_For(string kind, string endingsOfTheSource, string expected)
    {
        var bicep = Tool.FromPath("bicep");
        var source = Path.Combine(_workdir.Value, $"endings-{kind}.bicep");
        var formatted = Path.Combine(_workdir.Value, $"endings-{kind}.formatted.bicep");
        File.WriteAllText(source, endingsOfTheSource.Replace("a", "param location string = 'here'").Replace("b", "output loc string = location"));

        var result = Run(Bicep.Format(bicep, s => s.SetFile(source).SetOutFile(formatted).SetNewlineKind(kind)));

        Assert.Equal(0, result.ExitCode);
        var text = File.ReadAllText(formatted);
        Assert.Contains("param location", text);
        var lineFeeds = text.Count(c => c == '\n');
        Assert.True(lineFeeds >= 1, "The formatted file has no line ending at all.");
        // Every line ends as asked: no CR for LF, and one CR before each LF for CRLF.
        Assert.Equal(expected == "\n" ? 0 : lineFeeds, text.Count(c => c == '\r'));
        Assert.Equal(lineFeeds, text.Split(expected).Length - 1);
    }

    [Fact]
    public void Deploy_Group_Help_Surfaces_Expected_Flags()
    {
        // `az deployment group create --help` confirms our typed surface
        // matches the CLI's flag names. Real deploy needs a sub + auth.
        var az = Bicep.Deploy.AzFromPath();
        // Driving az --help via Bicep.Raw would be ugly (wrong tool); use Raw escape on Bicep
        // facade just to construct the plan with the correct tool path.
        var plan = new CommandPlan
        {
            Executable = az.Executable.Value,
            Arguments = new[] { "deployment", "group", "create", "--help" },
        };
        var result = Run(plan);
        Assert.Equal(0, result.ExitCode);
        var combined = result.StdoutText + result.StderrText;
        foreach (var flag in new[] { "--resource-group", "--template-file", "--parameters", "--mode", "--what-if", "--no-prompt" })
        {
            Assert.Contains(flag, combined);
        }
    }

    public void Dispose()
    {
        try { Directory.Delete(_workdir.Value, recursive: true); } catch { }
    }
}
