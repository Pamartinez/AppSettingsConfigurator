using System.Collections.Generic;

namespace AppSettingsConfigurator;

/// <summary>
///     Options for <see cref="ConfigurationBuilderExtensions.AddApplicationSettings(Microsoft.Extensions.Configuration.IConfigurationBuilder, System.Action{ApplicationSettingsOptions})"/>.
/// </summary>
public sealed class ApplicationSettingsOptions
{
	/// <summary>The base path where the configuration files are located. Defaults to "Settings".</summary>
	public string BasePath { get; set; } = "Settings";

	/// <summary>The AWS account name. If null or blank, will be read from the "Account" environment variable.</summary>
	public string? Account { get; set; }

	/// <summary>The AWS region name. If null or blank, will be read from the "Region" environment variable.</summary>
	public string? Region { get; set; }

	/// <summary>The environment name. If null or blank, will be read from the host (see <see cref="ConfigurationBuilderExtensions.AddEnvironmentSettings"/>).</summary>
	public string? Environment { get; set; }

	/// <summary>Additional JSON configuration files to load as overrides, in order, by their exact name (no <c>appsettings.</c> prefix is added). Missing files are skipped.</summary>
	public IList<string> OverrideFilePaths { get; } = new List<string>();

	/// <summary>
	///     Whether the configuration should be reloaded when the files change. When true, files that don't exist yet are also watched
	///     (as <c>appsettings.{name}.json</c>, or the override name), so creating one later loads it. Defaults to false.
	/// </summary>
	public bool ReloadOnChange { get; set; }

	/// <summary>
	///     Whether to add environment variables last. Set to false when the host already adds them
	///     (WebApplication.CreateBuilder, Host.CreateDefaultBuilder). Defaults to true.
	/// </summary>
	public bool AddEnvironmentVariables { get; set; } = true;
}
