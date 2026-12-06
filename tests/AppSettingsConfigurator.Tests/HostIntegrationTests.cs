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
		WriteSetting("appsettings.common.json", "common", settings);
		WriteSetting("appsettings.Staging.json", "staging", settings);
	}

	[Fact]
	public void UsesEnvironmentFromCommandLineAndContentRoot()
	{
		WriteSettingsFolder();
		HostApplicationBuilder builder = CreateHostBuilder(null, "--environment=Staging");

		builder.Configuration.AddApplicationSettings(o => o.AddEnvironmentVariables = false);

		Assert.Equal("staging", builder.Configuration["Key"]);
		Assert.Equal("loaded", builder.Configuration["appsettings.common.json"]);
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
	public void HostEnvironmentOverload_IgnoresUnprefixedEnvironmentVariable()
	{
		WriteSettingsFolder();
		WriteSetting("appsettings.Other.json", "other", Path.Combine(Dir, "Settings"));
		Environment.SetEnvironmentVariable("ENVIRONMENT", "Other");
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		builder.Configuration.AddApplicationSettings(builder.Environment, o => o.AddEnvironmentVariables = false);

		Assert.Equal("staging", builder.Configuration["Key"]);
		Assert.Null(builder.Configuration["appsettings.Other.json"]);
	}

	[Fact]
	public void HostEnvironmentOverload_IgnoresConflictingEnvironmentVariables()
	{
		WriteSettingsFolder();
		WriteSetting("appsettings.Other.json", "other", Path.Combine(Dir, "Settings"));
		HostApplicationBuilder builder = CreateHostBuilder("Staging");
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Other");

		builder.Configuration.AddApplicationSettings(builder.Environment, o => o.AddEnvironmentVariables = false);

		Assert.Equal("staging", builder.Configuration["Key"]);
	}

	[Fact]
	public void HostEnvironmentOverload_WorksWithoutConfigure()
	{
		WriteSettingsFolder();
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		builder.Configuration.AddApplicationSettings(builder.Environment);

		Assert.Equal("staging", builder.Configuration["Key"]);
	}

	[Fact]
	public void HostEnvironmentOverload_ConfigureCanOverrideEnvironment()
	{
		WriteSettingsFolder();
		WriteSetting("appsettings.Other.json", "other", Path.Combine(Dir, "Settings"));
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		builder.Configuration.AddApplicationSettings(builder.Environment, o =>
		{
			o.Environment = "Other";
			o.AddEnvironmentVariables = false;
		});

		Assert.Equal("other", builder.Configuration["Key"]);
	}

	[Fact]
	public void HostEnvironmentOverload_NullHostEnvironmentThrows()
	{
		HostApplicationBuilder builder = CreateHostBuilder("Staging");

		Assert.Throws<ArgumentNullException>(() => builder.Configuration.AddApplicationSettings((IHostEnvironment)null!));
	}

	[Fact]
	public void UnprefixedEnvironmentVariableIsTreatedAsHostEnvironment()
	{
		WriteSettingsFolder();
		WriteSetting("appsettings.Other.json", "other", Path.Combine(Dir, "Settings"));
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
