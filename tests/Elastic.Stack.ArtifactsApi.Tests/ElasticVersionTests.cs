// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using AwesomeAssertions;
using Elastic.Stack.ArtifactsApi;

namespace Elastic.Stack.ArtifactsApi.Tests;

/// <summary>
///     Versions that resolve without a request: a version that ends in -SNAPSHOT is a snapshot without asking anyone, and
///     <see cref="ElasticVersion.InRange(string)" /> is a comparison. Anything else asks the network which state a version is in.
/// </summary>
public class ElasticVersionTests
{
	[Test]
	public void SnapshotSuffixIsASnapshot()
	{
		var version = ElasticVersion.From("9.6.0-SNAPSHOT");

		version.ArtifactBuildState.Should().Be(ArtifactBuildState.Snapshot);
		version.Major.Should().Be(9);
		version.Minor.Should().Be(6);
		version.Patch.Should().Be(0);
	}

	[Test]
	public void SnapshotSuffixIsNotCaseSensitive()
	{
		var version = ElasticVersion.From("9.6.0-snapshot");

		version.ArtifactBuildState.Should().Be(ArtifactBuildState.Snapshot);
	}

	[Test]
	[Arguments(null)]
	[Arguments("")]
	[Arguments("  ")]
	public void NothingIsNoVersion(string value) => ElasticVersion.From(value).Should().BeNull();

	[Test]
	[Arguments(">=9.0.0", true)]
	[Arguments(">=9.6.0", true)]
	[Arguments("<9.6.0", false)]
	[Arguments("<9.7.0", true)]
	[Arguments("<5.0.0", false)]
	[Arguments("8.x", false)]
	[Arguments("9.x", true)]
	public void SnapshotIsInRangeByItsWholeVersion(string range, bool expected) => ElasticVersion.From("9.6.0-SNAPSHOT").InRange(range).Should().Be(expected);

	[Test]
	public void SnapshotsCompareByVersion()
	{
		var older = ElasticVersion.From("9.5.0-SNAPSHOT");
		var newer = ElasticVersion.From("9.6.0-SNAPSHOT");

		(older < newer).Should().BeTrue();
		(newer > older).Should().BeTrue();
		older.CompareTo(newer).Should().BeNegative();
	}
}
