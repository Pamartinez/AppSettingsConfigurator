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

	[Theory]
	[InlineData("appsettings.dev.json")]
	[InlineData("APPSETTINGS.DEV.JSON")]
	[InlineData("dev.json")]
	public void EnvironmentFileIsFoundIgnoringCaseAndLoadedByItsRealName(string fileName)
	{
		WriteSetting(fileName, "dev");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev");

		Assert.Equal(new[] { fileName }, LoadedJsonFiles(builder));
		Assert.Equal("dev", builder.Build()["Key"]);
	}

	[Fact]
	public void AccountAndRegionFilesAreFoundIgnoringCase()
	{
		WriteSetting("appsettings.ACCT.US-EAST-1.json", "combo");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1").Build();

		Assert.Equal("combo", config["Key"]);
	}

	[Fact]
	public void OverrideFileIsFoundIgnoringCase()
	{
		WriteSetting("Local.JSON", "local");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddOverrideSettings(new[] { "local.json" }, Dir);

		Assert.Equal(new[] { "Local.JSON" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void RelativeBasePathIsMatchedIgnoringCase()
	{
		string settings = System.IO.Path.Combine(Dir, "Settings");
		WriteSetting("appsettings.dev.json", "dev", settings);
		IConfigurationBuilder builder = new ConfigurationBuilder().SetBasePath(Dir);

		builder.AddEnvironmentSettings(environment: "Dev");

		Assert.Equal(new[] { "appsettings.dev.json" }, LoadedJsonFiles(builder));
		Assert.Equal("dev", builder.Build()["Key"]);
	}

	[Fact]
	public void PrefixedNameStillWinsOverBareNameWhenCaseDiffers()
	{
		WriteSetting("APPSETTINGS.DEV.JSON", "prefixed");
		WriteSetting("Dev.json", "bare");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev");

		Assert.Equal(new[] { "APPSETTINGS.DEV.JSON" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void ExactCaseIsPreferredWhenSeveralCaseVariantsExist()
	{
		WriteSetting("appsettings.dev.json", "lower");
		WriteSetting("appsettings.Dev.json", "exact");
		// Only a case-sensitive file system (Linux) can hold both names.
		if (System.IO.Directory.GetFiles(Dir).Length < 2) return;

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev").Build();

		Assert.Equal("exact", config["Key"]);
	}

	[Fact]
	public void NoMatchingFileIsSkipped()
	{
		WriteSetting("appsettings.Devx.json", "nope");

		Assert.Empty(LoadedJsonFiles(new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev")));
	}

	[Fact]
	public void MissingSettingsFolderIsSkipped()
	{
		string missing = System.IO.Path.Combine(Dir, "missing");

		Assert.Empty(LoadedJsonFiles(new ConfigurationBuilder().AddEnvironmentSettings(missing, environment: "Dev")));
		Assert.Empty(LoadedJsonFiles(new ConfigurationBuilder().SetBasePath(Dir).AddEnvironmentSettings("missing", environment: "Dev")));
	}
}
