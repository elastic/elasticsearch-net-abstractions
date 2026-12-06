// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Elastic.Stack.ArtifactsApi.Resolvers;

namespace Elastic.Stack.ArtifactsApi.Tests;

/// <summary>
///     The servers the resolvers talk to, as documents in memory: what is not registered is a 404, as it is on the real servers. Every request is
///     recorded. The resolvers keep what they fetched for the life of the process, so a stack resets that, and puts the real client back on dispose.
///     Tests that use one share that state and do not run in parallel.
/// </summary>
internal sealed class FakeStack : IDisposable
{
	private readonly HttpClient _previous = StackHttp.Client;
	private readonly Dictionary<string, string> _documents = new();
	private readonly HashSet<string> _downloads = new();

	public FakeStack()
	{
		StackHttp.Client = new HttpClient(new Handler(this));
		StackHttp.Reset();
	}

	/// <summary>`METHOD url` of every request, in order</summary>
	public List<string> Requests { get; } = [];

	public void Dispose()
	{
		StackHttp.Client = _previous;
		StackHttp.Reset();
	}

	public FakeStack Document(string url, string body)
	{
		_documents[url] = body;
		return this;
	}

	/// <summary>A download that exists: a HEAD request on it succeeds</summary>
	public FakeStack Download(string url)
	{
		_downloads.Add(url);
		return this;
	}

	public FakeStack Branches(params (string branch, string version)[] branches)
	{
		var entries = string.Join(",", branches.Select(b => $$"""{"branch":"{{b.branch}}","version":"{{b.version}}"}"""));
		return Document("https://raw.githubusercontent.com/elastic/elasticsearch/main/branches.json", $$"""{"branches":[{{entries}}]}""");
	}

	/// <summary>A released Elasticsearch: the Linux archive is the one that is asked for</summary>
	public FakeStack Released(string version) => Download($"https://artifacts.elastic.co/downloads/elasticsearch/elasticsearch-{version}-linux-x86_64.tar.gz");

	/// <summary>
	///     `latest/{branch}.json` of a host, pointing at a manifest of the build. A snapshot's version has the suffix, its build id does not:
	///     `9.6.0-SNAPSHOT` and `9.6.0-38a2f088`.
	/// </summary>
	public FakeStack Pointer(string host, string branch, string version, string buildHash, string manifestUrl) =>
		Document(
			$"https://{host}.elastic.co/latest/{branch}.json",
			$$"""{"version":"{{version}}","build_id":"{{version.Replace("-SNAPSHOT", "")}}-{{buildHash}}","manifest_url":"{{manifestUrl}}"}"""
		);

	/// <summary>The manifest of a build, with the packages of Elasticsearch (and no packages of Kibana, which a manifest holds as `[]`)</summary>
	public FakeStack Manifest(string url, string version, string buildHash, bool darwinIntel = true)
	{
		var baseUrl = url.Substring(0, url.LastIndexOf('/'));

		string Package(string file, string type, string architecture, string os, string classifier = null)
		{
			var arch = architecture == null ? string.Empty : $$""","architecture":"{{architecture}}" """.Trim();
			var oses = os == null ? string.Empty : $$""","os":["{{os}}"]""";
			var cls = classifier == null ? string.Empty : $$""","classifier":"{{classifier}}" """.Trim();
			return $$"""
					 "{{file}}":{"url":"{{baseUrl}}/downloads/{{file}}","sha_url":"{{baseUrl}}/downloads/{{file}}.sha512","asc_url":"{{baseUrl}}/downloads/{{file}}.asc","type":"{{type}}"{{arch}}{{oses}}{{cls}}}
					 """;
		}

		var packages = new List<string>
		{
			// a variant of the Linux archive comes first: it is not the archive, as it has a classifier
			Package($"elasticsearch-{version}-no-jdk-linux-x86_64.tar.gz", "tar", "x86_64", "linux", "no-jdk"),
			Package($"elasticsearch-{version}-linux-x86_64.tar.gz", "tar", "x86_64", "linux"),
			Package($"elasticsearch-{version}-linux-aarch64.tar.gz", "tar", "aarch64", "linux"),
			Package($"elasticsearch-{version}-darwin-aarch64.tar.gz", "tar", "aarch64", "darwin"),
			Package($"elasticsearch-{version}-windows-x86_64.zip", "zip", "x86_64", "windows"),
			Package($"elasticsearch-{version}-amd64.deb", "deb", "x86_64", "linux"),
			Package($"elasticsearch-{version}-docker-image-linux-amd64.tar.gz", "docker", "x86_64", "linux"),
			Package($"analysis-icu-{version}.zip", "plugin", null, null),
			Package($"repository-s3-{version}.zip", "plugin", null, null)
		};
		if (darwinIntel)
			packages.Add(Package($"elasticsearch-{version}-darwin-x86_64.tar.gz", "tar", "x86_64", "darwin"));

		var project = "{\"packages\":{" + string.Join(",", packages) + "}}";
		return Document(
			url,
			$$"""{"version":"{{version}}","build_id":"{{version}}-{{buildHash}}","projects":{"elasticsearch":""" + project + ""","kibana":{"packages":[]}}}"""
		);
	}

	private sealed class Handler(FakeStack stack) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			var url = request.RequestUri!.AbsoluteUri;
			stack.Requests.Add($"{request.Method} {url}");

			if (request.Method == HttpMethod.Head)
				return Task.FromResult(new HttpResponseMessage(stack._downloads.Contains(url) ? HttpStatusCode.OK : HttpStatusCode.NotFound));

			return Task.FromResult(
				stack._documents.TryGetValue(url, out var body)
					? new HttpResponseMessage(HttpStatusCode.OK)
					{
						Content = new StringContent(body, Encoding.UTF8, "application/json")
					}
					: new HttpResponseMessage(HttpStatusCode.NotFound)
			);
		}
	}
}
