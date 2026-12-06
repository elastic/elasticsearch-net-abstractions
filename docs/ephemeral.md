---
navigation_title: "Ephemeral"
---

# Elastic.Elasticsearch.Ephemeral

Bootstrap (download, install, configure) and run Elasticsearch clusters, such as `8.x` and `9.x`, with ease.
Started nodes are run in a new ephemeral location each time they are started and will clean up after they 
are disposed.

The package targets `netstandard2.0`, `netstandard2.1`, `net462`, `net8.0`, `net10.0` and `net11.0`.


## EphemeralCluster 

A `ClusterBase` implementation from [`Elastic.Elasticsearch.Managed`](https://www.nuget.org/packages/Elastic.Elasticsearch.Managed/) that can:

* download elasticsearch versions (stable releases, snapshots, build candidates)
* download elasticsearch plugins (stable releases, snapshots, build candidates)
* install elasticsearch and desired plugins in an ephemeral location. The downloaded archives are cached 
on disk (LocalAppData). 
* Ships with builtin knowledge on how to enable XPack, SSL, Security on the running cluster.
* Start elasticsearch using ephemeral locations for ES_HOME and conf/logs/data paths.


#### Examples:

The easiest way to get started is by simply passing the version you want to be bootstrapped to `EphemeralCluster`.
`Start` starts the `ElasticsearchNode`'s and waits for them to be started. The default overload waits `2 minutes`.

```csharp
using (var cluster = new EphemeralCluster("9.2.0"))
{
	cluster.Start();
}
```

If you want the full configuration possibilities inject a `EphemeralClusterConfiguration` instead:


```csharp
using Elastic.Elasticsearch.Ephemeral;
using Elastic.Elasticsearch.Ephemeral.Plugins;
using Elastic.Stack.ArtifactsApi.Products;

var plugins = new ElasticsearchPlugins(ElasticsearchPlugin.AnalysisIcu, ElasticsearchPlugin.RepositoryS3);
var config = new EphemeralClusterConfiguration("9.2.0", ClusterFeatures.XPack, plugins, numberOfNodes: 2);
using (var cluster = new EphemeralCluster(config))
{
	cluster.Start();

	var nodes = cluster.NodesUris();
	var pool = new StaticNodePool(nodes);
	var settings = new ElasticsearchClientSettings(pool).EnableDebugMode();
	var client = new ElasticsearchClient(settings);

	Console.Write(client.Info().DebugInformation);
}
```
Here we first create a `ElasticsearchPlugins` collection of the plugins that we want to bootstrap.
Then we create an instance of `EphemeralClusterConfiguration` that dictates we want a 2 node cluster
running elasticsearch `9.2.0` with XPack enabled using the previous declared `plugins`.

We then start the cluster and, after it is up, create an [`ElasticsearchClient`](https://www.nuget.org/packages/Elastic.Clients.Elasticsearch/)
using the `NodesUris()` of the nodes that started.

We call the root endpoint and write the client's debug information to the console.

When the cluster exits the using block and disposes the cluster all nodes will be shutdown gracefully.
