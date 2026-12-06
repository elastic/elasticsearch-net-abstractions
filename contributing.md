# Contributing

Contributing back to these projects is very much appreciated. Whether you feel the need to change a single character or have a go at implementing a new integration, no pull request (PR) is too small or too big.

It's usually best to open an issue first to discuss a feature or bug, before opening a pull request. Doing so can save time and help further determine the fundamentals of an issue.

## Code of Conduct

Please read the Elastic [Community Code of Conduct](https://www.elastic.co/community/codeofconduct) to understand our stance on community engagement.

## Sign the CLA

We do ask that you sign the [Elasticsearch CLA](https://www.elastic.co/contributor-agreement) before we can accept pull requests from you.

## Coding Styleguide

The `.editorconfig` in the root sets the indentation, whitespace and newline settings. Most editors and IDEs pick it up on their own.

## Building the solution

The build is an F# project in `build/scripts`, on [Runna](https://github.com/nullean/runna). [mise](https://mise.jdx.dev) installs the toolchain
and runs it:

```
mise install
mise run build
```

`mise install` reads the .NET SDK from `global.json`. `mise tasks ls` lists the tasks, and `-s` runs one task without the tasks it depends on.
Without mise, `./build.sh build` (`.\build.bat build` on Windows) does the same thing. You can also compile the solution in your IDE, but the
build script is much faster for a full run.

## Tests

```
mise run test
```

builds the solution and runs the unit tests in `tests/`. To run one project:

```
dotnet test --project tests/Elastic.Stack.ArtifactsApi.Tests/Elastic.Stack.ArtifactsApi.Tests.csproj -c Release
```

The projects under `examples/` are integration tests: they download and start an Elasticsearch, so they need network access and disk space
(Elasticsearch ships its own JDK). `mise run integration` runs the TUnit and xUnit v3 minimal examples, and CI does the same in its own job. The
xUnit v2 examples run on VSTest: `dotnet test examples/Elastic.Xunit.ExampleMinimal`.

## Public API

`api/` holds the public API of every package. After an intended change run `mise run api` and commit the changed files. CI compares the build to
them (`mise run verify-api`), and reports the change on the pull request. A breaking change needs the `breaking-allowed` label.

## Packages

```
mise run pack
```

packs the NuGet packages into `build/output` and validates them.
