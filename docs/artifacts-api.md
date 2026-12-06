---
navigation_title: "Artifacts API"
---

# Elastic.Stack.ArtifactsApi

Library to fetch the url and metadata for artifacts of the Elastic stack: released versions, snapshots and build candidates.

## Version strings

| Version string | Resolves to |
|---|---|
| `9.5.7` | The released version, when its download exists on artifacts.elastic.co. Otherwise the latest staging build of `9.5`, when that build is this version (a build candidate). Otherwise an error. |
| `9.6.0-SNAPSHOT` | The latest snapshot build of the `9.6` branch (of `main` for the next minor), when that build is this version. A snapshot of another patch does not exist. |
| `hash:9.6.0` | The staging build of `9.6.0` with that hash, a build candidate. |
| `latest` | The highest version of the branches Elasticsearch builds, in the first state it exists in: released, staging, snapshot. |
| `latest-MAJOR` | The same, for the highest version of one major. |

`ElasticVersion.ArtifactBuildState` says which one a version is: `Released`, `BuildCandidate` or `Snapshot`.

## Usage

First create an elastic version

```csharp
var version = ElasticVersion.From(versionString);
```

The state of a version is looked for when it is needed (`ArtifactBuildState` or `Artifact`), so converting a string to a version or comparing versions does not send a request.

To go from a version to an artifact do the following

```csharp
var artifact = version.Artifact(Product.Elasticsearch);
```

`artifact.DownloadUrl`, `ShaUrl` and `AscUrl` are the archive, its checksum and its signature, for the operating system and the architecture this runs on
(`x86_64` or `aarch64`). `Artifact` throws an `InvalidOperationException` that says what is wrong when there is no such artifact: a version that is nowhere, a snapshot of an
older patch, or a platform the version does not ship, such as macOS on Intel for recent versions.

A product can be a main product such as `elasticsearch` or a related product, such as a plugin:

```csharp
var product = Product.ElasticsearchPlugin(ElasticsearchPlugin.AnalysisIcu);
var artifact = version.Artifact(product);
```

To aid with discoverability we ship with some statics so you do not need to guess the right monikers.

```csharp
Product.Elasticsearch;
Product.Kibana;
Product.ElasticsearchPlugin(ElasticsearchPlugin.AnalysisIcu);
```

## Where the artifacts come from

The package does not use artifacts-api.elastic.co. It reads:

- `branches.json` of the `main` branch of elastic/elasticsearch on GitHub: the branches that are built, and the next version of each.
- `https://snapshots.elastic.co/latest/{branch}.json` and `https://staging.elastic.co/latest/{branch}.json`: the latest build of a branch, and the url of its manifest.
- The manifest of a build, such as `https://staging.elastic.co/9.6.0-3b4aea2b/manifest-9.6.0.json`: every package of every product in the build.
- `https://artifacts.elastic.co/downloads`, for released versions. A manifest does not list them, so the url is built, and a `HEAD` request tells whether the version is released.

What a request returned is kept for the life of the process.

## Version 1.0

- The resolvers are internal now. `ElasticVersion.From` and `ElasticVersion.Artifact` are the way in.
- `SnapshotApiResolver.AvailableVersions` is obsolete: it lists the versions of the branches that are built, because there is no list of every version anymore.
- The semantic versioning library moved to SemanticVersioning 3, so `Version` and `Range` are in the `SemanticVersioning` namespace (`SemVer` before).
