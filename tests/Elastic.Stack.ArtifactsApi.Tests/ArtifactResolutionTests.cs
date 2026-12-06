// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Runtime.InteropServices;
using AwesomeAssertions;
using Elastic.Stack.ArtifactsApi.Platform;
using Elastic.Stack.ArtifactsApi.Products;
using Elastic.Stack.ArtifactsApi.Resolvers;

namespace Elastic.Stack.ArtifactsApi.Tests;

/// <summary>
///     How a version becomes an artifact, against the documents the servers answer with (<see cref="FakeStack" />). Nothing here goes to the network.
///     The resolvers keep what they fetched, and the stack puts that in place, so the tests do not run in parallel.
/// </summary>
[NotInParallel]
public class ArtifactResolutionTests
{
	private const string SnapshotManifest = "https://snapshots.elastic.co/9.6.0-aaaa1111/manifest-9.6.0-SNAPSHOT.json";
	private const string StagingManifest = "https://staging.elastic.co/9.6.0-3b4aea2b/manifest-9.6.0.json";

	private static FakeStack Stack() =>
		new FakeStack().Branches(("main", "9.7.0"), ("9.6", "9.6.0"), ("9.5", "9.5.7"), ("8.19", "8.19.27"), ("8.18", "8.18.12"));

	[Test]
	public void VersionsAndComparisonsSendNoRequest()
	{
		using var stack = Stack();

		ElasticVersion version = "9.5.7";
		var newer = version < "9.6.0";
		var same = version == (ElasticVersion)"9.5.7";

		newer.Should().BeTrue();
		same.Should().BeTrue();
		stack.Requests.Should().BeEmpty("the state of a version is looked for when it is asked for");
	}

	[Test]
	public void AReleasedVersionIsOnTheDownloadServer()
	{
		using var stack = Stack().Released("9.5.7");

		var version = ElasticVersion.From("9.5.7");

		version.ArtifactBuildState.Should().Be(ArtifactBuildState.Released);
		stack.Requests.Should().Equal("HEAD https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-9.5.7-linux-x86_64.tar.gz");
	}

	[Test]
	public void TheStateIsAskedOnce()
	{
		using var stack = Stack().Released("9.5.7");

		var version = ElasticVersion.From("9.5.7");
		_ = version.ArtifactBuildState;
		_ = version.ArtifactBuildState;
		_ = ElasticVersion.From("9.5.7").ArtifactBuildState;

		stack.Requests.Should().HaveCount(1, "what a request answered is kept");
	}

	[Test]
	public void ReleasedVersionsBeforeSevenHaveNoPlatformInTheirDownloadUrl()
	{
		using var stack = new FakeStack().Download("https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-6.8.23.tar.gz");

		ElasticVersion.From("6.8.23").ArtifactBuildState.Should().Be(ArtifactBuildState.Released);
	}

	[Test]
	[Arguments("linux", "x86_64", "elasticsearch/elasticsearch-9.5.7-linux-x86_64.tar.gz")]
	[Arguments("linux", "aarch64", "elasticsearch/elasticsearch-9.5.7-linux-aarch64.tar.gz")]
	[Arguments("darwin", "aarch64", "elasticsearch/elasticsearch-9.5.7-darwin-aarch64.tar.gz")]
	[Arguments("darwin", "x86_64", "elasticsearch/elasticsearch-9.5.7-darwin-x86_64.tar.gz")]
	[Arguments("windows", "x86_64", "elasticsearch/elasticsearch-9.5.7-windows-x86_64.zip")]
	public void AReleasedDownloadUrlHasThePlatformAndTheArchitecture(string os, string architecture, string path)
	{
		var artifact = ReleasedVersionResolver.Resolve(Product.Elasticsearch, ElasticVersion.From("9.5.7"), Platform(os), architecture);

		artifact.DownloadUrl.Should().Be($"https://artifacts.elastic.co/downloads/{path}");
		artifact.State.Should().Be(ArtifactBuildState.Released);
	}

	[Test]
	public void AReleasedDownloadHasItsChecksumAndSignatureNextToIt()
	{
		var artifact = ReleasedVersionResolver.Resolve(Product.Elasticsearch, ElasticVersion.From("9.5.7"), OSPlatform.Linux, "x86_64");

		artifact.ShaUrl.Should().Be("https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-9.5.7-linux-x86_64.tar.gz.sha512");
		artifact.AscUrl.Should().Be("https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-9.5.7-linux-x86_64.tar.gz.asc");
	}

	[Test]
	public void AReleasedPluginIsNotPlatformSpecific()
	{
		var product = Product.ElasticsearchPlugin(ElasticsearchPlugin.AnalysisIcu);

		var artifact = ReleasedVersionResolver.Resolve(product, ElasticVersion.From("9.5.7"), OSPlatform.Linux, "x86_64");

		artifact.DownloadUrl.Should().Be("https://artifacts.elastic.co/downloads/elasticsearch-plugins/analysis-icu/analysis-icu-9.5.7.zip");
	}

	[Test]
	public void ASnapshotIsTheLatestBuildOfItsBranch()
	{
		using var stack = Stack()
			.Pointer("snapshots", "9.6", "9.6.0-SNAPSHOT", "aaaa1111", SnapshotManifest)
			.Manifest(SnapshotManifest, "9.6.0-SNAPSHOT", "aaaa1111");

		var version = ElasticVersion.From("9.6.0-SNAPSHOT");
		var artifact = version.Artifact(Product.Elasticsearch);

		version.ArtifactBuildState.Should().Be(ArtifactBuildState.Snapshot);
		artifact.State.Should().Be(ArtifactBuildState.Snapshot);
		artifact.BuildHash.Should().Be("aaaa1111");
		artifact.LocalFolderName.Should().Be("elasticsearch-9.6.0-SNAPSHOT-build-aaaa1111");
		artifact.DownloadUrl.Should().StartWith("https://snapshots.elastic.co/9.6.0-aaaa1111/downloads/elasticsearch-9.6.0-SNAPSHOT-");
		artifact.ShaUrl.Should().Be(artifact.DownloadUrl + ".sha512");
		artifact.AscUrl.Should().Be(artifact.DownloadUrl + ".asc");
	}

	[Test]
	public void TheSnapshotOfMainIsTheNextMinor()
	{
		const string manifest = "https://snapshots.elastic.co/9.7.0-bbbb2222/manifest-9.7.0-SNAPSHOT.json";
		using var stack = Stack().Pointer("snapshots", "master", "9.7.0-SNAPSHOT", "bbbb2222", manifest).Manifest(manifest, "9.7.0-SNAPSHOT", "bbbb2222");

		var artifact = ElasticVersion.From("9.7.0-SNAPSHOT").Artifact(Product.Elasticsearch);

		artifact.BuildHash.Should().Be("bbbb2222");
		stack.Requests.Should().Contain("GET https://snapshots.elastic.co/latest/9.7.json").And.Contain("GET https://snapshots.elastic.co/latest/master.json");
	}

	[Test]
	public void ASnapshotOfAnotherPatchDoesNotExist()
	{
		using var stack = Stack().Pointer("snapshots", "9.6", "9.6.0-SNAPSHOT", "aaaa1111", SnapshotManifest);

		var version = ElasticVersion.From("9.6.1-SNAPSHOT");
		var act = () => version.Artifact(Product.Elasticsearch);

		act
			.Should()
			.Throw<InvalidOperationException>()
			.WithMessage("*9.6.1-SNAPSHOT is not available as a snapshot*latest snapshot of 9.6 is 9.6.0-SNAPSHOT and the latest of main is none*");
	}

	[Test]
	public void AnUnreleasedVersionIsTheLatestStagingBuildOfItsMinor()
	{
		using var stack = Stack().Pointer("staging", "9.6", "9.6.0", "3b4aea2b", StagingManifest).Manifest(StagingManifest, "9.6.0", "3b4aea2b");

		var version = ElasticVersion.From("9.6.0");
		var artifact = version.Artifact(Product.Elasticsearch);

		version.ArtifactBuildState.Should().Be(ArtifactBuildState.BuildCandidate);
		artifact.State.Should().Be(ArtifactBuildState.BuildCandidate);
		artifact.BuildHash.Should().Be("3b4aea2b");
		artifact.LocalFolderName.Should().Be("elasticsearch-9.6.0-build-3b4aea2b");
		artifact.DownloadUrl.Should().StartWith("https://staging.elastic.co/9.6.0-3b4aea2b/downloads/elasticsearch-9.6.0-");
	}

	[Test]
	public void ABuildCandidateWithAHashNeedsNoPointer()
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b");

		var version = ElasticVersion.From("3b4aea2b:9.6.0");
		var artifact = version.Artifact(Product.Elasticsearch);

		version.ArtifactBuildState.Should().Be(ArtifactBuildState.BuildCandidate);
		artifact.BuildHash.Should().Be("3b4aea2b");
		stack.Requests.Should().Equal($"GET {StagingManifest}");
	}

	[Test]
	public void ABuildCandidateWithoutAManifestFails()
	{
		using var stack = Stack();

		var version = ElasticVersion.From("deadbeef:9.6.0");
		var act = () => version.Artifact(Product.Elasticsearch);

		act.Should().Throw<InvalidOperationException>().WithMessage("*There is no manifest at https://staging.elastic.co/9.6.0-deadbeef/manifest-9.6.0.json*");
	}

	[Test]
	public void AVersionThatIsNeitherReleasedNorStagedIsNowhere()
	{
		using var stack = Stack().Pointer("staging", "9.6", "9.6.0", "3b4aea2b", StagingManifest);

		var version = ElasticVersion.From("9.6.1");
		var act = () => version.Artifact(Product.Elasticsearch);

		act.Should().Throw<InvalidOperationException>().WithMessage("*9.6.1 is not released, and is not the latest staging build of 9.6*hash:version*");
	}

	[Test]
	public void LatestIsTheNextMinorAsASnapshot()
	{
		const string manifest = "https://snapshots.elastic.co/9.7.0-bbbb2222/manifest-9.7.0-SNAPSHOT.json";
		using var stack = Stack().Pointer("snapshots", "master", "9.7.0-SNAPSHOT", "bbbb2222", manifest);

		var version = ElasticVersion.From("latest");

		version.ToString().Should().Be("9.7.0-SNAPSHOT");
		version.ArtifactBuildState.Should().Be(ArtifactBuildState.Snapshot);
	}

	[Test]
	public void LatestIsReleasedWhenItIsReleased()
	{
		using var stack = Stack().Released("9.7.0");

		var version = ElasticVersion.From("latest");

		version.ToString().Should().Be("9.7.0");
		version.ArtifactBuildState.Should().Be(ArtifactBuildState.Released);
	}

	[Test]
	public void LatestOfAMajorIsItsHighestVersionInTheFirstStateItIsIn()
	{
		using var stack = Stack().Pointer("staging", "8.19", "8.19.27", "cccc3333", "https://staging.elastic.co/8.19.27-cccc3333/manifest-8.19.27.json");

		var version = ElasticVersion.From("latest-8");

		version.ToString().Should().Be("8.19.27");
		version.ArtifactBuildState.Should().Be(ArtifactBuildState.BuildCandidate);
	}

	[Test]
	public void LatestOfAMajorThatIsNotBuiltFails()
	{
		using var stack = Stack();

		var act = () => ElasticVersion.From("latest-3");

		act.Should().Throw<InvalidOperationException>().WithMessage("*No branch of Elasticsearch 3*");
	}

	[Test]
	[Arguments("linux", "x86_64", "elasticsearch-9.6.0-linux-x86_64.tar.gz")]
	[Arguments("linux", "aarch64", "elasticsearch-9.6.0-linux-aarch64.tar.gz")]
	[Arguments("darwin", "aarch64", "elasticsearch-9.6.0-darwin-aarch64.tar.gz")]
	[Arguments("darwin", "x86_64", "elasticsearch-9.6.0-darwin-x86_64.tar.gz")]
	[Arguments("windows", "x86_64", "elasticsearch-9.6.0-windows-x86_64.zip")]
	public void TheArchiveIsThePlatformsAndTheArchitectures(string os, string architecture, string file)
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b");

		var artifact = StagingVersionResolver.Resolve(Product.Elasticsearch, ElasticVersion.From("9.6.0"), "3b4aea2b", Platform(os), architecture);

		artifact.Archive.Should().Be(file);
	}

	[Test]
	public void AnArchiveThatIsNotShippedFailsWithWhatIs()
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b", false);

		var act = () => StagingVersionResolver.Resolve(Product.Elasticsearch, ElasticVersion.From("9.6.0"), "3b4aea2b", OSPlatform.OSX, "x86_64");

		act
			.Should()
			.Throw<InvalidOperationException>()
			.WithMessage("*No package for elasticsearch for darwin-x86_64*It has:*elasticsearch-9.6.0-darwin-aarch64.tar.gz*");
	}

	[Test]
	public void APluginIsAPluginOfTheElasticsearchProject()
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b");
		var product = Product.ElasticsearchPlugin(ElasticsearchPlugin.AnalysisIcu);

		var artifact = StagingVersionResolver.Resolve(product, ElasticVersion.From("9.6.0"), "3b4aea2b", OSPlatform.Linux, "x86_64");

		artifact.Archive.Should().Be("analysis-icu-9.6.0.zip");
		artifact.DownloadUrl.Should().Be("https://staging.elastic.co/9.6.0-3b4aea2b/downloads/analysis-icu-9.6.0.zip");
	}

	[Test]
	public void APluginThatTheBuildDoesNotHaveFails()
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b");
		var product = Product.ElasticsearchPlugin(ElasticsearchPlugin.AnalysisKuromoji);

		var act = () => StagingVersionResolver.Resolve(product, ElasticVersion.From("9.6.0"), "3b4aea2b", OSPlatform.Linux, "x86_64");

		act.Should().Throw<InvalidOperationException>().WithMessage("*No package for the analysis-kuromoji plugin*");
	}

	[Test]
	public void APackageWithAPluginsNameThatIsNotAPluginIsNotThePlugin()
	{
		const string manifest =
			"""{"version":"9.6.0","build_id":"9.6.0-3b4aea2b","projects":{"elasticsearch":{"packages":{"analysis-icu-9.6.0.zip":{"url":"https://staging.elastic.co/x/analysis-icu-9.6.0.zip","type":"zip"}}}}}""";
		using var stack = Stack().Document(StagingManifest, manifest);
		var product = Product.ElasticsearchPlugin(ElasticsearchPlugin.AnalysisIcu);

		var act = () => StagingVersionResolver.Resolve(product, ElasticVersion.From("9.6.0"), "3b4aea2b", OSPlatform.Linux, "x86_64");

		act.Should().Throw<InvalidOperationException>().WithMessage("*No package for the analysis-icu plugin*");
	}

	[Test]
	public void AProductWithoutPackagesInTheBuildFails()
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b");

		var act = () => StagingVersionResolver.Resolve(Product.Kibana, ElasticVersion.From("9.6.0"), "3b4aea2b", OSPlatform.Linux, "x86_64");

		act.Should().Throw<InvalidOperationException>().WithMessage("*No package for kibana for linux-x86_64*");
	}

	[Test]
	public void TheArtifactIsThePackageOfThisMachine()
	{
		using var stack = Stack().Manifest(StagingManifest, "9.6.0", "3b4aea2b");

		var artifact = ElasticVersion.From("3b4aea2b:9.6.0").Artifact(Product.Elasticsearch);

		artifact.DownloadUrl.Should().Contain($"-{OsMonikers.CurrentPlatformPackageSuffix()}.");
	}

	[Test]
	public void TheBuildHashIsWhatFollowsTheVersionInTheBuildId()
	{
		ApiResolver.BuildHash("9.6.0-3b4aea2b", ElasticVersion.From("9.6.0")).Should().Be("3b4aea2b");
		ApiResolver.BuildHash("3b4aea2b", ElasticVersion.From("9.6.0")).Should().Be("3b4aea2b");
	}

	private static OSPlatform Platform(string os) => os switch
	{
		"linux" => OSPlatform.Linux,
		"darwin" => OSPlatform.OSX,
		_ => OSPlatform.Windows
	};
}
