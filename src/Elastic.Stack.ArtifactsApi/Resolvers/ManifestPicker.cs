// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Linq;
using System.Runtime.InteropServices;
using Elastic.Stack.ArtifactsApi.Platform;
using Elastic.Stack.ArtifactsApi.Products;

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>Finds the package of a product in the manifest of a build.</summary>
internal static class ManifestPicker
{
	/// <summary>The project of the manifest a product is in. A plugin ships with Elasticsearch.</summary>
	public static string ProjectOf(Product product) => product.SubProduct is ElasticsearchPlugin ? "elasticsearch" : product.ProductName;

	/// <summary>The artifact of a product in the manifest at the url.</summary>
	public static Artifact Resolve(
		Product product,
		SemanticVersioning.Version version,
		string manifestUrl,
		string buildHash,
		ArtifactBuildState state,
		OSPlatform os,
		string architecture
	)
	{
		var manifest = ApiResolver.Manifest(manifestUrl, ProjectOf(product)) ?? throw new InvalidOperationException($"There is no manifest at {manifestUrl}");
		var package = Pick(manifest, product, os, architecture);
		return new Artifact(product, version, package, state, buildHash);
	}

	/// <summary>
	///     The archive of the platform (a `tar` or a `zip`, without a classifier such as a docker image) or, for a plugin, the plugin. Fails with what the
	///     manifest does have when there is none, such as a macOS on Intel archive of a version that no longer ships one.
	/// </summary>
	public static SearchPackage Pick(StackManifest manifest, Product product, OSPlatform os, string architecture)
	{
		var packages = manifest.Packages.AsEnumerable();
		string describe;

		if (product.SubProduct is ElasticsearchPlugin)
		{
			var file = $"{product.SubProduct.SubProductName}-{manifest.Version}.zip";
			describe = $"the {product.SubProduct.SubProductName} plugin";
			packages = packages.Where(p => p.Value.Type == "plugin" && string.Equals(p.Key, file, StringComparison.OrdinalIgnoreCase));
		}
		else
		{
			var type = os == OSPlatform.Windows ? "zip" : "tar";
			var moniker = OsMonikers.From(os);
			describe = $"{product.Moniker} for {moniker}-{architecture}";
			var prefix = $"{product.Moniker}-{manifest.Version}-";
			packages = packages.Where(
				p => p.Value.Type == type && p.Value.Classifier == null && p.Value.OperatingSystem != null && p
					.Value
					.OperatingSystem
					.Contains(moniker) && string.Equals(p.Value.Architecture, architecture, StringComparison.OrdinalIgnoreCase) && p.Key.StartsWith(
					prefix,
					StringComparison.OrdinalIgnoreCase
				)
			);
		}

		var found = packages.Select(p => p.Value).FirstOrDefault();
		if (found != null)
			return found;

		var available = string.Join(
			", ",
			manifest
				.Packages
				.Where(p => p.Value.Type != "docker" && p.Value.Type != "deb" && p.Value.Type != "rpm")
				.Select(p => p.Key)
				.OrderBy(k => k, StringComparer.Ordinal)
				.Take(25)
		);
		throw new InvalidOperationException($"No package for {describe} in {manifest.Url}. It has: {available}");
	}
}
