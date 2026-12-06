// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Collections.Concurrent;
using Elastic.Stack.ArtifactsApi.Platform;
using Elastic.Stack.ArtifactsApi.Products;
using Elastic.Stack.ArtifactsApi.Resolvers;
using Version = SemanticVersioning.Version;

namespace Elastic.Stack.ArtifactsApi;

public class ElasticVersion : Version, IComparable<string>
{
	private readonly ConcurrentDictionary<string, Artifact> _resolved = new();
	private readonly Lazy<ArtifactBuildState> _state;

	protected ElasticVersion(string version, ArtifactBuildState state, string buildHash = null) : base(version)
	{
		_state = new Lazy<ArtifactBuildState>(() => state);
		BuildHash = buildHash;
	}

	/// <summary>
	///     The state of a version that nobody gave the state of. It is found out when it is asked for, so converting a string to a version, or comparing
	///     one, does not send a request.
	/// </summary>
	private ElasticVersion(string version, Func<ArtifactBuildState> state) : base(version) => _state = new Lazy<ArtifactBuildState>(state);

	public ArtifactBuildState ArtifactBuildState => _state.Value;
	private string BuildHash { get; }

	public int CompareTo(string other)
	{
		var v = (ElasticVersion)other;
		return CompareTo(v);
	}

	/// <summary>
	///     The artifact of a product for the platform and architecture this runs on. Throws when the version has none: a snapshot is the latest build of a
	///     branch, so only the latest patch of one exists, and a version that is neither released nor a staging build is nowhere.
	/// </summary>
	public Artifact Artifact(Product product)
	{
		var cacheKey = product.ToString();
		if (_resolved.TryGetValue(cacheKey, out var artifact) && artifact != null)
			return artifact;

		var platform = OsMonikers.CurrentPlatform();
		var architecture = OsMonikers.CurrentArchitecture();
		switch (ArtifactBuildState)
		{
			case ArtifactBuildState.Released:
				artifact = ReleasedVersionResolver.Resolve(product, this, platform, architecture);
				break;
			case ArtifactBuildState.Snapshot:
				artifact = SnapshotApiResolver.Resolve(product, this, platform, architecture);
				break;
			case ArtifactBuildState.BuildCandidate:
				artifact = StagingVersionResolver.Resolve(product, this, BuildHash, platform, architecture);
				break;
			default:
				throw new ArgumentOutOfRangeException(nameof(ArtifactBuildState), $"{ArtifactBuildState} not expected here");
		}

		_resolved.TryAdd(cacheKey, artifact);

		return artifact;
	}


	/// <summary>
	///     Resolves an Elasticsearch version using either (version | version-snapshot | 'latest' | 'latest-MAJORVERSION' | 'hash:version')
	/// </summary>
	public static ElasticVersion From(string managedVersionString)
	{
		if (string.IsNullOrWhiteSpace(managedVersionString))
			return null;

		switch (managedVersionString)
		{
			case { } when managedVersionString.StartsWith("latest-", StringComparison.OrdinalIgnoreCase):
				return From(ApiResolver.Latest(int.Parse(managedVersionString.Substring("latest-".Length))));
			case { } when managedVersionString.EndsWith("-snapshot", StringComparison.OrdinalIgnoreCase):
				return new ElasticVersion(managedVersionString, ArtifactBuildState.Snapshot);
			case { } when TryParseBuildCandidate(managedVersionString, out var version, out var buildHash):
				return new ElasticVersion(version, ArtifactBuildState.BuildCandidate, buildHash);
			case "latest":
				return From(ApiResolver.Latest(null));
			default:
				return new ElasticVersion(managedVersionString, () => StateOf(managedVersionString));
		}
	}

	private static ElasticVersion From(ResolvedVersion resolved) => new(resolved.Version, resolved.State, resolved.BuildHash);

	private static ArtifactBuildState StateOf(string version) =>
		ApiResolver.IsReleasedVersion(version)
			? ArtifactBuildState.Released
			// When the version is not yet released but contains the alpha label, we treat it in the same way as snapshots so it is resolved correctly
			: version.IndexOf("-alpha", StringComparison.OrdinalIgnoreCase) >= 0 ? ArtifactBuildState.Snapshot : ArtifactBuildState.BuildCandidate;

	internal static bool TryParseBuildCandidate(string passedVersion, out string version, out string gitHash)
	{
		version = null;
		gitHash = null;
		var tokens = passedVersion.Split(':');
		if (tokens.Length < 2)
			return false;
		version = tokens[1].Trim();
		gitHash = tokens[0].Trim();
		return true;
	}

	public bool InRange(string range)
	{
		var versionRange = new SemanticVersioning.Range(range);
		return InRange(versionRange);
	}

	public bool InRange(SemanticVersioning.Range versionRange)
	{
		var satisfied = versionRange.IsSatisfied(this);
		if (satisfied)
			return true;

		//Semver can only match snapshot version with ranges on the same major and minor
		//anything else fails but we want to know e.g 2.4.5-SNAPSHOT satisfied by <5.0.0;
		var wholeVersion = $"{Major}.{Minor}.{Patch}";
		return versionRange.IsSatisfied(wholeVersion);
	}


	public static implicit operator ElasticVersion(string version) => From(version);

	public static bool operator <(ElasticVersion first, string second) => first < (ElasticVersion)second;
	public static bool operator >(ElasticVersion first, string second) => first > (ElasticVersion)second;

	public static bool operator <(string first, ElasticVersion second) => (ElasticVersion)first < second;
	public static bool operator >(string first, ElasticVersion second) => (ElasticVersion)first > second;

	public static bool operator <=(ElasticVersion first, string second) => first <= (ElasticVersion)second;
	public static bool operator >=(ElasticVersion first, string second) => first >= (ElasticVersion)second;

	public static bool operator <=(string first, ElasticVersion second) => (ElasticVersion)first <= second;
	public static bool operator >=(string first, ElasticVersion second) => (ElasticVersion)first >= second;

	public static bool operator ==(ElasticVersion first, string second) => first == (ElasticVersion)second;
	public static bool operator !=(ElasticVersion first, string second) => first != (ElasticVersion)second;


	public static bool operator ==(string first, ElasticVersion second) => (ElasticVersion)first == second;
	public static bool operator !=(string first, ElasticVersion second) => (ElasticVersion)first != second;

	// ReSharper disable once UnusedMember.Local
	private bool Equals(ElasticVersion other) => base.Equals(other);
	public override bool Equals(object obj) => base.Equals(obj);

	public override int GetHashCode() => base.GetHashCode();
}
