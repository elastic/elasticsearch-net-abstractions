// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Elastic.Stack.ArtifactsApi.Products;
using Version = SemanticVersioning.Version;

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>A snapshot is the latest build of a branch on snapshots.elastic.co.</summary>
public static class SnapshotApiResolver
{
	/// <summary>
	///     The versions of the branches that are built, each as a version and as a snapshot. It is not the list of every version that exists: there is no such list anymore.
	/// </summary>
	[Obsolete("Resolve a version with ElasticVersion.From instead. This lists the versions of the branches that are built, not every version.")]
	public static readonly Lazy<IReadOnlyCollection<Version>> AvailableVersions = new(LoadVersions, LazyThreadSafetyMode.ExecutionAndPublication);

	// https://snapshots.elastic.co/latest/9.6.json
	internal static Artifact Resolve(Product product, Version version, OSPlatform os, string architecture)
	{
		var pointer = ApiResolver.SnapshotPointer(version);
		var buildHash = ApiResolver.BuildHash(pointer.BuildId, version);
		return ManifestPicker.Resolve(product, version, pointer.ManifestUrl, buildHash, ArtifactBuildState.Snapshot, os, architecture);
	}

	private static IReadOnlyCollection<Version> LoadVersions() =>
		ApiResolver
			.Branches()
			.Select(b => b.Version)
			.OrderBy(v => v)
			.SelectMany(
				v =>
					new[]
					{
						v,
						new Version($"{v}-SNAPSHOT")
					}
			)
			.ToList();
}
