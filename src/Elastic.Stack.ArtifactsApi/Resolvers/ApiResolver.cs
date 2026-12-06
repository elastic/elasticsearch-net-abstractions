// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Version = SemanticVersioning.Version;

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>
///     Where the stack's builds are found, without artifacts-api.elastic.co:
///     <list type="bullet">
///         <item>the branches Elasticsearch builds, from its branches.json on GitHub</item>
///         <item>`latest/{branch}.json` on snapshots.elastic.co and staging.elastic.co: the latest build of a branch and its manifest</item>
///         <item>the manifest of a build: every package of every product in it</item>
///         <item>artifacts.elastic.co/downloads: the released versions, which no manifest lists</item>
///     </list>
/// </summary>
internal static class ApiResolver
{
	private const string BranchesUrl = "https://raw.githubusercontent.com/elastic/elasticsearch/main/branches.json";
	internal const string DownloadsUrl = "https://artifacts.elastic.co/downloads";
	internal const string StagingUrl = "https://staging.elastic.co";
	internal const string SnapshotsUrl = "https://snapshots.elastic.co";

	/// <summary>The branches Elasticsearch builds, and the next version of each. `main` is the next minor.</summary>
	public static IReadOnlyList<BranchVersion> Branches()
	{
		var json = StackHttp.GetStringOrNull(BranchesUrl) ?? throw new InvalidOperationException($"Can not read the Elasticsearch branches from {BranchesUrl}");
		var response = JsonSerializer.Deserialize(json, ApiResolverSerializerContext.Default.BranchesResponse);
		var branches = response?.Branches?.Where(b => b?.Branch != null && Version.TryParse(b.Version, out _))
			.Select(b => new BranchVersion(b.Branch, new Version(b.Version)))
			.ToList();
		if (branches == null || branches.Count == 0)
			throw new InvalidOperationException($"{BranchesUrl} lists no branches");
		return branches;
	}

	/// <summary>
	///     Whether the version is released: a released Elasticsearch has a download on artifacts.elastic.co. The Linux archive is asked for
	///     because every release has one, whatever platform this runs on.
	/// </summary>
	public static bool IsReleasedVersion(string version)
	{
		var suffix = Version.TryParse(version, out var v) && v.Major < 7 ? string.Empty : "-linux-x86_64";
		return StackHttp.Exists($"{DownloadsUrl}/elasticsearch/elasticsearch-{version}{suffix}.tar.gz");
	}

	/// <summary>The latest build of a branch on a host, or null when the host has none for it. `branch` is `9.6`, or `master` for the next minor.</summary>
	public static LatestPointer Pointer(string host, string branch)
	{
		var json = StackHttp.GetStringOrNull($"{host}/latest/{branch}.json");
		return json == null ? null : JsonSerializer.Deserialize(json, ApiResolverSerializerContext.Default.LatestPointer);
	}

	/// <summary>The latest staging build of the version's minor, when that build is the version. A staging build of another patch is not it.</summary>
	public static LatestPointer StagingPointer(Version version)
	{
		var pointer = Pointer(StagingUrl, $"{version.Major}.{version.Minor}");
		return Is(pointer, version.ToString()) ? pointer : null;
	}

	/// <summary>
	///     The latest snapshot build of the version's minor, or of main, when that build is the version. Snapshots hold the latest build of a branch,
	///     not every one, so a snapshot of an older patch does not exist.
	/// </summary>
	public static LatestPointer SnapshotPointer(Version version)
	{
		var wanted = version.ToString();
		var minor = Pointer(SnapshotsUrl, $"{version.Major}.{version.Minor}");
		if (Is(minor, wanted))
			return minor;

		var main = Pointer(SnapshotsUrl, "master");
		if (Is(main, wanted))
			return main;

		throw new InvalidOperationException(
			$"{wanted} is not available as a snapshot: the latest snapshot of {version.Major}.{version.Minor} is {minor?.Version ?? "none"} " +
				$"and the latest of main is {main?.Version ?? "none"}"
		);
	}

	/// <summary>The packages of one product in a manifest, or null when there is no manifest at the url.</summary>
	public static StackManifest Manifest(string manifestUrl, string project)
	{
		var json = StackHttp.GetStringOrNull(manifestUrl);
		if (json == null)
			return null;

		using var document = JsonDocument.Parse(json);
		var root = document.RootElement;
		var version = root.GetProperty("version").GetString();
		var buildId = root.GetProperty("build_id").GetString();
		var packages = new Dictionary<string, SearchPackage>(StringComparer.OrdinalIgnoreCase);

		// a product without packages has `[]` where the others have an object
		if (
			root.TryGetProperty("projects", out var projects) && projects.TryGetProperty(project, out var p) && p.TryGetProperty(
				"packages",
				out var list
			) && list.ValueKind == JsonValueKind.Object
		)
		{
			foreach (var package in list.EnumerateObject())
				packages[package.Name] = JsonSerializer.Deserialize(package.Value, ApiResolverSerializerContext.Default.SearchPackage);
		}

		return new StackManifest(manifestUrl, version, buildId, packages);
	}

	/// <summary>The build hash of a build id: `9.6.0-3b4aea2b` is `3b4aea2b`.</summary>
	public static string BuildHash(string buildId, Version version)
	{
		var prefix = $"{version.Major}.{version.Minor}.{version.Patch}-";
		return buildId != null && buildId.StartsWith(prefix, StringComparison.Ordinal) ? buildId.Substring(prefix.Length) : buildId;
	}

	/// <summary>
	///     What `latest` and `latest-MAJOR` are: the highest version of the branches (of the major), in the first state it exists in: released, a
	///     staging build, or a snapshot.
	/// </summary>
	public static ResolvedVersion Latest(int? major)
	{
		var branch = Branches().Where(b => major == null || b.Version.Major == major).OrderByDescending(b => b.Version).FirstOrDefault() ??
			throw new InvalidOperationException($"No branch of Elasticsearch {major} is built");
		var version = branch.Version;
		var plain = version.ToString();

		if (IsReleasedVersion(plain))
			return new ResolvedVersion(plain, ArtifactBuildState.Released, null);

		var staging = StagingPointer(version);
		if (staging != null)
			return new ResolvedVersion(plain, ArtifactBuildState.BuildCandidate, BuildHash(staging.BuildId, version));

		var snapshot = new Version($"{plain}-SNAPSHOT");
		var pointer = SnapshotPointer(snapshot);
		return new ResolvedVersion(snapshot.ToString(), ArtifactBuildState.Snapshot, BuildHash(pointer.BuildId, version));
	}

	private static bool Is(LatestPointer pointer, string version) =>
		pointer != null && string.Equals(pointer.Version, version, StringComparison.OrdinalIgnoreCase);
}

internal sealed class BranchVersion
{
	public BranchVersion(string branch, Version version)
	{
		Branch = branch;
		Version = version;
	}

	public string Branch { get; }
	public Version Version { get; }
}

internal sealed class ResolvedVersion
{
	public ResolvedVersion(string version, ArtifactBuildState state, string buildHash)
	{
		Version = version;
		State = state;
		BuildHash = buildHash;
	}

	public string Version { get; }
	public ArtifactBuildState State { get; }
	public string BuildHash { get; }
}

/// <summary>The version and build of a manifest, and the packages of one product in it.</summary>
internal sealed class StackManifest
{
	public StackManifest(string url, string version, string buildId, IReadOnlyDictionary<string, SearchPackage> packages)
	{
		Url = url;
		Version = version;
		BuildId = buildId;
		Packages = packages;
	}

	public string Url { get; }
	public string Version { get; }
	public string BuildId { get; }
	public IReadOnlyDictionary<string, SearchPackage> Packages { get; }
}
