using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class AddCustomJsonFileTests : SettingsTestBase
{
	[Fact]
	public void LoadsExactFileName()
	{
		WriteSetting("custom.json", "exact");

		IConfiguration config = new ConfigurationBuilder().AddCustomJsonFile("custom.json", Dir).Build();

		Assert.Equal("exact", config["Key"]);
	}

	[Fact]
	public void FallsBackToAppSettingsPrefix()
	{
		WriteSetting("appsettings.custom.json", "prefixed");

		IConfiguration config = new ConfigurationBuilder().AddCustomJsonFile("custom.json", Dir).Build();

		Assert.Equal("prefixed", config["Key"]);
	}

	[Fact]
	public void PrefersExactNameAndAddsOnlyOneSource()
	{
		WriteSetting("custom.json", "exact");
		WriteSetting("appsettings.custom.json", "prefixed");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddCustomJsonFile("custom.json", Dir);

		Assert.Equal(new[] { "custom.json" }, LoadedJsonFiles(builder));
		Assert.Equal("exact", builder.Build()["Key"]);
	}

	[Fact]
	public void MissingFileAddsNoSource()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddCustomJsonFile("missing.json", Dir);

		Assert.Empty(builder.Sources);
		Assert.Null(builder.Build()["Key"]);
	}

	[Fact]
	public void MissingBaseFolderAddsNoSource()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddCustomJsonFile("custom.json", Path.Combine(Dir, "does-not-exist"));

		Assert.Empty(builder.Sources);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void AddsOptionalSourceWithRequestedReloadSetting(bool reloadOnChange)
	{
		WriteSetting("custom.json", "exact");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddCustomJsonFile("custom.json", Dir, reloadOnChange);

		JsonConfigurationSource source = Assert.Single(builder.Sources.OfType<JsonConfigurationSource>());
		Assert.True(source.Optional);
		Assert.Equal(reloadOnChange, source.ReloadOnChange);
	}

	[Fact]
	public void InvalidJsonThrowsOnBuild()
	{
		WriteJson("broken.json", "{ \"Key\": ");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddCustomJsonFile("broken.json", Dir);

		Assert.ThrowsAny<System.Exception>(() => builder.Build());
	}

	[Fact]
	public void ReturnsSameBuilderForChaining()
	{
		var builder = new ConfigurationBuilder();

		Assert.Same(builder, builder.AddCustomJsonFile("missing.json", Dir));
	}
}
