# Working in elasticsearch-net-abstractions

`mise` bootstraps the toolchain and is the entry point: `mise install` once (it reads the .NET SDK from `global.json`),
then `mise run <task>`. `mise tasks ls` lists them. Each task runs one target of the build project in `build/scripts`
(F#, on [Runna](https://github.com/nullean/runna)); `./build.sh <target>` (`build.bat` on Windows) is the same thing.

| Task | What it does |
|---|---|
| `mise run build` | Clean, then build the solution (Release) |
| `mise run test` | Build, then run the unit tests (`tests/`) |
| `mise run integration` | Build, then run the TUnit and xUnit v3 example projects. They start an Elasticsearch: they need network access and disk space, and take minutes |
| `mise run api` | Write the public API of the packages to `api/`. Run it after an intended API change |
| `mise run verify-api` | Fail when `api/` does not match the build |
| `mise run format` | Format the C# code with curb. CI fails a pull request that `mise run format-check` would change |
| `mise run pack` | Pack the NuGet packages and validate them (assembly name, signing key, version) |
| `mise run release` | Test, then pack and validate the packages and verify the API files. Does not publish |
| `mise run ci` | What CI runs on a push: formatting check, build, API check, tests, packages. The integration tests are a separate CI job |
| `mise run clean` | Delete build output |

Add `-s` to run a target without the targets it depends on (`mise run test -s`). After changing a target of the build project, run
`mise run wrappers` to regenerate `.runna/`.

## Layout

- `src/Elastic.Stack.ArtifactsApi`: resolves the download URL of a stack product for a version (released, snapshot, build candidate).
- `src/Elastic.Elasticsearch.Managed`: starts and stops Elasticsearch nodes that are already on disk, on [Proc](https://github.com/nullean/proc).
- `src/Elastic.Elasticsearch.Ephemeral`: downloads, installs and runs throwaway clusters.
- `src/Elastic.Elasticsearch.Xunit`, `src/Elastic.XunitV3.Elasticsearch(.Core)`, `src/Elastic.TUnit.Elasticsearch(.Core)`: test framework integrations.
- `tests/`: unit tests, on TUnit and AwesomeAssertions (Microsoft.Testing.Platform). Test projects are executables: `dotnet test --project tests/<project>/<project>.csproj -c Release`.
- `api/`: the public API of every package, written by assembly-differ.
- `examples/`: one project per integration. They are integration tests and not packable. `mise run integration` runs the TUnit and xUnit v3 minimal ones;
  the xUnit v2 ones run on VSTest, which `dotnet test` does not mix with Microsoft.Testing.Platform, so they are only built.
- `docs/`: the documentation, built by [docs-builder](https://github.com/elastic/docs-builder) (`docs-build.yml` checks it on a pull request, `docs-pages.yml` publishes it to GitHub Pages).
  A page per package is the README of that package (the Core packages' READMEs are a section of the page of their package), so a change to a README is a change to its page too.
- `build/scripts`: the build. `build/keys`: the strong-name key the packages are signed with.

## Rules that bite

- **Every package version lives in `Directory.Packages.props`** (central package management). A project references a package without a `Version`.
- **Warnings are errors** (`TreatWarningsAsErrors`).
- **Target frameworks**: the libraries target `netstandard2.0`, `netstandard2.1`, `net462`, `net8.0`, `net10.0` and `net11.0`; the test integrations `net8.0`, `net10.0` and `net11.0`
  (ArtifactsApi has no `netstandard2.1`). Code in a library must compile on every one of them. The xUnit v2 examples run on `net10.0` and `net472`:
  xunit.runner.visualstudio 4 needs net472, and a net472 app uses the `net462` asset of the libraries.
- **Every package ships its `README.md`** (`src/Directory.Build.props` packs it). Keep it in step with the code.
- **A public API change needs `mise run api`**, and the changed `api/` files in the pull request. On a pull request assembly-differ reports the change and fails a break
  until the pull request has the `breaking-allowed` label; a push and a release fail when `api/` is out of date.
- **A refactor keeps behaviour identical**, diagnostics and output included.
- **The packages are signed** with `build/keys/keypair.snk`, and `validate-packages` checks the key token.
- **Every pull request carries a release label** (`pr-labels` checks it). `release-drafter` keeps a draft release from the labels of merged pull requests:
  `breaking` is a major release, `feature` and `enhancement` a minor one, anything else a patch. `.claude/skills/breaking-changes` says what is breaking.
  `scripts/sync-labels.sh` makes the repository's labels match `.github/labels.tsv`.
- **Nothing is released from a pull request.** Publishing the draft releases: it creates the tag, and `release.yml` pushes the packages to nuget.org.
  `.claude/skills/releasing` says how: publish the latest draft with `gh`, and only when the user asks. Do not create tags or releases by hand.
- **Versions** come from MinVer: the tag, with `canary.0` on the commits after it, and a minimum of 1.0.
