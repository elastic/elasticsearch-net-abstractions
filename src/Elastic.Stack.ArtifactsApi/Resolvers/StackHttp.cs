// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
#if !NETFRAMEWORK
using System.Security.Authentication;
#endif

namespace Elastic.Stack.ArtifactsApi.Resolvers;

/// <summary>
///     The requests this package makes: JSON documents (the branches, the latest pointers, the manifests) and a HEAD request on a download.
///     What a request returned is kept for the life of the process.
/// </summary>
internal static class StackHttp
{
	private static readonly ConcurrentDictionary<string, string> Documents = new();
	private static readonly ConcurrentDictionary<string, bool> Heads = new();

#if NETFRAMEWORK
	static StackHttp() =>
		ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol
											   & ~SecurityProtocolType.Ssl3
											   & ~SecurityProtocolType.Tls
											   & ~SecurityProtocolType.Tls11;
#endif

	/// <summary>The client every request goes through. Tests put one with a fake handler here.</summary>
	internal static HttpClient Client { get; set; } = CreateClient();

	private static HttpClient CreateClient() =>
#if NETFRAMEWORK
		new();
#else
		// SslProtocols is only available in .NET Framework 4.7.2 and above
		new(new HttpClientHandler
		{
			SslProtocols = SslProtocols.Tls12
		});
#endif

	/// <summary>The body of a document, or null when it does not exist (404). Any other failure throws.</summary>
	public static string GetStringOrNull(string url)
	{
		if (Documents.TryGetValue(url, out var cached))
			return cached;

		using var response = Client.GetAsync(url).GetAwaiter().GetResult();
		if (response.StatusCode == HttpStatusCode.NotFound)
			return Documents.GetOrAdd(url, (string)null);

		response.EnsureSuccessStatusCode();
		var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
		return Documents.GetOrAdd(url, body);
	}

	/// <summary>Whether a HEAD request on the url succeeds.</summary>
	public static bool Exists(string url)
	{
		if (Heads.TryGetValue(url, out var exists))
			return exists;

		using var request = new HttpRequestMessage(HttpMethod.Head, url);
		using var response = Client.SendAsync(request).GetAwaiter().GetResult();
		return Heads.GetOrAdd(url, response.IsSuccessStatusCode);
	}

	/// <summary>Forget what the requests returned.</summary>
	internal static void Reset()
	{
		Documents.Clear();
		Heads.Clear();
	}
}
