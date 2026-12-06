# Working in elasticsearch-net-abstractions

`mise` bootstraps the toolchain and is the entry point: `mise install` once (it reads the .NET SDK from `global.json`),
then `mise run <task>`. `mise tasks ls` lists them. Each task runs one target of the build project in `build/scripts`
(F#, on [Runna](https://github.com/nullean/runna)); `./build.sh <target>` (`build.bat` on Windows) is the same thing.

| Task | What it does |
|---|---|
| `mise run build` | Clean, then build the solution (Release) |
| `mise run test` | Build, then run the tests. There are no unit tests yet: the examples are integration tests that start an Elasticsearch, and the build does not run them |
| `mise run format` | Format the C# code with curb. CI fails a pull request that `mise run format-check` would change |
| `mise run pack` | Pack the NuGet packages and validate them (assembly name, signing key, version) |
| `mise run release` | Test, then pack and validate the packages. Does not publish |
| `mise run ci` | What CI runs on a push: formatting check, build, tests, packages |
| `mise run clean` | Delete build output |

Add `-s` to run a target without the targets it depends on (`mise run test -s`). After changing a target of the build project, run
`mise run wrappers` to regenerate `.runna/`.

## Layout

- `src/Elastic.Stack.ArtifactsApi`: resolves the download URL of a stack product for a version (released, snapshot, build candidate).
- `src/Elastic.Elasticsearch.Managed`: starts and stops Elasticsearch nodes that are already on disk, on [Proc](https://github.com/nullean/proc).
- `src/Elastic.Elasticsearch.Ephemeral`: downloads, installs and runs throwaway clusters.
- `src/Elastic.Elasticsearch.Xunit`, `src/Elastic.XunitV3.Elasticsearch(.Core)`, `src/Elastic.TUnit.Elasticsearch(.Core)`: test framework integrations.
- `examples/`: one project per integration. They are integration tests and not packable.
- `build/scripts`: the build. `build/keys`: the strong-name key the packages are signed with.

## Rules that bite

- **Every package version lives in `Directory.Packages.props`** (central package management). A project references a package without a `Version`.
- **Warnings are errors** (`TreatWarningsAsErrors`).
- **Target frameworks**: the libraries target `netstandard2.0`, `netstandard2.1`, `net462`, `net8.0`, `net10.0` and `net11.0`; the test integrations `net8.0`, `net10.0` and `net11.0`
  (ArtifactsApi has no `netstandard2.1`). Code in a library must compile on every one of them. The xUnit v2 examples run on `net10.0` and `net472`:
  xunit.runner.visualstudio 4 needs net472, and a net472 app uses the `net462` asset of the libraries.
- **Every package ships its `README.md`** (`src/Directory.Build.props` packs it). Keep it in step with the code.
- **A refactor keeps behaviour identical**, diagnostics and output included.
- **The packages are signed** with `build/keys/keypair.snk`, and `validate-packages` checks the key token.
- **Every pull request carries a release label** (`pr-labels` checks it). `release-drafter` keeps a draft release from the labels of merged pull requests:
  `breaking` is a major release, `feature` and `enhancement` a minor one, anything else a patch. `.claude/skills/breaking-changes` says what is breaking.
  `scripts/sync-labels.sh` makes the repository's labels match `.github/labels.tsv`.
- **Nothing is released from a pull request.** Publishing the draft releases: it creates the tag, and `ci.yml` pushes the packages to nuget.org.
  `.claude/skills/releasing` says how: publish the latest draft with `gh`, and only when the user asks. Do not create tags or releases by hand.
- **Versions** come from MinVer: the tag, with `canary.0` on the commits after it, and a minimum of 1.0.
