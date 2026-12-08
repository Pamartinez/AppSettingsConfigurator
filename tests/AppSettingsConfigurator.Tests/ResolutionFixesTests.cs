using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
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

	private static bool WaitFor(IConfiguration config, string expected)
	{
		DateTime deadline = DateTime.UtcNow.AddSeconds(15);
		while (config["Key"] != expected && DateTime.UtcNow < deadline) System.Threading.Thread.Sleep(100);
		return config["Key"] == expected;
	}

	[Fact]
	public void ReloadOnLoadsEnvironmentFileCreatedAfterBuild()
	{
		WriteSetting("appsettings.json", "base");
		IConfiguration config = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir, environment: "Dev", reloadOnChange: true, addEnvironmentVariables: false).Build();
		Assert.Equal("base", config["Key"]);

		WriteSetting("appsettings.Dev.json", "dev");

		Assert.True(WaitFor(config, "dev"), $"Key was '{config["Key"]}'");
	}

	[Fact]
	public void ReloadOnLoadsOverrideFileCreatedAfterBuild()
	{
		WriteSetting("appsettings.json", "base");
		IConfiguration config = new ConfigurationBuilder()
			.AddApplicationSettings(new[] { "local.json" }, Dir, environment: "Dev", reloadOnChange: true, addEnvironmentVariables: false).Build();

		WriteSetting("local.json", "local");

		Assert.True(WaitFor(config, "local"), $"Key was '{config["Key"]}'");
	}

	[Fact]
	public void ReloadOnWatchesRelativeSettingsFolderThatDoesNotExistYet()
	{
		IConfiguration config = new ConfigurationBuilder().SetBasePath(Dir).AddEnvironmentSettings("Settings", environment: "Dev", reloadOnChange: true).Build();
		Assert.Null(config["Key"]);

		WriteSetting("appsettings.Dev.json", "dev", System.IO.Path.Combine(Dir, "Settings"));

		Assert.True(WaitFor(config, "dev"), $"Key was '{config["Key"]}'");
	}

	[Fact]
	public void ReloadOffIgnoresFileCreatedAfterBuild()
	{
		WriteSetting("appsettings.json", "base");
		IConfigurationBuilder builder = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir, environment: "Dev", addEnvironmentVariables: false);
		IConfiguration config = builder.Build();

		WriteSetting("appsettings.Dev.json", "dev");
		System.Threading.Thread.Sleep(1000);

		Assert.Equal("base", config["Key"]);
		Assert.Equal(new[] { "appsettings.json" }, RegisteredJsonFiles(builder));
	}

	[Fact]
	public void ReloadOnRegistersPrefixedPlaceholderForEveryMissingLevel()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, "acct", "us-east-1", "Dev", reloadOnChange: true);

		Assert.Equal(
			new[]
			{
				"appsettings.common.json", "appsettings.acct.json", "appsettings.us-east-1.json", "appsettings.acct.us-east-1.json",
				"appsettings.Dev.json", "appsettings.Dev.acct.json", "appsettings.Dev.us-east-1.json", "appsettings.Dev.acct.us-east-1.json"
			},
			RegisteredJsonFiles(builder));
		Assert.Empty(LoadedJsonFiles(builder));
	}

	[Fact]
	public void ReloadOnUsesExistingBareNameInsteadOfPlaceholder()
	{
		WriteSetting("Dev.json", "bare");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev", reloadOnChange: true);

		Assert.Equal(new[] { "appsettings.common.json", "Dev.json" }, RegisteredJsonFiles(builder));
		Assert.Equal("bare", builder.Build()["Key"]);
	}

	[Fact]
	public void ReloadOnPlaceholdersDoNotBreakBuildWhenFilesNeverAppear()
	{
		WriteSetting("appsettings.json", "base");

		IConfiguration config = new ConfigurationBuilder()
			.AddApplicationSettings(new[] { "missing.json" }, Dir, "acct", "us-east-1", "Dev", reloadOnChange: true, addEnvironmentVariables: false).Build();

		Assert.Equal("base", config["Key"]);
	}

	[Fact]
	public void LoadedFilesAreFullPathsInLoadOrder()
	{
		string[] names = { "appsettings.json", "appsettings.common.json", "appsettings.acct.json", "appsettings.Dev.json", "local.json" };
		foreach (string name in names) WriteSetting(name, name);

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddApplicationSettings(new[] { "local.json" }, Dir, account: "acct", environment: "Dev", addEnvironmentVariables: false);

		Assert.Equal(names.Select(n => System.IO.Path.Combine(Dir, n)), builder.GetLoadedSettingsFiles());
	}

	[Fact]
	public void LoadedFilesResolveRelativeBasePathToFullPath()
	{
		string settings = System.IO.Path.Combine(Dir, "Settings");
		WriteSetting("appsettings.json", "base", settings);
		IConfigurationBuilder builder = new ConfigurationBuilder().SetBasePath(Dir).AddApplicationSettings(addEnvironmentVariables: false);

		Assert.Equal(new[] { System.IO.Path.Combine(settings, "appsettings.json") }, builder.GetLoadedSettingsFiles());
	}

	[Fact]
	public void LoadedFilesShowWatchedFileOnceItIsCreated()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddEnvironmentSettings(Dir, environment: "Dev", reloadOnChange: true);
		Assert.Empty(builder.GetLoadedSettingsFiles());

		WriteSetting("appsettings.Dev.json", "dev");

		Assert.Equal(new[] { System.IO.Path.Combine(Dir, "appsettings.Dev.json") }, builder.GetLoadedSettingsFiles());
	}

	[Fact]
	public void LoadedFilesIgnoreNonJsonSourcesAndEmptyBuilders()
	{
		Assert.Empty(new ConfigurationBuilder().GetLoadedSettingsFiles());

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["Key"] = "memory" })
			.AddEnvironmentVariables();

		Assert.Empty(builder.GetLoadedSettingsFiles());
	}

	[Fact]
	public void LoadedFilesIncludeJsonFilesAddedOutsideTheLibrary()
	{
		WriteSetting("extra.json", "extra");
		IConfigurationBuilder builder = new ConfigurationBuilder().AddJsonFile(System.IO.Path.Combine(Dir, "extra.json"));

		Assert.Equal(new[] { System.IO.Path.Combine(Dir, "extra.json") }, builder.GetLoadedSettingsFiles());
	}

	[Fact]
	public void LoadedFilesWorkOnConfigurationManager()
	{
#if NET
		WriteSetting("appsettings.json", "base");
		var manager = new ConfigurationManager();
		manager.AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false);

		Assert.Equal(new[] { System.IO.Path.Combine(Dir, "appsettings.json") }, manager.GetLoadedSettingsFiles());
#endif
	}

	[Fact]
	public void LoadedFilesThrowsOnNullBuilder() =>
		Assert.Throws<ArgumentNullException>(() => ((IConfigurationBuilder)null!).GetLoadedSettingsFiles());

	private sealed class CountingFileProvider : IFileProvider
	{
		private readonly PhysicalFileProvider _inner;

		public CountingFileProvider(string root) => _inner = new PhysicalFileProvider(root);

		public int Listings { get; private set; }

		public IDirectoryContents GetDirectoryContents(string subpath)
		{
			Listings++;
			return _inner.GetDirectoryContents(subpath);
		}

		public int FileReads { get; private set; }

		public IFileInfo GetFileInfo(string subpath)
		{
			FileReads++;
			return _inner.GetFileInfo(subpath);
		}

		public IChangeToken Watch(string filter) => _inner.Watch(filter);
	}

	[Fact]
	public void SettingsFolderIsListedOncePerCall()
	{
		string settings = System.IO.Path.Combine(Dir, "Settings");
		WriteSetting("appsettings.Dev.acct.json", "found", settings);
		var provider = new CountingFileProvider(Dir);
		IConfigurationBuilder builder = new ConfigurationBuilder().SetFileProvider(provider);

		builder.AddEnvironmentSettings(account: "acct", region: "us-east-1", environment: "Dev");
		Assert.Equal(1, provider.Listings);

		builder.AddOverrideSettings(new[] { "a.json", "b.json", "c.json" });
		Assert.Equal(2, provider.Listings);
		Assert.Equal("found", builder.Build()["Key"]);
	}

	[Theory]
	[InlineData("AppSettings.json")]
	[InlineData("APPSETTINGS.JSON")]
	public void BaseFileIsFoundIgnoringCaseAndLoadedByItsRealName(string fileName)
	{
		WriteSetting(fileName, "base");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false);

		Assert.Equal(new[] { fileName }, LoadedJsonFiles(builder));
		Assert.Equal("base", builder.Build()["Key"]);
	}

	[Fact]
	public void BaseFileWithRelativeBasePathIsFoundIgnoringCase()
	{
		WriteSetting("AppSettings.json", "base", System.IO.Path.Combine(Dir, "Settings"));

		IConfiguration config = new ConfigurationBuilder().SetBasePath(Dir).AddApplicationSettings(addEnvironmentVariables: false).Build();

		Assert.Equal("base", config["Key"]);
	}

	[Fact]
	public void BaseFileExactCaseIsPreferredWhenSeveralCaseVariantsExist()
	{
		WriteSetting("AppSettings.json", "other");
		WriteSetting("appsettings.json", "exact");
		// Only a case-sensitive file system (Linux) can hold both names.
		if (System.IO.Directory.GetFiles(Dir).Length < 2) return;

		IConfiguration config = new ConfigurationBuilder().AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false).Build();

		Assert.Equal("exact", config["Key"]);
	}

	[Fact]
	public void MissingBaseFileStillThrowsFileNotFound()
	{
		WriteSetting("appsettings.jsonx", "nope");

		var ex = Assert.Throws<System.IO.FileNotFoundException>(
			() => new ConfigurationBuilder().AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false).Build());
		Assert.Contains("appsettings.json", ex.Message);
	}

	[Fact]
	public void BaseFileIsNotReadWhileFindingHostEnvironment()
	{
		WriteSetting("appsettings.json", "base", System.IO.Path.Combine(Dir, "Settings"));
		var provider = new CountingFileProvider(Dir);
		IConfigurationBuilder builder = new ConfigurationBuilder()
			.SetFileProvider(provider)
			.AddInMemoryCollection(new Dictionary<string, string?> { ["Other"] = "x" });

		builder.AddApplicationSettings(addEnvironmentVariables: false);

		Assert.Equal(0, provider.FileReads);
		Assert.Equal("base", builder.Build()["Key"]);
	}

	[Fact]
	public void EnvironmentKeyInsideBaseFileDoesNotPickTheEnvironment()
	{
		WriteJson("appsettings.json", "{ \"Key\": \"base\", \"environment\": \"Staging\" }");
		WriteSetting("appsettings.Staging.json", "staging");

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?> { ["Other"] = "x" })
			.AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false);

		Assert.Equal("base", builder.Build()["Key"]);
#if NET
		var manager = new ConfigurationManager();
		manager.AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false);
		Assert.Equal("base", manager["Key"]);
#endif
	}

	[Fact]
	public void HostEnvironmentAddedBeforeIsStillUsedByAddApplicationSettings()
	{
		WriteSetting("appsettings.json", "base");
		WriteSetting("appsettings.Staging.json", "staging");

		IConfiguration config = BuilderWithHostEnvironment("Staging").AddApplicationSettings(basePath: Dir, addEnvironmentVariables: false).Build();

		Assert.Equal("staging", config["Key"]);
	}

	[Fact]
	public void MissingSettingsFolderIsSkipped()
	{
		string missing = System.IO.Path.Combine(Dir, "missing");

		Assert.Empty(LoadedJsonFiles(new ConfigurationBuilder().AddEnvironmentSettings(missing, environment: "Dev")));
		Assert.Empty(LoadedJsonFiles(new ConfigurationBuilder().SetBasePath(Dir).AddEnvironmentSettings("missing", environment: "Dev")));
	}
}
