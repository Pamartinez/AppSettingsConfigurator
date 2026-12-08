# AppSettingsConfigurator

**What it does, in one sentence:** you put your app's settings in a few small JSON files, and this library automatically loads the right ones depending on where the app is running: Development or Production, which AWS account, which region.

**Works with:** .NET Framework 4.6.1 or newer, and every .NET Core / .NET 5+ version (8, 9, 10…).

**Quick start:**

```bash
dotnet add package AppSettingsConfigurator
```

```csharp
using AppSettingsConfigurator;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddApplicationSettings(builder.Environment, o => o.AddEnvironmentVariables = false);
```

Put `appsettings.json` (required) and any `appsettings.{environment}.json` files in a `Settings` folder that gets copied to the build output. The full walkthrough is in [Section 3](#3-set-it-up-in-5-steps).

---

## Contents

1. [Why would I use this?](#1-why-would-i-use-this)
2. [Words used in this guide](#2-words-used-in-this-guide)
3. [Set it up in 5 steps](#3-set-it-up-in-5-steps)
4. [Which files get loaded?](#4-which-files-get-loaded)
5. [A complete example](#5-a-complete-example)
6. [Telling the library the environment, account and region](#6-telling-the-library-the-environment-account-and-region)
7. [Code examples for different kinds of apps](#7-code-examples-for-different-kinds-of-apps)
8. [All options](#8-all-options)
9. [Something isn't working](#9-something-isnt-working)
10. [FAQ](#10-faq)
11. [For contributors: build and test](#11-for-contributors-build-and-test)

---

## 1. Why would I use this?

Most apps need **different settings in different places**:

- On your laptop, the app talks to `https://localhost:5001`.
- In Production, it talks to `https://api.example.com`.
- In the `us-east-1` region, the timeout should be shorter.

Without this library, you write that "which file do I load?" code yourself in every app. With it, you just name your files correctly, and the library does the rest.

### What you'd otherwise hand-roll

The built-in `ConfigurationBuilder` gives you the pieces, but you still have to wire them up, and the same small mistakes show up from app to app:

- **A pile of `AddJsonFile` calls.** Covering environment, account and region means up to nine files in a specific order (see [Section 4](#4-which-files-get-loaded)). This library adds them in a fixed, documented order and skips any that don't exist.
- **Files that "exist" but never load.** A common hand-rolled check is `File.Exists("Settings/x.json")`, which looks in the current working directory. `AddJsonFile` loads from the builder's base path (usually the app folder). When those differ, as with services, tests, or `dotnet run` from another folder, files are silently skipped. This library checks against the same base path `AddJsonFile` uses.
- **The wrong environment.** Reading the environment name from configuration lets a stray `ENVIRONMENT` variable win over the host's real environment. Passing `builder.Environment` makes the library use the host's environment name.
- **Environment variables loaded twice.** Calling `AddEnvironmentVariables()` again on a host that already added them puts them above command-line arguments. The `AddEnvironmentVariables` option lets you turn that off.
- **Copy-pasted setup.** One call, `AddApplicationSettings(...)`, replaces the setup block you'd otherwise copy into every project. Behavior stays the same across apps, and fixes land in one place.

### What you get

- One line in `Program.cs` for ASP.NET Core, worker services, console apps and .NET Framework apps.
- Files only need the settings that differ; everything else comes from earlier files.
- Optional AWS account and region layers, picked up from the `Account` and `Region` environment variables if you don't set them in code.
- Extra override files (like a git-ignored `local.json`) that are skipped when they're missing.
- Targets .NET Standard 2.0, .NET Framework 4.8, and .NET 8, 9 and 10. It only depends on the standard `Microsoft.Extensions.Configuration.Json`, `Microsoft.Extensions.Configuration.EnvironmentVariables` and `Microsoft.Extensions.Hosting.Abstractions` packages.

---

## 2. Words used in this guide

| Word | What it means |
|---|---|
| **Setting** | One value your app reads, like `Api:BaseUrl`. The `:` means "inside", so `Api:BaseUrl` is `BaseUrl` inside `Api`. |
| **Settings file** | A `.json` file with settings in it. |
| **Environment** | *Where* the app runs, for example `Development`, `Staging` or `Production`. You choose the names. |
| **Account** | An AWS account name, for example `retail`. Optional. |
| **Region** | An AWS region, for example `us-east-1`. Optional. |
| **Override** | When two files contain the same setting, the file loaded **later** wins. Its value "overrides" the earlier one. |
| **Environment variable** | A value set on the machine or container, outside your code. Not the same thing as "environment" above. |
| **Host** | The object that starts your app in ASP.NET Core or worker services: `WebApplication.CreateBuilder(...)` or `Host.CreateApplicationBuilder(...)`. Console apps and old .NET Framework apps usually don't have one. |

---

## 3. Set it up in 5 steps

### Step 1: Add the library to your app

Install the [NuGet package](https://www.nuget.org/packages/AppSettingsConfigurator):

```bash
dotnet add package AppSettingsConfigurator
```

### Step 2: Create a folder called `Settings`

Create it in your app's project folder, next to your `.csproj`.

### Step 3: Add `appsettings.json` to that folder

**This file is required.** The app won't start without it. Put the settings every environment shares in it:

```json
{
  "Api": {
    "BaseUrl": "https://localhost:5001",
    "TimeoutSeconds": 30
  }
}
```

### Step 4: Make sure the files are copied when you build

Add this to your app's `.csproj` file:

```xml
<ItemGroup>
  <None Update="Settings\**\*.json" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

> ⚠️ **Don't skip this step.** Without it, the files stay in your project folder, the app can't find them, and it fails with "file not found".

### Step 5: Add one line of code

Open `Program.cs`:

```csharp
using AppSettingsConfigurator;                  // 1. add this at the top

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddApplicationSettings(   // 2. add this line
    builder.Environment,
    o => o.AddEnvironmentVariables = false);

var app = builder.Build();
```

Then read a setting anywhere you normally would:

```csharp
string? url = builder.Configuration["Api:BaseUrl"];
```

✅ **Done.** Now add more files (next section) whenever you need different values somewhere.

> Not using ASP.NET Core? See [Section 7](#7-code-examples-for-different-kinds-of-apps) for console and .NET Framework apps.

---

## 4. Which files get loaded?

The library looks for files with these names, **from top to bottom**. If a file doesn't exist, it's simply skipped; that's not an error. When the same setting appears in more than one file, **the lower one in this list wins**.

| Order | File name | Loaded when… |
|---|---|---|
| 1 | `appsettings.json` | always (**must exist**) |
| 2 | `appsettings.common.json` | always |
| 3 | `appsettings.{account}.json` | an account is set |
| 4 | `appsettings.{region}.json` | a region is set |
| 5 | `appsettings.{account}.{region}.json` | account **and** region are set |
| 6 | `appsettings.{environment}.json` | an environment is set |
| 7 | `appsettings.{environment}.{account}.json` | environment **and** account are set |
| 8 | `appsettings.{environment}.{region}.json` | environment **and** region are set |
| 9 | `appsettings.{environment}.{account}.{region}.json` | all three are set |
| 10 | your extra files ("override files"), **by the exact name you give** | if you list any |
| 11 | environment variables | always, unless you turn them off |

Replace the `{…}` parts with real values. For environment `Production`, account `retail` and region `us-east-1`:

- `appsettings.{environment}.json` → `appsettings.Production.json`
- `appsettings.{environment}.{region}.json` → `appsettings.Production.us-east-1.json`

**Tips:**
- You don't need all these files. Most apps only use `appsettings.json` plus one file per environment (`appsettings.Development.json`, `appsettings.Production.json`).
- A file only needs the settings that are **different**. Everything else comes from the files loaded before it.
- Name files in rows 2-9 with the `appsettings.` prefix, as in the table. The short name without it (`Production.json`) also works, for older projects, but if both exist only the `appsettings.` one is loaded. Pick one style; don't keep both.
- Need a file with a different name, like `Production.us-east-1.json`? Add it as an extra file (row 10). Extra files are loaded by exactly the name you give, with no `appsettings.` added. See [Section 7](#7-code-examples-for-different-kinds-of-apps).
- Upper and lower case don't matter for any of the files in rows 1-10: environment `Development` also finds `appsettings.development.json`, and `AppSettings.json` works as the base file, on Linux too. If two files differ only by case (possible on Linux), the one that matches exactly wins.
- To see which files were really loaded, call `GetLoadedSettingsFiles()` (see [Section 9](#9-something-isnt-working)).

---

## 5. A complete example

**Your files:**

```
Settings/
├── appsettings.json
├── appsettings.Development.json
├── appsettings.Production.json
└── appsettings.Production.us-east-1.json
```

**`appsettings.json`**, the base for everyone:
```json
{ "Api": { "BaseUrl": "https://localhost:5001", "TimeoutSeconds": 30 } }
```

**`appsettings.Production.json`**, which only changes the URL:
```json
{ "Api": { "BaseUrl": "https://api.example.com" } }
```

**`appsettings.Production.us-east-1.json`**, which only changes the timeout:
```json
{ "Api": { "TimeoutSeconds": 10 } }
```

**What the app sees:**

| Where it runs | `Api:BaseUrl` | `Api:TimeoutSeconds` | Files loaded |
|---|---|---|---|
| Development | `https://localhost:5001` | `30` | `appsettings.json`, `appsettings.Development.json` |
| Production, `us-west-2` | `https://api.example.com` | `30` | `appsettings.json`, `appsettings.Production.json` |
| Production, `us-east-1` | `https://api.example.com` | `10` | `appsettings.json`, `appsettings.Production.json`, `appsettings.Production.us-east-1.json` |

---

## 6. Telling the library the environment, account and region

You can **pass them in code** (see the next section), or **leave them out** and let the library find them. When you leave one out, it checks these places in this order:

| Value | Where it looks (first one found wins) |
|---|---|
| **Environment** | 1. `ASPNETCORE_ENVIRONMENT` environment variable<br>2. `DOTNET_ENVIRONMENT` environment variable<br>3. an `environment` setting already added to the builder, such as the host's environment (`dotnet run -- --environment Staging`). This only works on a host (`builder.Configuration`); with a plain `new ConfigurationBuilder()`, pass the environment or set one of the variables. |
| **Account** | the `Account` environment variable |
| **Region** | the `Region` environment variable |

If nothing is found, the files that need that value are skipped. That's not an error.

**Values you pass in code always win.**

### How do I set an environment variable?

| Where | How |
|---|---|
| Windows PowerShell | `$env:ASPNETCORE_ENVIRONMENT = "Development"` |
| Windows Command Prompt | `set ASPNETCORE_ENVIRONMENT=Development` |
| Mac / Linux | `export ASPNETCORE_ENVIRONMENT=Development` |
| Visual Studio / `dotnet run` | in `Properties/launchSettings.json`, under `"environmentVariables"` |
| Docker | `-e ASPNETCORE_ENVIRONMENT=Production` |

> ⚠️ **If you have a host, always pass `builder.Environment`**, as in Step 5. Some machines and containers have a variable called just `ENVIRONMENT` set for an unrelated reason. Without `builder.Environment`, that variable can make the library load the wrong environment's files.

---

## 7. Code examples for different kinds of apps

First, add `using AppSettingsConfigurator;` at the top of the file.

### A. ASP.NET Core website or API, or a worker service (has a host)

```csharp
var builder = WebApplication.CreateBuilder(args);       // worker service: Host.CreateApplicationBuilder(args)

builder.Configuration.AddApplicationSettings(builder.Environment, o =>
{
    o.Account = "retail";                    // optional
    o.Region = "us-east-1";                  // optional
    o.OverrideFilePaths.Add("local.json");   // optional extra file, loaded last
    o.AddEnvironmentVariables = false;       // keep this with a host
});
```

> **Why `AddEnvironmentVariables = false`?** The host already loads environment variables and command-line arguments for you. Loading environment variables again would place them above command-line arguments, so things like `--Api:TimeoutSeconds=5` would stop working.

### B. Console app or .NET Framework app (no host)

```csharp
IConfiguration config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)   // the folder your .exe is in
    .AddApplicationSettings(o =>
    {
        o.Environment = "Production";
        o.Account = "retail";
        o.Region = "us-east-1";
    })
    .Build();

string? url = config["Api:BaseUrl"];
```

Here, leave `AddEnvironmentVariables` alone. There's no host, so you *want* the library to add them.

### C. Same thing, without the `o => { }` style

```csharp
configBuilder.AddApplicationSettings(
    overrideFilePaths: new[] { "local.json" },
    basePath: "Settings",
    account: "retail",
    region: "us-east-1",
    environment: "Production",
    reloadOnChange: true,
    addEnvironmentVariables: false);
```

### D. Only some of the steps

```csharp
// Only the files in rows 2-9 of the table: no appsettings.json, no extra files, no environment variables
configBuilder.AddEnvironmentSettings(basePath: "Settings", account: "retail", region: "us-east-1", environment: "Production");

// Only your own list of files, in order, by their exact names (no "appsettings." is added)
configBuilder.AddOverrideSettings(new[] { "Production.us-east-1.json", "local.json" }, basePath: "Settings");
```

---

## 8. All options

| Option | If you don't set it | What it does |
|---|---|---|
| `BasePath` | `"Settings"` | The folder your JSON files are in, relative to your app's folder. |
| `Environment` | looked up automatically ([Section 6](#6-telling-the-library-the-environment-account-and-region)) | `Development`, `Production`, … With `builder.Environment`, the host's environment is used. |
| `Account` | `Account` environment variable | AWS account name. |
| `Region` | `Region` environment variable | AWS region. |
| `OverrideFilePaths` | none | Extra files, loaded after everything else, in the order you add them, by their **exact** name. |
| `ReloadOnChange` | `false` | If `true`, a changed file is re-read while the app is running, with no restart. A file that doesn't exist yet is watched too, so creating it later loads it (name it `appsettings.{name}.json`, or the exact extra-file name). |
| `AddEnvironmentVariables` | `true` | Loads environment variables last. **Set it to `false` if you have a host.** |

---

## 9. Something isn't working

**First, check which files were loaded.** `GetLoadedSettingsFiles()` lists the full path of every JSON settings file that was found, in load order (later files win):

```csharp
foreach (string file in builder.Configuration.GetLoadedSettingsFiles())
    Console.WriteLine($"Loaded settings: {file}");
```

| Problem | Most likely cause | Fix |
|---|---|---|
| App crashes with **`FileNotFoundException`** mentioning `appsettings.json` | The file isn't in the build output | Do [Step 4](#step-4-make-sure-the-files-are-copied-when-you-build). Then check that `bin/Debug/<framework>/Settings/appsettings.json` exists. |
| My `Production.json` values are **ignored** | An `appsettings.Production.json` also exists, and it wins | Keep only one of the two files. |
| My `appsettings.Production.json` values are **ignored** | The environment isn't set, or is spelled differently | Print `builder.Environment.EnvironmentName` and make sure it matches the file name exactly. |
| The **wrong** environment's file is loaded | A stray `ENVIRONMENT` environment variable | Pass `builder.Environment`, as in [Step 5](#step-5-add-one-line-of-code). |
| Works on Windows, **not on Linux or Docker** | The `Settings` files aren't copied into the image, or the `Settings` folder name differs in case (folder names still must match exactly) | Check the list from `GetLoadedSettingsFiles()`, and that the folder in the image is named exactly as `BasePath`. |
| **`--Key=value` command-line args don't work** | Environment variables were added twice | Set `o.AddEnvironmentVariables = false` when you have a host. |
| A file I **created while the app was running** isn't picked up | `ReloadOnChange` is off, or the new file's name doesn't match the watched name | Turn on `ReloadOnChange`, and name the new file exactly `appsettings.{name}.json`, with the same case as the environment, account or region. Otherwise, restart the app. |
| `../shared.json` in my extra files is **ignored** | Relative paths can't leave the settings folder | Use the full path, for example `C:\config\shared.json`. |
| Crash with an error about **JSON** or **format** | A typo in a JSON file: a missing comma, quote or bracket | Paste the file into a JSON checker and fix the error it reports. |

---

## 10. FAQ

**Do I need to create every file in the table?**
No. Only `appsettings.json` is required. Create the others only when you need different values.

**Do I have to use AWS?**
No. Account and region are optional. If you don't set them, those files are skipped.

**Can I put a secret, like a password, in these files?**
Don't. These files usually get committed to git. Put secrets in environment variables or a secret store.

**How do I override one nested setting with an environment variable?**
Use two underscores for each `:`. For example, `Api__TimeoutSeconds=5` overrides `Api:TimeoutSeconds`.

**Can I use a folder other than `Settings`?**
Yes. Set `o.BasePath = "Config"`, or any other folder name.

**What if I add `local.json` to my extra files but it doesn't exist?**
Nothing happens; it's skipped. That makes it handy for personal settings that only exist on your machine. Add it to `.gitignore`.

---

## 11. For contributors: build and test

You need the .NET 10 SDK, plus the .NET 8 and .NET 9 runtimes to run every test.

```bash
dotnet build -warnaserror
dotnet test
```

Tests run on .NET Framework 4.8, .NET 8, .NET 9 and .NET 10. Package versions live in `Directory.Packages.props`, pinned per framework.
