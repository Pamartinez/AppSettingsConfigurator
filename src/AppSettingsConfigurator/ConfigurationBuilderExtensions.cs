using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AppSettingsConfigurator;

/// <summary>
///     Extension methods for <see cref="IConfigurationBuilder"/> to add application settings from various sources.
/// </summary>
public static class ConfigurationBuilderExtensions
{
	/// <summary>
	///     Adds JSON configuration files, in order, so each one overrides the settings before it.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to add the JSON files to.</param>
	/// <param name="overrideFilePaths">
	///     The JSON configuration files to add, loaded by their exact name (for example <c>Production.us-east-1.json</c>, no <c>appsettings.</c> prefix is added).
	///     Files that are not found are skipped.
	/// </param>
	/// <param name="basePath">
	///     The base path where the configuration files are located. Defaults to "Settings". A relative path is resolved against the builder's base path
	///     (<see cref="FileConfigurationExtensions.SetBasePath"/>, defaulting to the application folder), not the current working directory.
	/// </param>
	/// <param name="reloadOnChange">Whether the configuration should be reloaded when the file changes. Defaults to false.</param>
	/// <returns>The <see cref="IConfigurationBuilder"/> for method chaining.</returns>
	public static IConfigurationBuilder AddOverrideSettings(
		this IConfigurationBuilder configBuilder,
		IEnumerable<string>? overrideFilePaths,
		string basePath = "Settings",
		bool reloadOnChange = false)
	{
		if (overrideFilePaths != null)
		{
			var listings = new FolderListings();
			foreach (string filePath in overrideFilePaths)
				configBuilder.AddOptionalJsonFile(filePath, basePath, reloadOnChange, listings);
		}

		return configBuilder;
	}

	/// <summary>
	///     Adds environment-specific JSON configuration files to the configuration builder based on account, region, and environment.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to add the JSON files to.</param>
	/// <param name="basePath">The base path where the configuration files are located. Defaults to "Settings".</param>
	/// <param name="account">The AWS account name. If null or blank, will be read from the "Account" environment variable.</param>
	/// <param name="region">The AWS region name. If null or blank, will be read from the "Region" environment variable.</param>
	/// <param name="environment">The environment name. If null or blank, will be read from the "ASPNETCORE_ENVIRONMENT" or "DOTNET_ENVIRONMENT" environment variable, then the host's "environment" setting (--environment, WebApplicationFactory.UseEnvironment).</param>
	/// <param name="reloadOnChange">Whether the configuration should be reloaded when the file changes. Defaults to false.</param>
	/// <returns>The <see cref="IConfigurationBuilder"/> for method chaining.</returns>
	/// <remarks>
	///     Each file is looked up as <c>appsettings.{name}.json</c> first, then as <c>{name}.json</c>; only the first one found is loaded,
	///     and levels with no file are skipped. File names match ignoring case, so <c>appsettings.dev.json</c> is found for <c>Dev</c> on Linux too;
	///     an exact-case match is preferred. With <paramref name="reloadOnChange"/>, a level with no file is watched as <c>appsettings.{name}.json</c>
	///     (exact case), so creating that file later loads it. The hierarchy is:
	///     1. appsettings.common.json
	///     2. appsettings.{account}.json
	///     3. appsettings.{region}.json
	///     4. appsettings.{account}.{region}.json
	///     5. appsettings.{environment}.json
	///     6. appsettings.{environment}.{account}.json
	///     7. appsettings.{environment}.{region}.json
	///     8. appsettings.{environment}.{account}.{region}.json
	/// </remarks>
	public static IConfigurationBuilder AddEnvironmentSettings(
		this IConfigurationBuilder configBuilder,
		string basePath = "Settings",
		string? account = null,
		string? region = null,
		string? environment = null,
		bool reloadOnChange = false) =>
		configBuilder.AddEnvironmentalApplicationSettings(basePath, account, region, environment, reloadOnChange);

	/// <summary>
	///     Adds application settings from multiple sources including standard appsettings.json, environmental settings, and override files.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to add the configuration sources to.</param>
	/// <param name="overrideFilePaths">Additional JSON configuration files to load as overrides, in order. Optional.</param>
	/// <param name="basePath">The base path where the configuration files are located. Defaults to "Settings".</param>
	/// <param name="account">The AWS account name. If null, will be read from the "Account" environment variable.</param>
	/// <param name="region">The AWS region name. If null, will be read from the "Region" environment variable.</param>
	/// <param name="environment">The environment name. If null, will be read from the host (see <see cref="AddEnvironmentSettings"/>).</param>
	/// <param name="reloadOnChange">Whether the configuration should be reloaded when the file changes. Defaults to false.</param>
	/// <param name="addEnvironmentVariables">
	///     Whether to add environment variables last. Pass false when the host already adds them (WebApplication.CreateBuilder, Host.CreateDefaultBuilder),
	///     otherwise they are added twice and override command-line arguments. Defaults to true.
	/// </param>
	/// <returns>The <see cref="IConfigurationBuilder"/> for method chaining.</returns>
	/// <remarks>
	///     This method loads configuration in the following order:
	///     1. appsettings.json (required; matched ignoring case, exact case preferred)
	///     2. Environmental application settings (see <see cref="AddEnvironmentSettings"/>)
	///     3. Override files specified in <paramref name="overrideFilePaths"/>
	///     4. Environment variables (when <paramref name="addEnvironmentVariables"/> is true)
	/// </remarks>
	public static IConfigurationBuilder AddApplicationSettings(
		this IConfigurationBuilder configBuilder,
		IEnumerable<string>? overrideFilePaths = null,
		string basePath = "Settings",
		string? account = null,
		string? region = null,
		string? environment = null,
		bool reloadOnChange = false,
		bool addEnvironmentVariables = true)
	{
		// Before appsettings.json is added, so finding the host's environment doesn't parse that file an extra time.
		environment = configBuilder.ResolveEnvironment(environment);

		// Not found keeps the exact name, so AddJsonFile still throws FileNotFoundException for the required file.
		string baseFile = Path.Combine(basePath, "appsettings.json");
		configBuilder.AddJsonFile(configBuilder.ResolvePath(baseFile, new FolderListings()) ?? baseFile, false, reloadOnChange);

		configBuilder.AddEnvironmentalApplicationSettings(basePath, account, region, environment, reloadOnChange, environmentResolved: true);
		configBuilder.AddOverrideSettings(overrideFilePaths, basePath, reloadOnChange);

		if (addEnvironmentVariables) configBuilder.AddEnvironmentVariables();

		return configBuilder;
	}

	/// <summary>
	///     Adds application settings configured through <see cref="ApplicationSettingsOptions"/>.
	///     Same load order as <see cref="AddApplicationSettings(IConfigurationBuilder, IEnumerable{string}, string, string, string, string, bool, bool)"/>.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to add the configuration sources to.</param>
	/// <param name="configure">Sets the options; unset values keep their defaults.</param>
	/// <returns>The <see cref="IConfigurationBuilder"/> for method chaining.</returns>
	/// <example>
	///     <code>
	///     builder.Configuration.AddApplicationSettings(o =>
	///     {
	///         o.Environment = "Dev";
	///         o.OverrideFilePaths.Add("local.json");
	///         o.AddEnvironmentVariables = false;
	///     });
	///     </code>
	/// </example>
	public static IConfigurationBuilder AddApplicationSettings(
		this IConfigurationBuilder configBuilder,
		Action<ApplicationSettingsOptions> configure)
	{
		if (configure == null) throw new ArgumentNullException(nameof(configure));

		var options = new ApplicationSettingsOptions();
		configure(options);

		return configBuilder.AddApplicationSettings(options);
	}

	/// <summary>
	///     Adds application settings using the host's environment name, so a stray <c>ENVIRONMENT</c> variable
	///     or other configuration value cannot pick a different environment than the host is running in.
	///     Same load order as <see cref="AddApplicationSettings(IConfigurationBuilder, IEnumerable{string}, string, string, string, string, bool, bool)"/>.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to add the configuration sources to.</param>
	/// <param name="hostEnvironment">The host environment whose <see cref="IHostEnvironment.EnvironmentName"/> is used.</param>
	/// <param name="configure">Optionally sets other options. Setting <see cref="ApplicationSettingsOptions.Environment"/> here overrides the host's environment name.</param>
	/// <returns>The <see cref="IConfigurationBuilder"/> for method chaining.</returns>
	/// <example>
	///     <code>
	///     var builder = WebApplication.CreateBuilder(args);
	///     builder.Configuration.AddApplicationSettings(builder.Environment, o => o.AddEnvironmentVariables = false);
	///     </code>
	/// </example>
	public static IConfigurationBuilder AddApplicationSettings(
		this IConfigurationBuilder configBuilder,
		IHostEnvironment hostEnvironment,
		Action<ApplicationSettingsOptions>? configure = null)
	{
		if (hostEnvironment == null) throw new ArgumentNullException(nameof(hostEnvironment));

		var options = new ApplicationSettingsOptions { Environment = hostEnvironment.EnvironmentName };
		configure?.Invoke(options);

		return configBuilder.AddApplicationSettings(options);
	}

	private static IConfigurationBuilder AddApplicationSettings(this IConfigurationBuilder configBuilder, ApplicationSettingsOptions options) =>
		configBuilder.AddApplicationSettings(
			options.OverrideFilePaths,
			options.BasePath,
			options.Account,
			options.Region,
			options.Environment,
			options.ReloadOnChange,
			options.AddEnvironmentVariables);

	/// <inheritdoc cref="AddEnvironmentSettings"/>
	internal static IConfigurationBuilder AddEnvironmentalApplicationSettings(
		this IConfigurationBuilder configBuilder,
		string basePath = "Settings",
		string? account = null,
		string? region = null,
		string? environment = null,
		bool reloadOnChange = false,
		bool environmentResolved = false)
	{
		if (string.IsNullOrWhiteSpace(account)) account = Environment.GetEnvironmentVariable("Account");

		if (string.IsNullOrWhiteSpace(region)) region = Environment.GetEnvironmentVariable("Region");

		if (!environmentResolved) environment = configBuilder.ResolveEnvironment(environment);

		string?[] hierarchy =
		{
			"common",
			Join(account),
			Join(region),
			Join(account, region),
			Join(environment),
			Join(environment, account),
			Join(environment, region),
			Join(environment, account, region)
		};

		var listings = new FolderListings();
		foreach (string? name in hierarchy)
			if (name != null)
				configBuilder.AddFirstExistingJsonFile(basePath, reloadOnChange, listings, $"appsettings.{name}.json", $"{name}.json");

		return configBuilder;
	}

	/// <summary>
	///     Lists the JSON settings files on the builder that exist right now, in load order (later files override earlier ones).
	///     Watched files that don't exist yet (see <c>reloadOnChange</c>) are left out. Useful for logging which settings an app really loaded.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to inspect.</param>
	/// <returns>The full path of each file, or the registered path when the file provider has no physical path.</returns>
	/// <example>
	///     <code>
	///     foreach (string file in builder.Configuration.GetLoadedSettingsFiles())
	///         Console.WriteLine($"Loaded settings: {file}");
	///     </code>
	/// </example>
	public static IReadOnlyList<string> GetLoadedSettingsFiles(this IConfigurationBuilder configBuilder)
	{
		if (configBuilder == null) throw new ArgumentNullException(nameof(configBuilder));

		var files = new List<string>();
		foreach (JsonConfigurationSource source in configBuilder.Sources.OfType<JsonConfigurationSource>())
		{
			if (source.Path == null) continue;

			IFileInfo file = (source.FileProvider ?? configBuilder.GetFileProvider()).GetFileInfo(source.Path);
			if (file.Exists) files.Add(file.PhysicalPath ?? source.Path);
		}

		return files;
	}

	/// <summary>
	///     Adds a JSON configuration file if it exists, matching its name ignoring case (exact case preferred); nothing is added when it does not.
	/// </summary>
	/// <param name="configBuilder">The <see cref="IConfigurationBuilder"/> to add the JSON file to.</param>
	/// <param name="fileName">The file name, for example <c>appsettings.Production.json</c>.</param>
	/// <param name="basePath">
	///     The folder containing the file. A relative path is resolved against the builder's base path
	///     (<see cref="FileConfigurationExtensions.SetBasePath"/>, defaulting to the application folder), not the current working directory.
	/// </param>
	/// <param name="reloadOnChange">Whether the configuration should be reloaded when the file changes. Defaults to false.</param>
	/// <returns>The <see cref="IConfigurationBuilder"/> for method chaining.</returns>
	internal static IConfigurationBuilder AddOptionalJsonFile(
		this IConfigurationBuilder configBuilder,
		string fileName,
		string basePath = "",
		bool reloadOnChange = false) =>
		configBuilder.AddOptionalJsonFile(fileName, basePath, reloadOnChange, new FolderListings());

	private static IConfigurationBuilder AddOptionalJsonFile(
		this IConfigurationBuilder configBuilder,
		string fileName,
		string basePath,
		bool reloadOnChange,
		FolderListings listings)
	{
		configBuilder.AddFirstExistingJsonFile(basePath, reloadOnChange, listings, fileName);

		return configBuilder;
	}

	private static void AddFirstExistingJsonFile(
		this IConfigurationBuilder configBuilder,
		string basePath,
		bool reloadOnChange,
		FolderListings listings,
		params string[] fileNames)
	{
		foreach (string fileName in fileNames)
		{
			string? path = configBuilder.ResolvePath(Path.Combine(basePath, fileName), listings);
			if (path == null) continue;

			configBuilder.AddJsonFile(path, true, reloadOnChange);
			return;
		}

		// Watch the first name even though it doesn't exist yet, so creating it later loads it.
		if (reloadOnChange) configBuilder.AddJsonFile(Path.Combine(basePath, fileNames[0]), true, true);
	}

	private static string? ResolveEnvironment(this IConfigurationBuilder configBuilder, string? environment)
	{
		if (string.IsNullOrWhiteSpace(environment)) environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");

		// Env vars first: a plain ENVIRONMENT variable also lands on this key and would beat the host's real environment.
		if (string.IsNullOrWhiteSpace(environment)) environment = configBuilder.ReadHostEnvironment();

		return environment;
	}

	private static string? ReadHostEnvironment(this IConfigurationBuilder configBuilder)
	{
		if (configBuilder is IConfiguration configuration) return configuration[HostDefaults.EnvironmentKey];
		if (configBuilder.Sources.Count == 0) return null;

		// A plain ConfigurationBuilder can't be read, so build what it has so far just to see the key.
		IConfigurationRoot snapshot = configBuilder.Build();
		try
		{
			return snapshot[HostDefaults.EnvironmentKey];
		}
		finally
		{
			(snapshot as IDisposable)?.Dispose();
		}
	}

	private static string? Join(params string?[] parts)
	{
		foreach (string? part in parts)
			if (string.IsNullOrWhiteSpace(part))
				return null;

		return string.Join(".", parts);
	}

	/// <summary>
	///     Finds the file on disk, matching its name exactly first and then ignoring case, and returns its path with the real casing,
	///     or null when no file matches. Lists the folder even where names ignore case (Windows), so the result is the same on every OS.
	/// </summary>
	private static string? ResolvePath(this IConfigurationBuilder configBuilder, string path, FolderListings listings)
	{
		string folder = Path.GetDirectoryName(path) ?? "";
		string name = Path.GetFileName(path);

		if (!listings.TryGetValue(folder, out string[]? names))
		{
			// File.Exists would check the working directory, but AddJsonFile loads relative paths from the builder's base path.
			names = Path.IsPathRooted(path)
				? Directory.Exists(folder) ? Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f) ?? "").ToArray() : Array.Empty<string>()
				: configBuilder.GetFileProvider().GetDirectoryContents(folder).Where(f => !f.IsDirectory).Select(f => f.Name).ToArray();
			listings[folder] = names;
		}

		string? match = null;
		foreach (string candidate in names)
		{
			if (string.Equals(candidate, name, StringComparison.Ordinal)) return Path.Combine(folder, candidate);

			if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase) &&
				(match == null || string.CompareOrdinal(candidate, match) < 0))
				match = candidate;
		}

		return match == null ? null : Path.Combine(folder, match);
	}

	/// <summary>File names per folder, listed once per call so each level doesn't list the same folder again.</summary>
	private sealed class FolderListings : Dictionary<string, string[]>
	{
		public FolderListings() : base(StringComparer.Ordinal) { }
	}
}
