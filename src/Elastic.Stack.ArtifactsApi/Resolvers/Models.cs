// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>https://raw.githubusercontent.com/elastic/elasticsearch/main/branches.json: the branches that are built and the next version on each</summary>
internal sealed class BranchesResponse
{
	[JsonPropertyName("branches")]
	public List<BranchEntry> Branches { get; set; }
}

internal sealed class BranchEntry
{
	[JsonPropertyName("branch")]
	public string Branch { get; set; }

	[JsonPropertyName("version")]
	public string Version { get; set; }
}

/// <summary>https://{staging|snapshots}.elastic.co/latest/{branch}.json: the latest build of a branch and where its manifest is</summary>
internal sealed class LatestPointer
{
	[JsonPropertyName("version")]
	public string Version { get; set; }

	[JsonPropertyName("build_id")]
	public string BuildId { get; set; }

	[JsonPropertyName("manifest_url")]
	public string ManifestUrl { get; set; }
}

/// <summary>A package in a manifest: `projects.{project}.packages.{file name}`</summary>
internal sealed class SearchPackage
{
	[JsonPropertyName("url")]
	public string DownloadUrl { get; set; }

	[JsonPropertyName("sha_url")]
	public string ShaUrl { get; set; }

	[JsonPropertyName("asc_url")]
	public string AscUrl { get; set; }

	[JsonPropertyName("type")]
	public string Type { get; set; }

	[JsonPropertyName("architecture")]
	public string Architecture { get; set; }

	[JsonPropertyName("os")]
	public string[] OperatingSystem { get; set; }

	[JsonPropertyName("classifier")]
	public string Classifier { get; set; }
}

[JsonSerializable(typeof(BranchesResponse))]
[JsonSerializable(typeof(LatestPointer))]
[JsonSerializable(typeof(SearchPackage))]
internal sealed partial class ApiResolverSerializerContext : JsonSerializerContext;
