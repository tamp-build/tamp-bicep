# Changelog

All notable changes to Tamp.Bicep are documented in this file.

The format follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/), and the project follows [Semantic Versioning 2.0.0](https://semver.org/).

Pre-1.0 versions may break public API freely between minor versions; the `0.x` line is intentionally a stabilization run.

## [Unreleased]

## [0.4.0] - 2026-12-28 - `az` starts on Windows

### Fixed

- **The documented way to resolve `az` now works on Windows** ([#20](https://github.com/tamp-build/tamp-bicep/issues/20)). The README and the XML docs said `[NuGetPackage("az", UseSystemPath = true)]`. On Windows that finds the bash script `az` which the Azure CLI installs next to `az.cmd`, so every `Bicep.Deploy.Group` call failed with "The specified executable is not a valid application for this OS platform" (error 193) before `az` started. Linux and macOS were not affected. The docs now show `Bicep.Deploy.AzFromPath()`.

  **After upgrading, change your build script**: the new version cannot repair the old line. Replace

  ```csharp
  [NuGetPackage("az", UseSystemPath = true)] readonly Tool AzTool = null!;
  ```

  with

  ```csharp
  Tool AzTool => Bicep.Deploy.AzFromPath();
  ```

  `[FromPath("az")] readonly Tool AzTool = null!;` also works, and does so without an upgrade.

### Added

- **`Bicep.Deploy.AzFromPath()`** returns the `az` on `PATH` that the operating system can start: `az.exe`, `az.cmd` or `az.bat` on Windows, `az` on Linux and macOS. It throws an `InvalidOperationException` when there is none.

### Changed

- The docs resolve `bicep` with `[FromPath("bicep")]`. The old `[NuGetPackage("bicep", UseSystemPath = true)]` still works for the standalone Bicep CLI, which is a `bicep.exe` on Windows.

## [0.3.0] - 2026-12-25 - `Bicep.Format` line endings work again

### Fixed

- **`Bicep.Format` with a line-ending setting no longer fails** ([#19](https://github.com/tamp-build/tamp-bicep/issues/19)). `SetNewline("LF")` produced `bicep format --newline LF`. Bicep 0.40 and later have no `--newline`; the option is `--newline-kind`. The command exited 1 with "Unrecognized command or argument" on every Bicep version this package supports, and nothing was formatted. The wrapper now emits `--newline-kind`.

### Changed

- **`SetNewlineKind` and `NewlineKind` replace `SetNewline` and `Newline`** on `BicepFormatSettings`, to match the CLI. The old names are marked `[Obsolete]` and do the same as the new ones, so existing code works again without a change.

  **If your build treats warnings as errors**, rename the call: `SetNewline("LF")` becomes `SetNewlineKind("LF")`.

- **`Tamp.*` pinned to 1.21.2**, which moves YamlDotNet off a version with a high-severity advisory ([tamp#189](https://github.com/tamp-build/tamp/issues/189)).

## [0.2.0] - 2026-11-20 - .NET 11 in, .NET 8 and .NET 9 out

### Changed

- **Multi-targets `net10.0;net11.0`** instead of `net8.0;net9.0;net10.0` ([ADR 0015](https://github.com/tamp-build/tamp/blob/main/docs/adr/0015-target-framework-strategy.md)). .NET 11 shipped 2026-11-10 and .NET 8 and .NET 9 reached end of support the same day; the rule is to add a TFM the day a release ships and drop one the day Microsoft ends its support. `global.json` pins SDK 11.0.100.

  **If you target `net8.0` or `net9.0`, stay on the previous version** — this one carries no assets your project can resolve.

- **`Tamp.*` pinned to 1.21.0**, which carries a SARIF fix worth knowing about if this project's output is read as evidence: before 1.21.0, a SARIF result whose scanner omitted `level` was read as `none` — the least severe value — instead of the declared `warning`, on every runtime before net11 ([tamp#166](https://github.com/tamp-build/tamp/issues/166)).

- **Publishing moved to nuget.org trusted publishing (OIDC).** The `tamp_nuget_api_key` org secret expired 2026-11-01 along with every other pre-2026-08-17 nuget.org key. The publish job now mints a short-lived key from its own OIDC token, so there is no long-lived credential to rotate or leak.

## [0.1.2] — 2026-09-27

- Package now ships XML documentation files (`.xml`) alongside the assembly, so consumers get IntelliSense and API docs. (Mirrors [tamp-build/tamp#3](https://github.com/tamp-build/tamp/pull/50).)

## [0.1.1] — 2026-05-11

### Added

- Object-init overloads on every Bicep wrapper (TAM-161 satellite fanout).

[0.1.1]: https://github.com/tamp-build/tamp-bicep/releases/tag/v0.1.1
