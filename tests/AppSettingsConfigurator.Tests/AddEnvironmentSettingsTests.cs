using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class AddEnvironmentSettingsTests : SettingsTestBase
{
	private static readonly string[] FullHierarchy =
	{
		"common.json", "acct.json", "us-east-1.json", "acct.us-east-1.json",
		"Dev.json", "Dev.acct.json", "Dev.us-east-1.json", "Dev.acct.us-east-1.json"
	};

	private void WriteFullHierarchy()
	{
		foreach (string file in FullHierarchy) WriteSetting(file, file);
	}

	[Fact]
	public void LoadsAllLevelsInDocumentedOrder()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1", "Dev");

		Assert.Equal(FullHierarchy, LoadedJsonFiles(builder));
	}

	[Fact]
	public void EachLevelOverridesTheOnesBefore()
	{
		for (int i = 0; i < FullHierarchy.Length; i++)
		{
			WriteSetting(FullHierarchy[i], FullHierarchy[i]);

			IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1", "Dev").Build();

			Assert.Equal(FullHierarchy[i], config["Key"]);
		}
	}

	[Fact]
	public void NothingSetLoadsOnlyCommon()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir);

		Assert.Equal(new[] { "common.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void AccountOnlySkipsFilesThatNeedRegion()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", environment: "Dev");

		Assert.Equal(new[] { "common.json", "acct.json", "Dev.json", "Dev.acct.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void RegionOnlySkipsFilesThatNeedAccount()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, region: "us-east-1", environment: "Dev");

		Assert.Equal(new[] { "common.json", "us-east-1.json", "Dev.json", "Dev.us-east-1.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void NoEnvironmentSkipsEnvironmentFiles()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1");

		Assert.Equal(new[] { "common.json", "acct.json", "us-east-1.json", "acct.us-east-1.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void PicksUpAspNetStyleAppSettingsFileNames()
	{
		WriteSetting("appsettings.common.json", "common");
		WriteSetting("appsettings.Development.json", "development");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Development").Build();

		Assert.Equal("development", config["Key"]);
		Assert.Equal("loaded", config["appsettings.common.json"]);
	}

	[Fact]
	public void ReadsAccountAndRegionFromEnvironmentVariables()
	{
		Environment.SetEnvironmentVariable("Account", "acct");
		Environment.SetEnvironmentVariable("Region", "us-east-1");
		WriteSetting("acct.us-east-1.json", "from-env");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir).Build();

		Assert.Equal("from-env", config["Key"]);
	}

	[Theory]
	[InlineData("ASPNETCORE_ENVIRONMENT")]
	[InlineData("DOTNET_ENVIRONMENT")]
	public void ReadsEnvironmentFromEnvironmentVariable(string variable)
	{
		Environment.SetEnvironmentVariable(variable, "Dev");
		WriteSetting("Dev.json", "dev");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir).Build();

		Assert.Equal("dev", config["Key"]);
	}

	[Fact]
	public void AspNetCoreEnvironmentWinsOverDotNetEnvironment()
	{
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Dev");
		Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Prod");
		WriteSetting("Dev.json", "dev");
		WriteSetting("Prod.json", "prod");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir).Build();

		Assert.Equal("dev", config["Key"]);
	}

	[Fact]
	public void ExplicitArgumentsWinOverEnvironmentVariables()
	{
		Environment.SetEnvironmentVariable("Account", "env-acct");
		Environment.SetEnvironmentVariable("Region", "env-region");
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "EnvName");

		IConfigurationBuilder builder = new ConfigurationBuilder();
		WriteFullHierarchy();
		builder.AddEnvironmentSettings(Dir, "acct", "us-east-1", "Dev");

		Assert.Equal(FullHierarchy, LoadedJsonFiles(builder));
	}

	[Fact]
	public void BlankArgumentsFallBackToEnvironmentVariables()
	{
		Environment.SetEnvironmentVariable("Account", "acct");
		Environment.SetEnvironmentVariable("Region", "us-east-1");
		Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Dev");
		WriteSetting("Dev.acct.us-east-1.json", "from-env");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir, " ", " ", " ").Build();

		Assert.Equal("from-env", config["Key"]);
	}

	[Fact]
	public void ReadsEnvironmentFromConfigurationManager()
	{
		WriteSetting("Staging.json", "staging");
		var manager = new ConfigurationManager();
		manager.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		manager.AddEnvironmentSettings(Dir);

		Assert.Equal("staging", manager["Key"]);
	}

	[Fact]
	public void EnvironmentVariableWinsOverConfigurationManagerEnvironment()
	{
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Dev");
		WriteSetting("Dev.json", "dev");
		WriteSetting("Staging.json", "staging");
		var manager = new ConfigurationManager();
		manager.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		manager.AddEnvironmentSettings(Dir);

		Assert.Equal("dev", manager["Key"]);
	}

	[Fact]
	public void PlainConfigurationBuilderWithoutEnvironmentLoadsNoEnvironmentFiles()
	{
		WriteSetting("Staging.json", "staging");
		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		builder.AddEnvironmentSettings(Dir);

		Assert.Empty(LoadedJsonFiles(builder));
	}
}
