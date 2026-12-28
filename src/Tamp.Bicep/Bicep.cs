namespace Tamp.Bicep;

/// <summary>
/// Facade for the Bicep CLI plus ARM deployment via az. Most verbs
/// (<c>Build</c>, <c>Lint</c>, <c>Format</c>,
/// <c>Version</c>, <c>Raw</c>) take a <c>bicep</c>
/// <see cref="Tool"/>; <see cref="Deploy"/> verbs take an <c>az</c>
/// tool because ARM deployment goes through Azure CLI.
/// </summary>
/// <remarks>
/// <para>Resolve the tools like this. <c>[FromPath("az")]</c> works for az, too:</para>
/// <code>
/// [FromPath("bicep")] readonly Tool BicepTool = null!;
///
/// Tool AzTool => Bicep.Deploy.AzFromPath();
/// </code>
/// <para>
/// Do not use <c>[NuGetPackage("az", UseSystemPath = true)]</c>. On Windows it finds the bash script <c>az</c> that
/// the Azure CLI installs next to <c>az.cmd</c>, and Windows cannot start that.
/// </para>
/// </remarks>
public static class Bicep
{
    // ---- bicep CLI verbs (take a `bicep` Tool) ----

    /// <summary><c>bicep build</c> — compile .bicep to ARM JSON.</summary>
    public static CommandPlan Build(Tool bicep, Action<BicepBuildSettings> configure)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (configure is null) throw new ArgumentNullException(nameof(configure));
        var s = new BicepBuildSettings();
        configure(s);
        return s.ToCommandPlan(bicep);
    }

    /// <summary><c>bicep lint</c> — static analysis. <c>--diagnostics-format sarif</c> for CI integration.</summary>
    public static CommandPlan Lint(Tool bicep, Action<BicepLintSettings> configure)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (configure is null) throw new ArgumentNullException(nameof(configure));
        var s = new BicepLintSettings();
        configure(s);
        return s.ToCommandPlan(bicep);
    }

    /// <summary><c>bicep format</c> — formatter.</summary>
    public static CommandPlan Format(Tool bicep, Action<BicepFormatSettings> configure)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (configure is null) throw new ArgumentNullException(nameof(configure));
        var s = new BicepFormatSettings();
        configure(s);
        return s.ToCommandPlan(bicep);
    }

    /// <summary><c>bicep --version</c>.</summary>
    public static CommandPlan Version(Tool bicep, Action<BicepVersionSettings>? configure = null)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        var s = new BicepVersionSettings();
        configure?.Invoke(s);
        return s.ToCommandPlan(bicep);
    }

    /// <summary>Escape hatch for verbs we haven't typed: decompile, restore, generate-params, publish.</summary>
    public static CommandPlan Raw(Tool bicep, params string[] arguments)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (arguments is null || arguments.Length == 0)
            throw new ArgumentException("Raw requires at least one argument.", nameof(arguments));
        var s = new BicepRawSettings();
        s.AddArgs(arguments);
        return s.ToCommandPlan(bicep);
    }

    // ---- az deployment verbs (take an `az` Tool) ----

    /// <summary>Sub-facade for ARM deployment via <c>az deployment ...</c>. Takes an <c>az</c> tool, NOT a <c>bicep</c> tool.</summary>
    public static class Deploy
    {
        /// <summary>The <c>az</c> on <c>PATH</c>, in the form that this operating system can start.</summary>
        /// <remarks>
        /// On Windows that is <c>az.exe</c>, <c>az.cmd</c> or <c>az.bat</c>, in this order within a directory, and
        /// never the bash script <c>az</c> that is installed next to them. On Linux and macOS it is <c>az</c>.
        /// Entries of <c>PATH</c> that are not absolute are skipped.
        /// </remarks>
        /// <exception cref="InvalidOperationException">There is no such file on <c>PATH</c>.</exception>
        public static Tool AzFromPath() => AzLocator.FromPath();

        /// <summary><c>az deployment group create</c> — resource-group scoped deploy.</summary>
        public static CommandPlan Group(Tool az, Action<BicepDeployGroupSettings> configure)
        {
            if (az is null) throw new ArgumentNullException(nameof(az));
            if (configure is null) throw new ArgumentNullException(nameof(configure));
            var s = new BicepDeployGroupSettings();
            configure(s);
            return s.ToCommandPlan(az);
        }

        // ---- Object-init overloads (TAM-161 satellite fanout) ----
        // Tool-bound parallel to the configurer-only shape above; both produce
        // identical CommandPlans. Fluent stays canonical in docs; object-init
        // available for consumers who prefer the C# initializer shape.
        //
        //     Bicep.Deploy.Group(az, new() { ResourceGroup = "rg", TemplateFile = "main.bicep" });
        //
        // is equivalent to:
        //
        //     Bicep.Deploy.Group(az, s => s.SetResourceGroup("rg").SetTemplateFile("main.bicep"));

        public static CommandPlan Group(Tool az, BicepDeployGroupSettings settings)
        {
            if (az is null) throw new ArgumentNullException(nameof(az));
            if (settings is null) throw new ArgumentNullException(nameof(settings));
            return settings.ToCommandPlan(az);
        }
    }

    // ---- Object-init overloads (TAM-161 satellite fanout) ----
    // Tool-bound parallel to the configurer-only shapes above; both produce
    // identical CommandPlans. Fluent stays canonical in docs and `tamp init`
    // templates; object-init available for consumers who prefer the C#
    // initializer shape.
    //
    //     Bicep.Build(bicep, new() { File = "main.bicep", OutFile = "main.json" });
    //
    // is equivalent to:
    //
    //     Bicep.Build(bicep, s => s.SetFile("main.bicep").SetOutFile("main.json"));

    public static CommandPlan Build(Tool bicep, BicepBuildSettings settings)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        return settings.ToCommandPlan(bicep);
    }

    public static CommandPlan Lint(Tool bicep, BicepLintSettings settings)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        return settings.ToCommandPlan(bicep);
    }

    public static CommandPlan Format(Tool bicep, BicepFormatSettings settings)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        return settings.ToCommandPlan(bicep);
    }

    public static CommandPlan Version(Tool bicep, BicepVersionSettings settings)
    {
        if (bicep is null) throw new ArgumentNullException(nameof(bicep));
        if (settings is null) throw new ArgumentNullException(nameof(settings));
        return settings.ToCommandPlan(bicep);
    }
}
