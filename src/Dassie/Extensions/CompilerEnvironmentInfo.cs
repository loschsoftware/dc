using Dassie.Cli.Commands;
using Dassie.Configuration;
using Dassie.Configuration.Global;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Dassie.Extensions;

internal class HostAssemblyMarker;

/// <summary>
/// Provides a default implementation of <see cref="IEnvironmentInfo"/>.
/// </summary>
internal class CompilerEnvironmentInfo : IEnvironmentInfo
{
    internal Func<DassieConfig> ConfigurationFunc { get; set; } = () => null;
    internal Func<IEnumerable<IExtension>> ExtensionsFunc { get; set; } = () => [];
    internal Func<CultureInfo> UICultureFunc { get; set; } = () => CultureInfo.InvariantCulture;

    /// <inheritdoc/>
    public DassieConfig Configuration() => ConfigurationFunc();

    /// <inheritdoc/>
    public IEnumerable<IExtension> InstalledExtensions() => ExtensionsFunc();

    /// <inheritdoc/>
    public Dictionary<string, object> GlobalConfiguration()
    {
        return GlobalConfigManager.Properties.Select(t => new KeyValuePair<string, object>(t.Key, t.Value)).ToDictionary();
    }

    /// <inheritdoc/>
    public CultureInfo UICulture => UICultureFunc();

    /// <inheritdoc/>
    public Assembly HostAssembly => typeof(HostAssemblyMarker).Assembly;

    /// <inheritdoc/>
    public ICompilerCommand FindCommand(string name)
        => CommandHandler.GetCommand(name);
}