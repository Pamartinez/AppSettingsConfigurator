using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Xunit;

namespace AppSettingsConfigurator.Tests;

// Tests mutate process-wide environment variables, so they must not run in parallel.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnvironmentVariableCollection
{
	public const string Name = "EnvironmentVariables";
}

[Collection(EnvironmentVariableCollection.Name)]
public abstract class SettingsTestBase : IDisposable
{
	protected const string TestVar = "ASC_TEST_Key";

	private static readonly string[] EnvVarNames =
	{
		"Account", "Region", "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT", "ENVIRONMENT", TestVar, "ASC_TEST_Section__Nested"
	};

	private readonly Dictionary<string, string?> _savedEnv = new();

	protected SettingsTestBase()
	{
		Directory.CreateDirectory(Dir);
		foreach (string name in EnvVarNames)
		{
			_savedEnv[name] = Environment.GetEnvironmentVariable(name);
			Environment.SetEnvironmentVariable(name, null);
		}
	}

	protected string Dir { get; } = Path.Combine(Path.GetTempPath(), "asc-tests-" + Guid.NewGuid().ToString("N"));

	public void Dispose()
	{
		foreach (KeyValuePair<string, string?> pair in _savedEnv) Environment.SetEnvironmentVariable(pair.Key, pair.Value);
		Directory.Delete(Dir, true);
	}

	/// <summary>Writes <c>{ "Key": value, "{fileName}": "loaded" }</c>, so a test can check both the winner and which files loaded.</summary>
	protected void WriteSetting(string fileName, string value, string? folder = null)
	{
		string dir = folder ?? Dir;
		Directory.CreateDirectory(dir);
		File.WriteAllText(Path.Combine(dir, fileName), $"{{ \"Key\": \"{value}\", \"{fileName}\": \"loaded\" }}");
	}

	protected void WriteJson(string fileName, string json) => File.WriteAllText(Path.Combine(Dir, fileName), json);

	/// <summary>JSON sources whose file exists, so the placeholders reload adds for missing files are left out.</summary>
	protected static string[] LoadedJsonFiles(IConfigurationBuilder builder) =>
		builder.Sources.OfType<JsonConfigurationSource>()
			.Where(s => (s.FileProvider ?? builder.GetFileProvider()).GetFileInfo(s.Path!).Exists)
			.Select(s => Path.GetFileName(s.Path!)).ToArray();

	protected static string[] RegisteredJsonFiles(IConfigurationBuilder builder) =>
		builder.Sources.OfType<JsonConfigurationSource>().Select(s => Path.GetFileName(s.Path!)).ToArray();
}
