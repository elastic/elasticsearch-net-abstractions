// Licensed to Elasticsearch B.V under one or more agreements.
// Elasticsearch B.V licenses this file to you under the Apache 2.0 License.
// See the LICENSE file in the project root for more information

using System;
using System.Runtime.InteropServices;

namespace Elastic.Stack.ArtifactsApi.Platform;

internal static class OsMonikers
{
	public static readonly string Windows = "windows";
	public static readonly string Linux = "linux";
	public static readonly string OSX = "darwin";

	public static string From(OSPlatform platform)
	{
		if (platform == OSPlatform.Windows)
			return Windows;
		if (platform == OSPlatform.Linux)
			return Linux;
		if (platform == OSPlatform.OSX)
			return OSX;
		return "unknown";
	}

	public static OSPlatform CurrentPlatform()
	{
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			return OSPlatform.Windows;
		if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
			return OSPlatform.OSX;
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
			return OSPlatform.Linux;
		throw new Exception($"{RuntimeInformation.OSDescription} is currently not supported please open an issue @elastic/elasticsearch-net-abstractions");
	}


	public static string CurrentPlatformArchiveExtension()
	{
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			return "zip";
		if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
			return "tar.gz";
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
			return "tar.gz";

		throw new Exception($"{RuntimeInformation.OSDescription} is currently not supported please open an issue @elastic/elasticsearch-net-abstractions");
	}

	/// <summary>The architecture of the packages Elasticsearch ships: `x86_64` or `aarch64`</summary>
	public static string From(Architecture architecture)
	{
		switch (architecture)
		{
			case Architecture.X64:
				return "x86_64";
			case Architecture.Arm64:
				return "aarch64";
			default:
				throw new Exception(
					$"{architecture} is not an architecture Elastic ships packages for, please open an issue @elastic/elasticsearch-net-abstractions"
				);
		}
	}

	public static string CurrentArchitecture() => From(RuntimeInformation.OSArchitecture);

	/// <summary>The suffix of a platform specific package: `linux-x86_64`, `darwin-aarch64`, `windows-x86_64`</summary>
	public static string PackageSuffix(OSPlatform platform, string architecture) => $"{From(platform)}-{architecture}";

	public static string CurrentPlatformPackageSuffix() => PackageSuffix(CurrentPlatform(), CurrentArchitecture());

	/// <summary>The extension of the archive of a platform: `zip` on Windows, `tar.gz` elsewhere</summary>
	public static string ArchiveExtension(OSPlatform platform) => platform == OSPlatform.Windows ? "zip" : "tar.gz";
}
