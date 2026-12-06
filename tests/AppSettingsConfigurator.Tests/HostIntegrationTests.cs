using System;
using System.IO;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace AppSettingsConfigurator.Tests;

/// <summary>Runs the extensions the way an app does: on a real host builder's configuration.</summary>
public sealed class HostIntegrationTests : SettingsTestBase
{
	private HostApplicationBuilder CreateHostBuilder(string? environmentName, params string[] args) =>
		Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
		{
			ContentRootPath = Dir,
			EnvironmentName = environmentName,
			Args = args
		});

	private void WriteSettingsFolder()
	{
		string settings = Path.Combine(Dir, "Settings");
		WriteSetting("appsettings.json", "base", settings);
		WriteSetting("common.json", "common", settings);
		WriteSetting("Staging.json", "staging", settings);
	}

	[Fact]
	public void UsesEnvironmentFromCommandLineAndContentRoot()
	{
		WriteSettingsFolder();
		HostApplicationBuilder builder = CreateHostBuilder(null, "--environment=Staging");

		builder.Configuration.AddApplicationSettings(o => o.AddEnvironmentVariables = false);

		Assert.Equal("staging", builder.Configuration["Key"]);
		Assert.Equal("loaded", builder.Configuration["common.json"]);
	}

	[Fact]
	public void UsesEnvironmentNameSetInCode()
	{
		WriteSettingsFolder();
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		builder.Configuration.AddApplicationSettings(o => o.AddEnvironmentVariables = false);

		Assert.Equal("staging", builder.Configuration["Key"]);
	}

	[Fact]
	public void PassingHostEnvironmentExplicitlyIgnoresUnprefixedEnvironmentVariable()
	{
		WriteSettingsFolder();
		Environment.SetEnvironmentVariable("ENVIRONMENT", "Other");
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		builder.Configuration.AddApplicationSettings(o =>
		{
			o.Environment = builder.Environment.EnvironmentName;
			o.AddEnvironmentVariables = false;
		});

		Assert.Equal("staging", builder.Configuration["Key"]);
	}

	[Fact]
	public void UnprefixedEnvironmentVariableIsTreatedAsHostEnvironment()
	{
		WriteSettingsFolder();
		WriteSetting("Other.json", "other", Path.Combine(Dir, "Settings"));
		Environment.SetEnvironmentVariable("ENVIRONMENT", "Other");
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		builder.Configuration.AddApplicationSettings(o => o.AddEnvironmentVariables = false);

		Assert.Equal("Staging", builder.Environment.EnvironmentName);
		Assert.Equal("other", builder.Configuration["Key"]);
	}

	[Fact]
	public void CommandLineStillWinsWhenEnvironmentVariablesDisabled()
	{
		WriteSettingsFolder();
		Environment.SetEnvironmentVariable(TestVar, "env");
		HostApplicationBuilder builder = CreateHostBuilder("Staging", $"--{TestVar}=cli");

		builder.Configuration.AddApplicationSettings(o => o.AddEnvironmentVariables = false);

		Assert.Equal("cli", builder.Configuration[TestVar]);
	}

	[Fact]
	public void AddingEnvironmentVariablesAgainOverridesCommandLine()
	{
		WriteSettingsFolder();
		Environment.SetEnvironmentVariable(TestVar, "env");
		HostApplicationBuilder builder = CreateHostBuilder("Staging", $"--{TestVar}=cli");

		builder.Configuration.AddApplicationSettings();

		Assert.Equal("env", builder.Configuration[TestVar]);
	}
}
