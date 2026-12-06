// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System.Runtime.InteropServices;
using Elastic.Stack.ArtifactsApi.Platform;
using Elastic.Stack.ArtifactsApi.Products;
using SemanticVersioning;

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>A released version is on artifacts.elastic.co, where no manifest lists it, so its url is built from the platform.</summary>
internal static class ReleasedVersionResolver
{
	//https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-7.1.0-linux-x86_64.tar.gz
	//https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-9.5.7-darwin-aarch64.tar.gz
	public static Artifact Resolve(Product product, Version version, OSPlatform os, string architecture)
	{
		var extension = product.PlatformDependent ? OsMonikers.ArchiveExtension(os) : "zip";
		var archive = product.PlatformDependent && version > product.PlatformSuffixAfter
			? $"{product.Moniker}-{version}-{OsMonikers.PackageSuffix(os, architecture)}.{extension}"
			: $"{product.Moniker}-{version}.{extension}";

		var downloadUrl = $"{ApiResolver.DownloadsUrl}/{product}/{archive}";
		return new Artifact(product, version, downloadUrl, ArtifactBuildState.Released, null);
	}
}
