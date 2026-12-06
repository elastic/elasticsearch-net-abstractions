---
navigation_title: "TUnit"
---

# Elastic.TUnit.Elasticsearch

Write integration tests against Elasticsearch using [TUnit](https://tunit.dev) and
[`Elastic.Clients.Elasticsearch`](https://www.nuget.org/packages/Elastic.Clients.Elasticsearch/).

This is the recommended package for most users — it builds on
[`Elastic.TUnit.Elasticsearch.Core`](https://www.nuget.org/packages/Elastic.TUnit.Elasticsearch.Core/) and adds a convenience
`ElasticsearchCluster` base class with a pre-configured `ElasticsearchClient`.

## Getting started

### Install

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="TUnit" Version="1.90.6" />
    <PackageReference Include="Elastic.TUnit.Elasticsearch" Version="<latest>" />
  </ItemGroup>
</Project>
```

`Elastic.Clients.Elasticsearch` and `Elastic.TUnit.Elasticsearch.Core` are included as transitive dependencies.

### Define a cluster

A one-liner is all you need. The base class provides a default `Client` with debug mode enabled
and per-request diagnostics routed to whichever TUnit test is currently executing:

```csharp
public class MyTestCluster() : ElasticsearchCluster("latest-9");
```

The cluster downloads, installs, starts, and tears down Elasticsearch automatically.

### Write tests

Tests receive the cluster via constructor injection. Access the client directly:

```csharp
[ClassDataSource<MyTestCluster>(Shared = SharedType.Keyed, Key = nameof(MyTestCluster))]
public class MyTests(MyTestCluster cluster)
{
    [Test]
    public async Task InfoReturnsNodeName()
    {
        var info = await cluster.Client.InfoAsync();

        await Assert.That(info.Name).IsNotNull();
    }
}
```

`SharedType.Keyed` ensures the cluster is created once and shared across all test classes that
reference the same key.

### Run

```bash
dotnet run --project MyTests/
```

## Using an external cluster

When developing integration tests, waiting for an ephemeral cluster to start on every run
can be slow. You can point tests at an already-running Elasticsearch instance instead.

### Environment variables (zero code changes)

Set `TEST_ELASTICSEARCH_URL` and optionally `TEST_ELASTICSEARCH_API_KEY`:

```bash
# Basic — no authentication
TEST_ELASTICSEARCH_URL=https://localhost:9200 dotnet run --project MyTests/

# With API key authentication
TEST_ELASTICSEARCH_URL=https://localhost:9200 \
TEST_ELASTICSEARCH_API_KEY=your-api-key-here \
dotnet run --project MyTests/
```

When `TEST_ELASTICSEARCH_URL` is set, the cluster validates connectivity (GET `/`)
and skips ephemeral startup entirely. The default `Client` on `ElasticsearchCluster`
automatically picks up the API key.

### Programmatic hook

Override `TryUseExternalCluster()` for custom logic — service discovery, config files,
conditional per-developer overrides, etc.:

```csharp
public class MyTestCluster : ElasticsearchCluster
{
    public MyTestCluster() : base(new ElasticsearchConfiguration("latest-9")) { }

    protected override ExternalClusterConfiguration TryUseExternalCluster()
    {
        var url = Environment.GetEnvironmentVariable("MY_DEV_CLUSTER_URL");
        if (string.IsNullOrEmpty(url))
            return null; // fall through to ephemeral startup

        return new ExternalClusterConfiguration(
            new Uri(url),
            Environment.GetEnvironmentVariable("MY_DEV_CLUSTER_KEY")
        );
    }
}
```

The resolution order is:

1. `TryUseExternalCluster()` override (programmatic hook)
2. `TEST_ELASTICSEARCH_URL` environment variable
3. Start an ephemeral cluster

### Inspecting external cluster state

The cluster exposes `IsExternal` and `ExternalApiKey` properties:

```csharp
[Test]
public async Task SomeTest()
{
    if (cluster.IsExternal)
        TestContext.Current.Output.WriteLine("Running against external cluster");

    var info = await cluster.Client.InfoAsync();
    await Assert.That(info.IsValidResponse).IsTrue();
}
```

## Features

### Custom client configuration

Override the `Client` property when you need custom connection settings, authentication,
or serialization:

```csharp
public class MyTestCluster() : ElasticsearchCluster("latest-9")
{
    public override ElasticsearchClient Client => this.GetOrAddClient((c, output) =>
    {
        var pool = new StaticNodePool(c.NodesUris());
        var settings = new ElasticsearchClientSettings(pool)
            .WireTUnitOutput(output)
            .Authentication(new BasicAuthentication("user", "pass"));
        return new ElasticsearchClient(settings);
    });
}
```

The `.WireTUnitOutput(output)` extension enables debug mode and routes per-request diagnostics
to the current test's output.

When overriding `Client` and using external clusters, check `ExternalApiKey` to wire
authentication:

```csharp
public override ElasticsearchClient Client => this.GetOrAddClient((c, output) =>
{
    var settings = new ElasticsearchClientSettings(new StaticNodePool(c.NodesUris()))
        .WireTUnitOutput(output);

    if (ExternalApiKey != null)
        settings = settings.Authentication(new ApiKey(ExternalApiKey));

    return new ElasticsearchClient(settings);
});
```

For multiple clusters that share the same client setup, use a base class:

```csharp
public abstract class MyClusterBase : ElasticsearchCluster
{
    protected MyClusterBase() : base(new ElasticsearchConfiguration("latest-9")
    {
        ShowElasticsearchOutputAfterStarted = false,
    }) { }
}

public class ClusterA : MyClusterBase { }
public class ClusterB : MyClusterBase
{
    protected override void SeedCluster()
    {
        Client.Indices.Create("my-index");
    }
}
```

Both `ClusterA` and `ClusterB` inherit the default `Client` from `ElasticsearchCluster`.

### Bootstrap diagnostics

During cluster startup the library writes progress to the terminal, bypassing TUnit's per-test
output capture so you always see what is happening.

| `ShowBootstrapDiagnostics` | Environment | Output |
|---|---|---|
| `null` (default) | CI | Full verbose, ANSI-colored |
| `null` (default) | Interactive terminal | Periodic heartbeat every 5 s |
| `true` | Any | Full verbose, ANSI-colored |
| `false` | Any | Silent |

Override the default:

```csharp
public class MyCluster : ElasticsearchCluster(new ElasticsearchConfiguration("latest-9")
{
    ShowBootstrapDiagnostics = true,   // force full output locally
    ProgressInterval = TimeSpan.FromSeconds(3),
});
```

On failure, node-level diagnostics (started status, port, version, last exception) are written
to both the terminal and TUnit's test output.

### Per-test client diagnostics

The default `Client` on `ElasticsearchCluster` routes per-request diagnostics to TUnit's
test output. The client is created once, but each test's request/response diagnostics appear
in that test's output via `TestContext.Current`.

### Version-based skip

```csharp
[SkipVersion("<8.0.0", "Feature requires 8.x")]
[Test]
public async Task SomeTest() { }
```

Accepts comma-separated [semver ranges](https://github.com/adamreeve/semver.net).
The attribute works on both methods and classes.

### Custom skip conditions

```csharp
public class RequiresLinuxAttribute : SkipTestAttribute
{
    public override bool Skip => !RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
    public override string Reason => "Requires Linux";
}

[RequiresLinux]
[Test]
public async Task LinuxOnlyTest() { }
```

### Concurrency

**Cluster startup is serialized.** Only one cluster starts at a time across the entire test run,
regardless of how many cluster types exist. Elasticsearch is resource-intensive, so startups are
gated by an internal semaphore to avoid overwhelming the machine.

**Tests run with unlimited parallelism by default.** Once a cluster is up, TUnit runs all tests
against it concurrently with no limit. For integration tests that hit Elasticsearch this can be
too aggressive — use `[ParallelLimiter<T>]` to cap concurrency:

```csharp
[ParallelLimiter<ElasticsearchParallelLimit>]
[ClassDataSource<MyTestCluster>(Shared = SharedType.Keyed, Key = nameof(MyTestCluster))]
public class HeavyTests(MyTestCluster cluster) { }
```

`ElasticsearchParallelLimit` defaults to `Environment.ProcessorCount`. Implement your own
`IParallelLimit` for different concurrency.

### Full configuration

For multi-node clusters, plugins, or XPack features use `ElasticsearchConfiguration` directly.
When extending the generic `ElasticsearchCluster<TConfiguration>`, define your own `Client`
property since the default is only on the non-generic base:

```csharp
public class SecurityCluster : ElasticsearchCluster<ElasticsearchConfiguration>
{
    public SecurityCluster() : base(new ElasticsearchConfiguration(
        version: "latest-9",
        features: ClusterFeatures.XPack | ClusterFeatures.Security,
        numberOfNodes: 2)
    {
        StartTimeout = TimeSpan.FromMinutes(4),
    }) { }

    public ElasticsearchClient Client => this.GetOrAddClient((c, output) =>
    {
        var settings = new ElasticsearchClientSettings(new StaticNodePool(c.NodesUris()))
            .WireTUnitOutput(output);
        return new ElasticsearchClient(settings);
    });

    protected override void SeedCluster()
    {
        // Called after the cluster is healthy -- create indices, seed data, etc.
    }
}
```

## Comparison with Elastic.Elasticsearch.Xunit

| Concept | Xunit | TUnit |
|---|---|---|
| Test framework registration | `[assembly: TestFramework(...)]` | Not needed |
| Cluster fixture | `IClusterFixture<T>` | `[ClassDataSource<T>]` |
| Integration test marker | `[I]` | `[Test]` |
| Unit test marker | `[U]` | `[Test]` |
| Current cluster access | `ElasticXunitRunner.CurrentCluster` | Constructor injection |
| Client access | `cluster.GetOrAddClient(...)` in test | `cluster.Client` on cluster |
| Parallel control | `ElasticXunitRunOptions.MaxConcurrency` | `[ParallelLimiter<T>]` |
| Cluster partitioning | `Nullean.Xunit.Partitions` | `SharedType.Keyed` |
| External cluster | `IntegrationTestsMayUseAlreadyRunningNode` | `TEST_ELASTICSEARCH_URL` env var or `TryUseExternalCluster()` override |

## Core package

## Elastic.TUnit.Elasticsearch.Core

> **Most users should depend on [`Elastic.TUnit.Elasticsearch`](https://www.nuget.org/packages/Elastic.TUnit.Elasticsearch/) instead.**

This is the barebones core package. It provides cluster lifecycle, skip attributes, test hooks,
and bootstrap diagnostics for TUnit — but **does not include `Elastic.Clients.Elasticsearch`**.

You should only depend on this package directly if you are **sure** you will not use
`Elastic.Clients.Elasticsearch`. For example:

- You are using a different Elasticsearch client (e.g. the low-level `Elastic.Transport` client,
  a custom HTTP client, or a third-party library)
- You are testing cluster infrastructure itself and never need a typed client
- You are building your own convenience layer on top of this package

For everyone else — which is the vast majority of users — use
[`Elastic.TUnit.Elasticsearch`](https://www.nuget.org/packages/Elastic.TUnit.Elasticsearch/).
It depends on this package transitively and adds:

- A non-generic `ElasticsearchCluster` base class with a default `ElasticsearchClient`
- The `.WireTUnitOutput()` extension for `ElasticsearchClientSettings`
- One-liner cluster definitions like `public class MyCluster() : ElasticsearchCluster("latest-9");`

### What's in this package

- `ElasticsearchCluster<TConfiguration>` — generic cluster base with TUnit lifecycle integration
- `ElasticsearchConfiguration` — cluster configuration with bootstrap diagnostics settings
- `ExternalClusterConfiguration` — connection details for remote Elasticsearch clusters
- `ElasticsearchClusterExtensions` — `GetOrAddClient` helpers for caching any client type
- `ElasticsearchTestHooks` — global `[BeforeEvery(Test)]` hook for skip evaluation
- `ElasticsearchTestBase<TCluster>` — optional convenience base class
- `ElasticsearchParallelLimit` — default parallel limiter
- `SkipVersionAttribute` / `SkipTestAttribute` — version-based and custom skip conditions
- Bootstrap diagnostics writers (ANSI console, progress heartbeat)

### External cluster support

`ElasticsearchCluster<TConfiguration>` supports skipping ephemeral cluster startup when a
remote Elasticsearch instance is already available. This significantly speeds up development
feedback loops since you don't need to wait for Elasticsearch to bootstrap on every test run.

The resolution order during `InitializeAsync()` is:

1. **Programmatic hook** — override `TryUseExternalCluster()` to return an
   `ExternalClusterConfiguration`, or `null` to fall through
2. **Environment variables** — set `TEST_ELASTICSEARCH_URL` (and optionally
   `TEST_ELASTICSEARCH_API_KEY`)
3. **Ephemeral startup** — download, install, and start Elasticsearch locally

When using an external cluster:

- `NodesUris()` returns the external URI
- `IsExternal` is `true`
- `ExternalApiKey` contains the API key (if provided)
- `Dispose()` is a no-op (the remote cluster is not managed)
- Connectivity is validated with a GET `/` before tests run

### Dependencies

- `TUnit.Core`
- `Elastic.Elasticsearch.Ephemeral`

No dependency on `Elastic.Clients.Elasticsearch`.
