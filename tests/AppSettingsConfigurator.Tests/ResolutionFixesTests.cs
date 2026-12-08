using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class ResolutionFixesTests : SettingsTestBase
{
	private static IConfigurationBuilder BuilderWithHostEnvironment(string environment) =>
		new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = environment });

	[Fact]
	public void PlainBuilderHostEnvironmentOverridesBaseSettings()
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("appsettings.FromHost.json", "host");

		IConfiguration config = BuilderWithHostEnvironment("FromHost").AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false).Build();

		Assert.Equal("host", config["Key"]);
	}

	[Theory]
	[InlineData("ASPNETCORE_ENVIRONMENT")]
	[InlineData("DOTNET_ENVIRONMENT")]
	public void EnvironmentVariableWinsOverPlainBuilderHostEnvironment(string variable)
	{
		Environment.SetEnvironmentVariable(variable, "Dev");
		WriteSetting("appsettings.Dev.json", "dev");
		WriteSetting("appsettings.FromHost.json", "host");

		IConfiguration config = BuilderWithHostEnvironment("FromHost").AddEnvironmentSettings(Dir).Build();

		Assert.Equal("dev", config["Key"]);
	}

	[Fact]
	public void ParameterWinsOverEnvironmentVariableAndPlainBuilderHostEnvironment()
	{
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Dev");
		WriteSetting("appsettings.Dev.json", "dev");
		WriteSetting("appsettings.FromHost.json", "host");
		WriteSetting("appsettings.Prod.json", "prod");

		IConfiguration config = BuilderWithHostEnvironment("FromHost").AddEnvironmentSettings(Dir, environment: "Prod").Build();

		Assert.Equal("prod", config["Key"]);
	}

	[Fact]
	public void PlainBuilderWithoutSourcesLoadsNoEnvironmentFiles()
	{
		WriteSetting("appsettings.Staging.json", "staging");
		var builder = new ConfigurationBuilder();

		builder.AddEnvironmentSettings(Dir);

		Assert.Empty(LoadedJsonFiles(builder));
	}

	[Fact]
	public void PlainBuilderWithoutHostEnvironmentKeyLoadsNoEnvironmentFiles()
	{
		WriteSetting("appsettings.Staging.json", "staging");
		IConfigurationBuilder builder = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Other"] = "x" });

		builder.AddEnvironmentSettings(Dir);

		Assert.Empty(LoadedJsonFiles(builder));
	}

	[Fact]
	public void PlainBuilderHostEnvironmentIsReadAfterEarlierJsonSources()
	{
		WriteJson("host.json", "{ \"environment\": \"FromHost\" }");
		WriteSetting("appsettings.FromHost.json", "host");
		IConfigurationBuilder builder = new ConfigurationBuilder().AddJsonFile(System.IO.Path.Combine(Dir, "host.json"));

		IConfiguration config = builder.AddEnvironmentSettings(Dir).Build();

		Assert.Equal("host", config["Key"]);
	}
}
