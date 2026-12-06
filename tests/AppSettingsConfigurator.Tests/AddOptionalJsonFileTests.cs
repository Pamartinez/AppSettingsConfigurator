using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class AddOptionalJsonFileTests : SettingsTestBase
{
	[Fact]
	public void LoadsExactFileName()
	{
		WriteSetting("custom.json", "exact");

		IConfiguration config = new ConfigurationBuilder().AddOptionalJsonFile("custom.json", Dir).Build();

		Assert.Equal("exact", config["Key"]);
	}

	[Fact]
	public void DoesNotAddAppSettingsPrefix()
	{
		WriteSetting("appsettings.custom.json", "prefixed");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddOptionalJsonFile("custom.json", Dir);

		Assert.Empty(builder.Sources);
	}

	[Fact]
	public void MissingFileAddsNoSource()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddOptionalJsonFile("missing.json", Dir);

		Assert.Empty(builder.Sources);
		Assert.Null(builder.Build()["Key"]);
	}

	[Fact]
	public void MissingBaseFolderAddsNoSource()
	{
		IConfigurationBuilder builder = new ConfigurationBuilder().AddOptionalJsonFile("custom.json", Path.Combine(Dir, "does-not-exist"));

		Assert.Empty(builder.Sources);
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void AddsOptionalSourceWithRequestedReloadSetting(bool reloadOnChange)
	{
		WriteSetting("custom.json", "exact");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddOptionalJsonFile("custom.json", Dir, reloadOnChange);

		JsonConfigurationSource source = Assert.Single(builder.Sources.OfType<JsonConfigurationSource>());
		Assert.True(source.Optional);
		Assert.Equal(reloadOnChange, source.ReloadOnChange);
	}

	[Fact]
	public void InvalidJsonThrowsOnBuild()
	{
		WriteJson("broken.json", "{ \"Key\": ");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddOptionalJsonFile("broken.json", Dir);

		Assert.ThrowsAny<System.Exception>(() => builder.Build());
	}

	[Fact]
	public void ReturnsSameBuilderForChaining()
	{
		var builder = new ConfigurationBuilder();

		Assert.Same(builder, builder.AddOptionalJsonFile("missing.json", Dir));
	}
}
