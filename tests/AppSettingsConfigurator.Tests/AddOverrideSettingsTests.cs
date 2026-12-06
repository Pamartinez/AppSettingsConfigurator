using System.IO;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AppSettingsConfigurator.Tests;

public sealed class AddOverrideSettingsTests : SettingsTestBase
{
	[Fact]
	public void LaterFilesOverrideEarlierOnes()
	{
		WriteSetting("first.json", "first");
		WriteSetting("second.json", "second");

		IConfiguration config = new ConfigurationBuilder().AddOverrideSettings(new[] { "first.json", "second.json" }, Dir).Build();

		Assert.Equal("second", config["Key"]);
		Assert.Equal("loaded", config["first.json"]);
	}

	[Fact]
	public void LoadsExactNameWithoutAddingPrefix()
	{
		WriteSetting("Production.us-east-1.json", "exact");
		WriteSetting("appsettings.Production.us-east-1.json", "prefixed");
		WriteSetting("appsettings.local.json", "prefixed-local");

		IConfigurationBuilder builder = new ConfigurationBuilder()
			.AddOverrideSettings(new[] { "Production.us-east-1.json", "local.json" }, Dir);

		Assert.Equal(new[] { "Production.us-east-1.json" }, LoadedJsonFiles(builder));
		Assert.Equal("exact", builder.Build()["Key"]);
	}

	[Fact]
	public void MissingFilesAreSkipped()
	{
		WriteSetting("present.json", "present");

		IConfigurationBuilder builder = new ConfigurationBuilder().AddOverrideSettings(new[] { "missing.json", "present.json" }, Dir);

		Assert.Equal(new[] { "present.json" }, LoadedJsonFiles(builder));
	}

	[Fact]
	public void NullOrEmptyListAddsNothing()
	{
		Assert.Empty(new ConfigurationBuilder().AddOverrideSettings(null, Dir).Sources);
		Assert.Empty(new ConfigurationBuilder().AddOverrideSettings(new string[0], Dir).Sources);
	}

	[Fact]
	public void AbsolutePathIgnoresBasePath()
	{
		string elsewhere = Path.Combine(Dir, "elsewhere");
		WriteSetting("abs.json", "absolute", elsewhere);

		IConfiguration config = new ConfigurationBuilder()
			.AddOverrideSettings(new[] { Path.Combine(elsewhere, "abs.json") }, Path.Combine(Dir, "unused"))
			.Build();

		Assert.Equal("absolute", config["Key"]);
	}

	[Fact]
	public void RelativeBasePathResolvesAgainstBuilderBasePath()
	{
		WriteSetting("override.json", "override", Path.Combine(Dir, "Settings"));

		IConfiguration config = new ConfigurationBuilder()
			.SetBasePath(Dir)
			.AddOverrideSettings(new[] { "override.json" })
			.Build();

		Assert.Equal("override", config["Key"]);
	}

	[Fact]
	public void ReturnsSameBuilderForChaining()
	{
		var builder = new ConfigurationBuilder();

		Assert.Same(builder, builder.AddOverrideSettings(null, Dir));
	}
}
