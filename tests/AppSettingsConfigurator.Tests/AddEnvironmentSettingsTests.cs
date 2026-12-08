using System;
using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class AddEnvironmentSettingsTests : SettingsTestBase
{
	private static readonly string[] FullHierarchy =
	{
		"appsettings.common.json", "appsettings.acct.json", "appsettings.us-east-1.json", "appsettings.acct.us-east-1.json",
		"appsettings.Dev.json", "appsettings.Dev.acct.json", "appsettings.Dev.us-east-1.json", "appsettings.Dev.acct.us-east-1.json"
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

		Assert.Equal(new[] { "appsettings.common.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void AccountOnlySkipsFilesThatNeedRegion()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", environment: "Dev");

		Assert.Equal(new[] { "appsettings.common.json", "appsettings.acct.json", "appsettings.Dev.json", "appsettings.Dev.acct.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void RegionOnlySkipsFilesThatNeedAccount()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, region: "us-east-1", environment: "Dev");

		Assert.Equal(new[] { "appsettings.common.json", "appsettings.us-east-1.json", "appsettings.Dev.json", "appsettings.Dev.us-east-1.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void NoEnvironmentSkipsEnvironmentFiles()
	{
		WriteFullHierarchy();

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1");

		Assert.Equal(new[] { "appsettings.common.json", "appsettings.acct.json", "appsettings.us-east-1.json", "appsettings.acct.us-east-1.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void FallsBackToNamesWithoutAppSettingsPrefix()
	{
		string[] bareNames = { "common.json", "acct.json", "us-east-1.json", "acct.us-east-1.json", "Dev.json", "Dev.acct.json", "Dev.us-east-1.json", "Dev.acct.us-east-1.json" };
		foreach (string file in bareNames) WriteSetting(file, file);

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1", "Dev");

		Assert.Equal(bareNames, LoadedJsonFiles(builder));
		Assert.Equal("Dev.acct.us-east-1.json", builder.Build()["Key"]);
	}

	[Fact]
	public void PrefixedNameWinsAndOnlyOneFileLoadsPerLevel()
	{
		WriteSetting("appsettings.Dev.json", "prefixed");
		WriteSetting("Dev.json", "bare");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev");

		Assert.Equal(new[] { "appsettings.Dev.json" }, LoadedJsonFiles(builder));
		Assert.Equal("prefixed", builder.Build()["Key"]);
	}

	[Fact]
	public void MixedNamingAcrossLevelsKeepsHierarchyOrder()
	{
		WriteSetting("common.json", "common");
		WriteSetting("appsettings.Dev.json", "dev");
		WriteSetting("Dev.us-east-1.json", "dev-region");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, region: "us-east-1", environment: "Dev");

		Assert.Equal(new[] { "common.json", "appsettings.Dev.json", "Dev.us-east-1.json" }, LoadedJsonFiles(builder));
		Assert.Equal("dev-region", builder.Build()["Key"]);
	}

	[Fact]
	public void ReadsAccountAndRegionFromEnvironmentVariables()
	{
		Environment.SetEnvironmentVariable("Account", "acct");
		Environment.SetEnvironmentVariable("Region", "us-east-1");
		WriteSetting("appsettings.acct.us-east-1.json", "from-env");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir).Build();

		Assert.Equal("from-env", config["Key"]);
	}

	[Theory]
	[InlineData("ASPNETCORE_ENVIRONMENT")]
	[InlineData("DOTNET_ENVIRONMENT")]
	public void ReadsEnvironmentFromEnvironmentVariable(string variable)
	{
		Environment.SetEnvironmentVariable(variable, "Dev");
		WriteSetting("appsettings.Dev.json", "dev");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir).Build();

		Assert.Equal("dev", config["Key"]);
	}

	[Fact]
	public void AspNetCoreEnvironmentWinsOverDotNetEnvironment()
	{
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Dev");
		Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Prod");
		WriteSetting("appsettings.Dev.json", "dev");
		WriteSetting("appsettings.Prod.json", "prod");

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
		WriteSetting("appsettings.Dev.acct.us-east-1.json", "from-env");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(Dir, " ", " ", " ").Build();

		Assert.Equal("from-env", config["Key"]);
	}

	[Fact]
	public void ReadsEnvironmentFromConfigurationManager()
	{
		WriteSetting("appsettings.Staging.json", "staging");
		var manager = new ConfigurationManager();
		manager.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		manager.AddEnvironmentSettings(Dir);

		Assert.Equal("staging", manager["Key"]);
	}

	[Fact]
	public void EnvironmentVariableWinsOverConfigurationManagerEnvironment()
	{
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Dev");
		WriteSetting("appsettings.Dev.json", "dev");
		WriteSetting("appsettings.Staging.json", "staging");
		var manager = new ConfigurationManager();
		manager.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		manager.AddEnvironmentSettings(Dir);

		Assert.Equal("dev", manager["Key"]);
	}

	[Fact]
	public void ReadsEnvironmentFromPlainConfigurationBuilder()
	{
		WriteSetting("appsettings.Staging.json", "staging");
		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		builder.AddEnvironmentSettings(Dir);

		Assert.Equal(new[] { "appsettings.Staging.json" }, LoadedJsonFiles(builder));
	}
}
