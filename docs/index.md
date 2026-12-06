---
navigation_title: Elasticsearch .NET abstractions
---

# Elasticsearch .NET abstractions

Auxiliary .NET libraries from the Elastic team for managing, bootstrapping and integration-testing local {{es}} clusters. They download, configure, start and tear down {{es}} instances, which is what an integration test suite, a CI pipeline or a local development workflow needs.

```csharp
var version = ElasticVersion.From("9.6.0-SNAPSHOT");
var artifact = version.Artifact(Product.Elasticsearch);
Console.WriteLine(artifact.DownloadUrl);
```

## Packages

The packages build on each other. Start with the one for the test framework you use: it brings the others.

```mermaid
flowchart TD
    tests["Your integration tests"] --> framework["Elastic.TUnit.Elasticsearch<br/>Elastic.XunitV3.Elasticsearch<br/>Elastic.Elasticsearch.Xunit"]
    framework --> ephemeral["Elastic.Elasticsearch.Ephemeral<br/>download, install and run a throwaway cluster"]
    ephemeral --> managed["Elastic.Elasticsearch.Managed<br/>start and stop nodes that are on disk"]
    ephemeral --> artifacts["Elastic.Stack.ArtifactsApi<br/>where a version of the stack can be downloaded"]
```

::::{card-group}

:::{link-card}
title: TUnit
link: /tunit.md
:::

:::{link-card}
title: xUnit v3
link: /xunit-v3.md
:::

:::{link-card}
title: xUnit v2
link: /xunit-v2.md
:::

:::{link-card}
title: Ephemeral clusters
link: /ephemeral.md
:::

:::{link-card}
title: Managed nodes
link: /managed.md
:::

:::{link-card}
title: Artifacts API
link: /artifacts-api.md
:::

::::

The source is on [GitHub](https://github.com/elastic/elasticsearch-net-abstractions).
