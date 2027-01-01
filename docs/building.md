# Building, staging, and package verification

A source build needs the .NET 10 and 11 SDKs, a Rust toolchain, CMake, and a C/C++ toolchain. The native build downloads its pinned upstream sources. On Linux, install the OpenGL development headers and the platform development libraries used by SDL3. See the [application requirements](getting-started.md#application-requirements) for .NET and native runtime dependencies on deployment targets.

The core build verifies each patched RmlUi 6.3 source and compiles a guarded copy from its build directory on every platform. The guards cover non-finite RCSS and built-in transform values, RCSS source line counts and color channels, integer scissor conversion, FreeType text width accumulation, cyclic template links, and event targets destroyed during dispatch. The source and generated output must match their pinned checksums. Reconfiguring with the same inputs preserves the generated sources and their timestamps.

The debugger build keeps all five native debugger element instancers alive for deferred document destruction and restores prior factory registrations at shutdown. Switching or clearing a target detaches its hook immediately. Shutdown unloads the hook before updating the host and leaves a separate target's next update to the caller. Closing the info window externally detaches its inspection listeners before destruction. Closing the log beacon leaves logging and the log window controls available. If the log window itself is destroyed externally, the debugger restores the application system interface before unloading its remaining documents.

From the repository root, `dotnet run tools/verify.cs` runs the Rust and managed tests, stages the current machine's native release binaries into a fresh per-run `artifacts/verify/<id>/runtimes` directory, packs using `RmlUiPrebuilt=true`, inspects the package layouts, and runs clean consumers for .NET 10 and 11. The consumer uses a new temporary directory and a fresh NuGet package cache. Empty local `Directory.Build.props` and `Directory.Build.targets` files isolate the consumer from parent MSBuild settings even when the temporary directory is inside the checkout. It tests core alone and a second configuration with SVG, Lottie, Lua, and the renderer packages. The second configuration checks the managed renderer contracts and renders a document through packaged SkiaSharp into a bitmap. The separate renderer test suites provide device-specific evidence. RmlUiSharp packages come only from the newly generated local feed. NuGet.org provides existing third-party dependencies and framework packs. The temporary directory is printed for inspection. Verification uses only the newly staged host RID so an older binary in `artifacts/runtimes` cannot be accidentally packaged. The explicit `stage`, `pack`, and `smoke` commands still support deliberate multi-RID aggregation.

Run `cmake --build <native-cmake-build-dir> --config Release --target sharp_texture_source_lifetime` to verify that a retained spritesheet reloads its texture when a render manager's address is reused. The fixture links to the staged Core engine and runs without a window or graphics device.

On Linux x64, run `bash tools/verify-upstream-native-tests.sh <native-cmake-build-dir> artifacts/runtimes/linux-x64/native artifacts/upstream-native-tests` after staging. The runner checks the staged Core, Debugger and SDL3 libraries against the Cargo build before running the upstream unit suite. It records separate JUnit reports for the cases linked to the staged engine and the two internal data cases. The internal data-model case compiles the producing build's guarded source in the test executable.

The default Cargo output directory is `native/rmlui-rs/target`. To override it, set `CARGO_TARGET_DIR` to an absolute path or a path relative to the repository root. Run the standalone Cargo and verification commands below from the repository root so they use the same path as MSBuild.

Use these commands to run individual steps.

```sh
cargo test --release --locked --manifest-path native/rmlui-rs/Cargo.toml
dotnet run --file tools/inventory.cs
dotnet run --file tools/inventory.cs -- --self-test
dotnet build RmlUiSharp.slnx -c Release
dotnet test --solution RmlUiSharp.slnx -c Release --no-build
dotnet run tools/verify.cs -- stage
dotnet run tools/verify.cs -- exports
dotnet pack RmlUiSharp.slnx -c Release --no-build -p:RmlUiPrebuilt=true -o artifacts/packages
dotnet run tools/verify.cs -- smoke artifacts/packages
dotnet run tools/verify.cs -- smoke-lua artifacts/packages
dotnet run tools/verify.cs -- aot-smoke artifacts/packages
```

`stage` copies the host RID's release libraries into `artifacts/runtimes/<rid>/native/`. Build the full set first, including all interpreter variants, OpenGL, SDL GPU, SDL3 and, on Windows, Direct3D 11. For a multi-platform package, build and test each target on its own architecture, then collect each RID directory under `artifacts/runtimes` before packing. Use the same revision and build configuration throughout. A mismatch can fail the callback ABI check. Keep unrelated staged builds out of this directory.

`exports` checks the .NET 10 and 11 Release assemblies against the host libraries under `artifacts/runtimes/<rid>/native/`. It reads the assemblies' P/Invoke metadata, including generated interop methods and each Lua variant. All five CI runners run this check after staging. For local checks, use `dumpbin.exe` from the Visual Studio x64 tools on Windows, `readelf` on Linux, or `xcrun dyld_info` on macOS. Run `dotnet run tools/verify.cs -- exports --self-test` to check the symbol parsers without native binaries.

`smoke` requires all 16 packages. When pointed at a verification run's `packages` folder, it validates its sibling `runtimes` staging folder; otherwise it uses the standard `artifacts/runtimes` directory. It checks for a README, managed assemblies and XML documentation for both frameworks, the core binding generator in the analyzer directory, and the expected native modules for every staged RID. An unexpected native asset also fails verification, so optional extensions cannot silently end up in the core package.

The repository workflow tests Windows x64, Linux x64 and arm64, and macOS x64 and arm64, then combines their native artifacts and packs on Windows. Each runner packs its own binaries and runs isolated .NET 10 and 11 consumers. Linux uses Xvfb and Mesa for graphics checks. Tests requiring a specific OS or graphics device can report a skip. The final job checks the combined packages again on Windows. Download the `packages` artifact from a successful [Verify and package run](https://github.com/ShadowNineX/RmlUiSharp/actions/workflows/verify.yml), extract it, and use that folder as a local NuGet feed. The workflow never publishes to NuGet.org.

The optional `aot-smoke` command runs two self-contained Native AOT consumers for the current host RID on .NET 10 and .NET 11. The core consumer exercises generated and handwritten data schemas, callbacks, and native assets. The Lua consumer also exercises a typed managed object exported to the interpreter. Both consume restored packages without project references. The command requires the platform's Native AOT compiler and linker. On Windows, use an x64 Visual Studio developer shell with the Windows SDK libraries visible if automatic toolchain discovery fails.

`smoke-lua` restores a clean consumer on .NET 10 and .NET 11 for each of the six Lua packages. Each checks that the packaged native interpreter loads and reports the expected version, then exercises Lua calls and native data bindings. The combined-package CI job runs this check on Windows x64 alongside the JIT and Native AOT consumers.

To build the packages in a fresh checkout with only the staged native assets, run `dotnet pack RmlUiSharp.slnx -c Release -p:RmlUiPrebuilt=true -o artifacts/packages`. This builds the libraries and their generator. A full solution build also builds the MonoGame demo, which needs the sample font from the pinned upstream source tree.

## Install preview packages

Current CI artifacts have a unique prerelease version based on the workflow run ID and attempt. Some earlier artifacts reused `0.1.0` across different native ABIs. When using one of those artifacts, set a separate `NUGET_PACKAGES` folder for that snapshot and keep it set when restoring, building, or running your application. NuGet checks its package cache before consulting package sources. [NuGet package installation directories](https://learn.microsoft.com/en-us/nuget/concepts/package-installation-directories)

Replace `run-123456-attempt-1` with your workflow run ID and attempt number or another identifier unique to the extracted artifact.

```powershell
$env:NUGET_PACKAGES = Join-Path $HOME '.nuget/rmlui/run-123456-attempt-1'
```

```bash
export NUGET_PACKAGES="$HOME/.nuget/rmlui/run-123456-attempt-1"
```

Restore the core and every RmlUiSharp extension from the same extracted artifact. Switch the feed path, version and cache together when moving to another snapshot. Reference exactly one [Lua interpreter](lua.md#choose-one-interpreter) if you use scripting.

Put a `NuGet.Config` like this beside your application project. Replace the feed path with the folder that contains the extracted `.nupkg` files. Keep any other sources your application needs if it already has a NuGet configuration.

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="rmlui-preview" value="/path/to/artifacts/packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="rmlui-preview">
      <package pattern="RmlUiSharp*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

With a single snapshot in your local feed, use `dotnet package add RmlUiSharp --version 0.1.0-preview.123456.1` from the application directory, replacing the example with the version in the artifact. NuGet.org remains available for third-party dependencies such as SkiaSharp.

If your application shares a feed containing multiple snapshots, use exact ranges for the core package and each renderer or extension. NuGet treats the version without brackets as a minimum, including the core dependency declared by extensions. Use the same exact range in central package management if your project stores versions in `Directory.Packages.props`.

```xml
<ItemGroup>
  <PackageReference Include="RmlUiSharp" Version="[0.1.0-preview.123456.1]" />
  <PackageReference Include="RmlUiSharp.SkiaSharp" Version="[0.1.0-preview.123456.1]" />
</ItemGroup>
```

## Pack a versioned local preview

After staging the native assets, pack with the same version property across the solution. Give each distinct build a unique prerelease version and output directory. Replace the example run and attempt numbers with identifiers for your build.

```sh
dotnet pack RmlUiSharp.slnx -c Release -p:RmlUiPrebuilt=true -p:Version=0.1.0-preview.123456.1 -o artifacts/packages/preview-123456-1
```

Set your application's local feed to the resulting folder and reference `0.1.0-preview.123456.1` explicitly. Keep the packages from each build together. For a multi-platform feed, stage every intended target from the same source revision before packing.

Run `dotnet run tools/verify.cs -- smoke artifacts/packages/preview-123456-1` to verify the local feed. The verification commands read the version from the core package filename and require one core version per folder.

## Quality gate

[Verify and package](../.github/workflows/verify.yml) runs [Sonda 0.4.1](https://github.com/lvaoliveira/sonda/releases/tag/v0.4.1) on an Ubuntu runner with read-only repository access. The workflow verifies the binary's SHA-256 digest and uses the default change gate. The pull request base supplies the configuration. Reports stay in the workflow artifacts. No Sonda account or external server is required.

Windows x64 and Linux x64 also run the .NET 11 xUnit suites under Coverlet Console 10.1.0. The [coverage script](../tools/coverage.ps1) merges suite results as LCOV and normalizes source paths for the Sonda worker. The `coverage-*` artifacts contain the reports. Download `sonda-reports` for JSON and SARIF, including findings outside the changed lines. Review parser warnings in the JSON file. The coverage numbers describe instrumented managed code only. Rust tests and GPU readback checks are separate. No advisory database is imported.

For a local check after a Release build, use `pwsh -File tools/coverage.ps1` with that Coverlet version on PATH, followed by `sonda scan . --coverage artifacts/coverage/coverage.info --no-baseline`. On headless Linux start the tests under Xvfb as in the workflow. Neither tool is a library dependency.
