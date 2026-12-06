// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Runtime.InteropServices;
using Elastic.Stack.ArtifactsApi.Products;
using Version = SemanticVersioning.Version;

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>A build candidate is a staging build: its manifest is next to its packages.</summary>
internal static class StagingVersionResolver
{
	// https://staging.elastic.co/9.6.0-3b4aea2b/manifest-9.6.0.json
	// https://staging.elastic.co/latest/9.6.json
	public static Artifact Resolve(Product product, Version version, string buildHash, OSPlatform os, string architecture)
	{
		string manifestUrl;
		if (string.IsNullOrWhiteSpace(buildHash))
		{
			// no hash was given: the version has to be the latest staging build of its minor
			var pointer = ApiResolver.StagingPointer(version) ??
				throw new InvalidOperationException(
					$"{version} is not released, and is not the latest staging build of {version.Major}.{version.Minor} either. " +
						"Give the hash of the build you want as `hash:version`"
				);
			buildHash = ApiResolver.BuildHash(pointer.BuildId, version);
			manifestUrl = pointer.ManifestUrl;
		}
		else
			manifestUrl = $"{ApiResolver.StagingUrl}/{version}-{buildHash}/manifest-{version}.json";

		return ManifestPicker.Resolve(product, version, manifestUrl, buildHash, ArtifactBuildState.BuildCandidate, os, architecture);
	}
}
