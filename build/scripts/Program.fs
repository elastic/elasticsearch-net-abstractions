// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

module Program

open System
open System.IO
open Nullean.Runna.Fs
open Proc.Fs

type Target =
    /// Clean known output locations
    | Clean
    /// Run build
    | Build
    /// Run build, then the unit tests
    | Test
    /// Run build, then the integration tests: they start an Elasticsearch, so they need network access and disk space
    | Integration
    /// Build Release and write the public API to api/, run it after an intended API change
    | Api
    /// Build Release and fail when api/ does not match the public API
    | VerifyApi
    /// Run build, tests, and create and validate the packages shy of publishing them
    | Release
    /// Run the full release
    | Publish
    /// Undocumented, dependent target
    | PristineCheck
    /// Undocumented, dependent target
    | GeneratePackages
    /// Undocumented, dependent target
    | ValidatePackages


let private testProjects =
    [ "tests/Elastic.Stack.ArtifactsApi.Tests" ]

// the TUnit and xUnit v3 examples are integration tests: they run on Microsoft.Testing.Platform. The xUnit v2 examples run on VSTest,
// which `dotnet test` does not mix with it, so they are only built.
let private integrationProjects =
    [ "examples/Elastic.TUnit.ExampleMinimal"
      "examples/Elastic.XunitV3.ExampleMinimal" ]

let private apiProjects =
    [ "src/Elastic.Stack.ArtifactsApi/Elastic.Stack.ArtifactsApi.csproj"
      "src/Elastic.Elasticsearch.Managed/Elastic.Elasticsearch.Managed.csproj"
      "src/Elastic.Elasticsearch.Ephemeral/Elastic.Elasticsearch.Ephemeral.csproj"
      "src/Elastic.Elasticsearch.Xunit/Elastic.Elasticsearch.Xunit.csproj"
      "src/Elastic.TUnit.Elasticsearch.Core/Elastic.TUnit.Elasticsearch.Core.csproj"
      "src/Elastic.TUnit.Elasticsearch/Elastic.TUnit.Elasticsearch.csproj"
      "src/Elastic.XunitV3.Elasticsearch.Core/Elastic.XunitV3.Elasticsearch.Core.csproj"
      "src/Elastic.XunitV3.Elasticsearch/Elastic.XunitV3.Elasticsearch.csproj" ]
    |> List.collect (fun p -> ["--project"; p])

[<EntryPoint>]
let main argv =
    // make sure we run from the root of the repository, wherever the build was started
    Paths.Root |> ignore

    let app = RunnaApp<Target>("./build.sh", None)
    let cleanCheckout =
        app.Option<bool>("--clean-checkout", short = "-c", desc = "Skip the clean checkout check that guards the release/publish targets: -c false", defaultValue = true)

    // https://github.com/dotnet/sdk/issues/53783: with an empty tool resolver cache, as on a fresh CI runner, the
    // restore of a manifest with a RID-specific tool fails with "The command ... is not contained in the package ...".
    // The first attempt fills the cache, so the second one succeeds. Each target that runs a tool starts with it.

    // the version MinVer derives, without its own diagnostics lines
    let currentVersion =
        lazy (
            if ProcNet.Proc.Start("dotnet", "tool", "restore").ExitCode <> Nullable 0 then
                ProcNet.Proc.Exec("dotnet", "tool", "restore") |> ignore
            let r = ProcNet.Proc.Start("dotnet", "minver", "-p", "canary.0", "-m", "1.0")
            (r.ConsoleOut |> Seq.find (fun l -> not (l.Line.StartsWith "MinVer:"))).Line )

    app.Bind <| function
        | Clean ->
            target [] {
                if Paths.Output.Exists then Paths.Output.Delete true
                sh $"dotnet clean" }

        | Build ->
            target [Clean] { sh $"dotnet build -c Release" }

        | Test ->
            target [Build] {
                for project in testProjects do
                    // A multi-targeted test project needs the full path of its project file: with a relative path the SDK
                    // looks for it a second time below the project directory, once per target framework.
                    let projectFile = Path.GetFullPath(Path.Combine(project, Path.GetFileName project + ".csproj"))
                    sh $"dotnet test --project {projectFile} -c Release" }

        | Integration ->
            target [Build] {
                for project in integrationProjects do
                    let projectFile = Path.GetFullPath(Path.Combine(project, Path.GetFileName project + ".csproj"))
                    sh $"dotnet test --project {projectFile} -c Release" }

        | Api ->
            target [] {
                let! restored = succeeds $"dotnet tool restore"
                if not restored then sh $"dotnet tool restore"
                sh $"dotnet build -c Release"
                sh $"dotnet assembly-differ api -o api {apiProjects}" }

        | VerifyApi ->
            target [] {
                let! restored = succeeds $"dotnet tool restore"
                if not restored then sh $"dotnet tool restore"
                sh $"dotnet build -c Release"
                sh $"dotnet assembly-differ api --verify api {apiProjects}" }

        | PristineCheck ->
            step [] {
                let! status = text $"git status --porcelain"
                match cleanCheckout.Value, String.IsNullOrWhiteSpace status with
                | _, true -> printfn "The checkout folder does not have pending changes, proceeding"
                | false, _ -> printfn "Checkout is dirty but -c false was specified to ignore this"
                | _ -> failwith "The checkout folder has pending changes, aborting" }

        | GeneratePackages ->
            step [] {
                let output = Paths.RootRelative Paths.Output.FullName
                sh $"dotnet pack -c Release -o {output}" }

        | ValidatePackages ->
            step [] {
                let version = currentVersion.Value
                let! sha = text $"git rev-parse HEAD"
                let informational = if Paths.IncludeGitHashInInformational then sprintf "%s+%s" version sha else version

                let output = Paths.RootRelative Paths.Output.FullName
                let packages =
                    Paths.Output.GetFiles("*.nupkg")
                    |> Seq.sortByDescending (fun f -> f.CreationTimeUtc)
                    |> Seq.map (fun p -> Paths.RootRelative p.FullName)
                    |> Seq.toList
                let jenkinsOnWindows =
                    if not (isNull (Environment.GetEnvironmentVariable "JENKINS_URL")) && OperatingSystem.IsWindows()
                    then ["-r"; "true"] else []

                // nupkg-validator targets net10.0 and loads every lib/<tfm> assembly of the package, so on a net10.0 runtime it
                // cannot read the net11.0 one. Let it run on the newest runtime that is installed, the prerelease one the SDK pin
                // brings included.
                Environment.SetEnvironmentVariable("DOTNET_ROLL_FORWARD", "LatestMajor")
                Environment.SetEnvironmentVariable("DOTNET_ROLL_FORWARD_TO_PRERELEASE", "1")

                for package in packages do
                    sh $"dotnet nupkg-validator {package} -v {informational} -k {Paths.SignKey} -t {output} {jenkinsOnWindows}" }

        | Release ->
            command {
                requires [PristineCheck; Test]
                composes [GeneratePackages; ValidatePackages; VerifyApi] }

        | Publish ->
            command {
                requires [Release]
                composes [] }

    app.RunAsync(argv).GetAwaiter().GetResult()
