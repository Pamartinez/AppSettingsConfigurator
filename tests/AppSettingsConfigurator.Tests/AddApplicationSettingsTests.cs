using System;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class AddApplicationSettingsTests : SettingsTestBase
{
	[Fact]
	public void ThrowsWhenAppSettingsMissing()
	{
		Assert.Throws<FileNotFoundException>(() => new ConfigurationBuilder().AddApplicationSettings(basePath: Dir).Build());
	}

	[Fact]
	public void AppSettingsIsRequiredAndOtherFilesAreOptional()
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("appsettings.common.json", "common");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir);

		JsonConfigurationSource[] sources = builder.Sources.OfType<JsonConfigurationSource>().ToArray();
		Assert.False(sources[0].Optional);
		Assert.True(sources[1].Optional);
	}

	[Fact]
	public void LoadsSourcesInDocumentedOrder()
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("appsettings.common.json", "common");
		WriteSetting("appsettings.Dev.json", "dev");
		WriteSetting("override.json", "override");

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddApplicationSettings(new[] { "override.json" }, Dir, environment: "Dev");

		Assert.Equal(new[] { "appsettings.json", "appsettings.common.json", "appsettings.Dev.json", "override.json" }, LoadedJsonFiles(builder));
		Assert.IsType<EnvironmentVariablesConfigurationSource>(builder.Sources.Last());
		Assert.Equal("override", builder.Build()["Key"]);
	}

	[Fact]
	public void EnvironmentVariablesWinLast()
	{
		WriteJson("appsettings.json", $"{{ \"{TestVar}\": \"file\" }}");
		Environment.SetEnvironmentVariable(TestVar, "env");

		IConfiguration config = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir).Build();

		Assert.Equal("env", config[TestVar]);
	}

	[Fact]
	public void DoubleUnderscoreEnvironmentVariableOverridesNestedKey()
	{
		WriteJson("appsettings.json", "{ \"ASC_TEST_Section\": { \"Nested\": \"file\" } }");
		Environment.SetEnvironmentVariable("ASC_TEST_Section__Nested", "env");

		IConfiguration config = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir).Build();

		Assert.Equal("env", config["ASC_TEST_Section:Nested"]);
	}

	[Fact]
	public void SkipsEnvironmentVariablesWhenDisabled()
	{
		WriteJson("appsettings.json", $"{{ \"{TestVar}\": \"file\" }}");
		Environment.SetEnvironmentVariable(TestVar, "env");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false);

		Assert.DoesNotContain(builder.Sources, s => s is EnvironmentVariablesConfigurationSource);
		Assert.Equal("file", builder.Build()[TestVar]);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void PassesReloadOnChangeToEveryFile(bool reloadOnChange)
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("appsettings.common.json", "common");
		WriteSetting("override.json", "override");

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddApplicationSettings(new[] { "override.json" }, Dir, reloadOnChange: reloadOnChange);

		Assert.All(builder.Sources.OfType<JsonConfigurationSource>(), s => Assert.Equal(reloadOnChange, s.ReloadOnChange));
	}

	[Fact]
	public void RelativeBasePathResolvesAgainstBuilderBasePathNotWorkingDirectory()
	{
		string settings = Path.Combine(Dir, "Settings");
		WriteSetting("appsettings.json", "base", settings);
		WriteSetting("appsettings.common.json", "common", settings);
		Assert.NotEqual(Path.GetFullPath(Dir), Path.GetFullPath(Directory.GetCurrentDirectory()));

		IConfiguration config = new ConfigurationBuilder()
			.SetBasePath(Dir)
			.AddApplicationSettings(addEnvironmentVariables: false)
			.Build();

		Assert.Equal("common", config["Key"]);
	}

	[Fact]
	public void Options_AppliesEveryOption()
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("appsettings.Dev.acct.us-east-1.json", "layered");
		WriteSetting("override.json", "override");

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddApplicationSettings(o =>
			{
				o.BasePath = Dir;
				o.Account = "acct";
				o.Region = "us-east-1";
				o.Environment = "Dev";
				o.OverrideFilePaths.Add("override.json");
				o.ReloadOnChange = true;
				o.AddEnvironmentVariables = false;
			});

		Assert.Equal(new[] { "appsettings.json", "appsettings.Dev.acct.us-east-1.json", "override.json" }, LoadedJsonFiles(builder));
		Assert.All(builder.Sources.OfType<JsonConfigurationSource>(), s => Assert.True(s.ReloadOnChange));
		Assert.DoesNotContain(builder.Sources, s => s is EnvironmentVariablesConfigurationSource);
		Assert.Equal("override", builder.Build()["Key"]);
	}

	[Fact]
	public void Options_DefaultsMatchPositionalOverload()
	{
		var settings = Path.Combine(Dir, "Settings");
		WriteSetting("appsettings.json", "base", settings);
		WriteSetting("appsettings.common.json", "common", settings);

		IConfigurationBuilder positional = new ConfigurationBuilder().SetBasePath(Dir).AddApplicationSettings();
		IConfigurationBuilder withOptions = new ConfigurationBuilder().SetBasePath(Dir).AddApplicationSettings(_ => { });

		Assert.Equal(positional.Sources.Select(s => s.GetType()), withOptions.Sources.Select(s => s.GetType()));
		Assert.Equal(LoadedJsonFiles(positional), LoadedJsonFiles(withOptions));
	}

	[Fact]
	public void Options_NullConfigureThrows()
	{
		Assert.Throws<ArgumentNullException>(() => new ConfigurationBuilder().AddApplicationSettings((Action<ApplicationSettingsOptions>)null!));
	}

	[Fact]
	public void ReturnsSameBuilderForChaining()
	{
		WriteSetting("appsettings.json", "base");
		var builder = new ConfigurationBuilder();

		Assert.Same(builder, builder.AddApplicationSettings(basePath: Dir));
		Assert.Same(builder, builder.AddApplicationSettings(o => o.BasePath = Dir));
	}
}
