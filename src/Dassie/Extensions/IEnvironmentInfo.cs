using Dassie.Configuration;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Dassie.Extensions;

/// <summary>
/// Represents the environment in which a compiler extension is loaded in.
/// </summary>
public interface IEnvironmentInfo
{
    /// <summary>
    /// Retrieves the current compiler configuration.
    /// </summary>
    /// <returns>An instance of <see cref="DassieConfig"/> representing the currently enabled configuration at the time of the call, or <see langword="null"/> if no configuration is set.</returns>
    public DassieConfig Configuration();

    /// <summary>
    /// Retrieves the full set of global configuration properties with their current values.
    /// </summary>
    /// <returns>A dictionary matching every global property with its value.</returns>
    public Dictionary<string, object> GlobalConfiguration();

    /// <summary>
    /// Retrieves the currently loaded extension packages.
    /// </summary>
    /// <returns>An enumerable of compiler extensions that are currently loaded.</returns>
    public IEnumerable<IExtension> InstalledExtensions();

    /// <summary>
    /// Retrieves the current UI culture.
    /// </summary>
    public CultureInfo UICulture { get; }

    /// <summary>
    /// Retrieves a reference to the host assembly that loaded the extension.
    /// </summary>
    public Assembly HostAssembly { get; }

    /// <summary>
    /// Retrieves an installed command by name.
    /// </summary>
    /// <param name="name">The name of the command to look up.</param>
    /// <returns>An instance of the requested command.</returns>
    public ICompilerCommand FindCommand(string name);
}