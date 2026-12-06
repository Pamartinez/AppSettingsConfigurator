using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AppSettingsConfigurator.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnvironmentVariableCollection
{
	public const string Name = "EnvironmentVariables";
}

[Collection(EnvironmentVariableCollection.Name)]
public sealed class ConfigurationBuilderExtensionsTests : IDisposable
{
	private static readonly string[] EnvVarNames = { "Account", "Region", "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT", "ASC_TEST_Key" };

	private readonly string _dir = Path.Combine(Path.GetTempPath(), "asc-tests-" + Guid.NewGuid().ToString("N"));
	private readonly Dictionary<string, string?> _savedEnv = new();

	public ConfigurationBuilderExtensionsTests()
	{
		Directory.CreateDirectory(_dir);
		foreach (string name in EnvVarNames)
		{
			_savedEnv[name] = Environment.GetEnvironmentVariable(name);
			Environment.SetEnvironmentVariable(name, null);
		}
	}

	public void Dispose()
	{
		foreach (KeyValuePair<string, string?> pair in _savedEnv) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
		Directory.Delete(_dir, true);
	}

	private void WriteSetting(string fileName, string value) =>
		File.WriteAllText(Path.Combine(_dir, fileName), $"{{ \"Key\": \"{value}\", \"{fileName}\": \"loaded\" }}");

	[Fact]
	public void AddCustomJsonFile_LoadsExactFileName()
	{
		WriteSetting("custom.json", "exact");

		IConfiguration config = new ConfigurationBuilder().AddCustomJsonFile("custom.json", _dir).Build();

		Assert.Equal("exact", config["Key"]);
	}

	[Fact]
	public void AddCustomJsonFile_FallsBackToAppSettingsPrefix()
	{
		WriteSetting("appsettings.custom.json", "prefixed");

		IConfiguration config = new ConfigurationBuilder().AddCustomJsonFile("custom.json", _dir).Build();

		Assert.Equal("prefixed", config["Key"]);
	}

	[Fact]
	public void AddCustomJsonFile_PrefersExactNameOverPrefix()
	{
		WriteSetting("custom.json", "exact");
		WriteSetting("appsettings.custom.json", "prefixed");

		IConfiguration config = new ConfigurationBuilder().AddCustomJsonFile("custom.json", _dir).Build();

		Assert.Equal("exact", config["Key"]);
	}

	[Fact]
	public void AddCustomJsonFile_MissingFileIsNoOp()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddCustomJsonFile("missing.json", _dir);

		Assert.Empty(builder.Sources);
		Assert.Null(builder.Build()["Key"]);
	}

	[Theory]
	[InlineData("common.json")]
	[InlineData("acct.json")]
	[InlineData("us-east-1.json")]
	[InlineData("acct.us-east-1.json")]
	[InlineData("Dev.json")]
	[InlineData("Dev.acct.json")]
	[InlineData("Dev.us-east-1.json")]
	[InlineData("Dev.acct.us-east-1.json")]
	public void AddEnvironmentSettings_LoadsEachLevel(string fileName)
	{
		WriteSetting(fileName, fileName);

		IConfiguration config = new ConfigurationBuilder()
			.AddEnvironmentSettings(_dir, "acct", "us-east-1", "Dev")
			.Build();

		Assert.Equal("loaded", config[fileName]);
	}

	[Fact]
	public void AddEnvironmentSettings_LaterLevelsOverrideEarlier()
	{
		string[] hierarchy =
		{
			"common.json", "acct.json", "us-east-1.json", "acct.us-east-1.json",
			"Dev.json", "Dev.acct.json", "Dev.us-east-1.json", "Dev.acct.us-east-1.json"
		};

		for (int i = 0; i < hierarchy.Length; i++)
		{
			WriteSetting(hierarchy[i], hierarchy[i]);

			IConfiguration config = new ConfigurationBuilder()
				.AddEnvironmentSettings(_dir, "acct", "us-east-1", "Dev")
				.Build();

			Assert.Equal(hierarchy[i], config["Key"]);
		}
	}

	[Fact]
	public void AddEnvironmentSettings_SkipsEnvironmentFilesWhenNoEnvironment()
	{
		WriteSetting("common.json", "common");
		WriteSetting("Dev.json", "dev");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(_dir).Build();

		Assert.Equal("common", config["Key"]);
	}

	[Fact]
	public void AddEnvironmentSettings_ReadsAccountRegionFromEnvironmentVariables()
	{
		Environment.SetEnvironmentVariable("Account", "acct");
		Environment.SetEnvironmentVariable("Region", "us-east-1");
		WriteSetting("acct.us-east-1.json", "from-env");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(_dir).Build();

		Assert.Equal("from-env", config["Key"]);
	}

	[Theory]
	[InlineData("ASPNETCORE_ENVIRONMENT")]
	[InlineData("DOTNET_ENVIRONMENT")]
	public void AddEnvironmentSettings_ReadsEnvironmentFromEnvironmentVariable(string variable)
	{
		Environment.SetEnvironmentVariable(variable, "Dev");
		WriteSetting("Dev.json", "dev");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(_dir).Build();

		Assert.Equal("dev", config["Key"]);
	}

	[Fact]
	public void AddEnvironmentSettings_AspNetCoreEnvironmentWinsOverDotNetEnvironment()
	{
		Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Dev");
		Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Prod");
		WriteSetting("Dev.json", "dev");
		WriteSetting("Prod.json", "prod");

		IConfiguration config = new ConfigurationBuilder().AddEnvironmentSettings(_dir).Build();

		Assert.Equal("dev", config["Key"]);
	}

#if NET8_0_OR_GREATER
	[Fact]
	public void AddEnvironmentSettings_ReadsEnvironmentFromConfigurationManager()
	{
		WriteSetting("Staging.json", "staging");
		var manager = new ConfigurationManager();
		manager.AddInMemoryCollection(new Dictionary<string, string?> { ["environment"] = "Staging" });

		manager.AddEnvironmentSettings(_dir);

		Assert.Equal("staging", manager["Key"]);
	}
#endif

	[Fact]
	public void AddApplicationSettings_ThrowsWhenAppSettingsMissing()
	{
		Assert.Throws<FileNotFoundException>(() => new ConfigurationBuilder().AddApplicationSettings(basePath: _dir).Build());
	}

	[Fact]
	public void AddApplicationSettings_AppliesFullOrder()
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("Dev.json", "dev");
		WriteSetting("override.json", "override");

		IConfiguration withoutOverride = new ConfigurationBuilder()
			.AddApplicationSettings(basePath: _dir, environment: "Dev")
			.Build();
		Assert.Equal("dev", withoutOverride["Key"]);
		Assert.Equal("loaded", withoutOverride["appsettings.json"]);

		IConfiguration withOverride = new ConfigurationBuilder()
			.AddApplicationSettings(new List<string> { "override.json" }, _dir, environment: "Dev")
			.Build();
		Assert.Equal("override", withOverride["Key"]);
	}

	[Fact]
	public void AddApplicationSettings_EnvironmentVariablesWinLast()
	{
		File.WriteAllText(Path.Combine(_dir, "appsettings.json"), "{ \"ASC_TEST_Key\": \"file\" }");
		Environment.SetEnvironmentVariable("ASC_TEST_Key", "env");

		IConfiguration config = new ConfigurationBuilder().AddApplicationSettings(basePath: _dir).Build();

		Assert.Equal("env", config["ASC_TEST_Key"]);
	}

	[Fact]
	public void AddApplicationSettings_SkipsEnvironmentVariablesWhenDisabled()
	{
		File.WriteAllText(Path.Combine(_dir, "appsettings.json"), "{ \"ASC_TEST_Key\": \"file\" }");
		Environment.SetEnvironmentVariable("ASC_TEST_Key", "env");

		IConfiguration config = new ConfigurationBuilder()
			.AddApplicationSettings(basePath: _dir, addEnvironmentVariables: false)
			.Build();

		Assert.Equal("file", config["ASC_TEST_Key"]);
	}

	[Fact]
	public void RelativeBasePath_ResolvesAgainstBuilderBasePathNotWorkingDirectory()
	{
		Directory.CreateDirectory(Path.Combine(_dir, "Settings"));
		File.WriteAllText(Path.Combine(_dir, "Settings", "appsettings.json"), "{ \"Key\": \"base\" }");
		File.WriteAllText(Path.Combine(_dir, "Settings", "common.json"), "{ \"Key\": \"common\" }");
		File.WriteAllText(Path.Combine(_dir, "Settings", "override.json"), "{ \"Override\": \"yes\" }");
		Assert.NotEqual(Path.GetFullPath(_dir), Path.GetFullPath(Directory.GetCurrentDirectory()));

		IConfiguration config = new ConfigurationBuilder()
			.SetBasePath(_dir)
			.AddApplicationSettings(new[] { "override.json" }, addEnvironmentVariables: false)
			.Build();

		Assert.Equal("common", config["Key"]);
		Assert.Equal("yes", config["Override"]);
	}

	[Fact]
	public void AddEnvironmentSettings_BlankArgumentsFallBackToEnvironmentVariables()
	{
		Environment.SetEnvironmentVariable("Account", "acct");
		Environment.SetEnvironmentVariable("Region", "us-east-1");
		Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Dev");
		WriteSetting("Dev.acct.us-east-1.json", "from-env");

		IConfiguration config = new ConfigurationBuilder()
			.AddEnvironmentSettings(_dir, " ", " ", " ")
			.Build();

		Assert.Equal("from-env", config["Key"]);
	}
}
