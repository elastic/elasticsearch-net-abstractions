---
navigation_title: "xUnit v2"
---

# Elastic.Elasticsearch.Xunit

Write integration tests against Elasticsearch, such as `8.x` and `9.x`, with [xUnit v2](https://xunit.net/).
The package targets `netstandard2.0`, `netstandard2.1`, `net462`, `net8.0`, `net10.0` and `net11.0`.

Tests run with `dotnet test` and in your IDE (Visual Studio, Rider, VS Code) through VSTest.

On xUnit v3? Use [`Elastic.XunitV3.Elasticsearch`](https://www.nuget.org/packages/Elastic.XunitV3.Elasticsearch/) instead.


## Getting started

**NOTE:** `Elastic.Elasticsearch.Xunit` supports modern .NET and .NET Framework 4.6.2 and up. The getting started uses a
modern .NET project. On .NET Framework, a project targeting `net472` is needed for `xunit.runner.visualstudio` 4.

### Create a class library project

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Elastic.Elasticsearch.Xunit" Version="<latest>" />
    <!-- The xUnit v2 test framework and the runner, which also runs the tests in your IDE (Rider/VS/Code) -->
    <PackageReference Include="xunit" Version="2.9.3" />
    <PackageReference Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
    <PackageReference Include="Elastic.Clients.Elasticsearch" Version="9.5.3" />
    
    <!-- Optional, use a decent assertions library :)  -->
    <PackageReference Include="AwesomeAssertions" Version="9.6.0" />
  </ItemGroup>
</Project>
```

### Use Elastic.Elasticsearch.Xunit's test framework

Add the following Assembly attribute anywhere in your project. This informs Xunit to use our 
test framework to orchestrate and discover the tests.

```csharp
[assembly: Xunit.TestFrameworkAttribute("Elastic.Elasticsearch.Xunit.Sdk.ElasticTestFramework", "Elastic.Elasticsearch.Xunit")]
```

### Create a cluster

This is the cluster that we'll write our integration test against. You can have multiple cluster. 
`Elastic.Elasticsearch.Xunit` will only ever start one cluster at a time and then run all tests belonging to that cluster. 

```csharp
/// <summary> Declare our cluster that we want to inject into our test classes </summary>
public class MyTestCluster : XunitClusterBase
{
	/// <summary>
	/// We pass our configuration instance to the base class.
	/// We only configure it to run the latest 9.x here but lots of additional options are available.
	/// </summary>
	public MyTestCluster() : base(new XunitClusterConfiguration("latest-9")) { }
}
```

### Create a test class

```csharp
public class ExampleTest : IClusterFixture<MyTestCluster>
{
	public ExampleTest(MyTestCluster cluster)
	{
		// This registers a single client for the whole clusters lifetime to be reused and shared.
		// we do not expose Client on the passed cluster directly for two reasons
		//
		// 1) We do not want to prescribe how to new up the client
		//
		// 2) We do not want Elastic.Elasticsearch.Xunit to depend on a client. It can start clusters of any Elasticsearch version
		//    and a client Major.x is only tested and supported against Elasticsearch Major.x.
		//
		this.Client = cluster.GetOrAddClient(c =>
		{
			var nodes = cluster.NodesUris();
			var pool = new StaticNodePool(nodes);
			var settings = new ElasticsearchClientSettings(pool).EnableDebugMode();
			return new ElasticsearchClient(settings);
		});
	}

	private ElasticsearchClient Client { get; }

	/// <summary> [I] marks an integration test (like [Fact] would for plain Xunit) </summary>
	[I] public void SomeTest()
	{
		var rootNodeInfo = this.Client.Info();

		rootNodeInfo.Name.Should().NotBeNullOrEmpty();
	}
}

```

### Run your integration tests!

![jetBrains rider integration](images/ide-integration.png)

Or on the command line using `dotnet test`

![sample output](images/output.gif)
