using Dassie.Cli.Commands;
using Dassie.Configuration.Global;
using Dassie.Core;
using Dassie.Extensions;
using Dassie.Messages;
using Dassie.Messages.Devices;
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;

namespace Dassie.Cli;

/// <summary>
/// Acts as a container for the application entry point.
/// </summary>
internal class Program
{
    /// <summary>
    /// Initializes core application components.
    /// </summary>
    public static void Initialize()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        ExtensionLoader.Initialize(EnvironmentVariableHelpers.GetBoolEnvVar("DC_SAFE_MODE"));
        GlobalConfigManager.Initialize();
        StringHelper.Initialize();

#if DEBUG
        InitializeDebugger();
#endif
    }

    private static void InitializeDebugger()
    {
        if (!EnvironmentVariableHelpers.GetBoolEnvVar("DC_LAUNCH_DEBUGGER"))
            return;

        if (OperatingSystem.IsWindows() && Debugger.Launch())
            return;

        Console.WriteLine($"Waiting for debugger, PID {Environment.ProcessId}.");
        while (!Debugger.IsAttached)
            Thread.Sleep(100);

        Debugger.Break();
    }

    /// <summary>
    /// The application entry point.
    /// </summary>
    /// <param name="args">The command-line arguments passed to the process.</param>
    /// <returns>The exit code of the process.</returns>
    [EntryPoint]
    public static int Main(string[] args)
    {
        int exit = 0;

        try
        {
            Initialize();
            CommandHandler.HandleCommandLineArguments(args);
        }
        catch (Exception ex)
        {
            bool verbose = EmitBuildLogMessageFormatted(nameof(StringHelper.Program_UnhandledExceptionBuildLogMessage), [ex], 2);

            if (!EmittedMessages.Any(m => m.Severity == Severity.Error))
                EmitErrorMessageFormatted(0, 0, 0, DS0001_UnknownError, nameof(StringHelper.Program_UnhandledExceptionError), [ex.GetType()], CompilerExecutableName);

            ConsoleHelper.PrintException(ex, verbose);

            if (Debugger.IsAttached)
                throw;
        }

        if (EmittedMessages.Any(m => m.Severity == Severity.Error))
            exit = (int)EmittedMessages.First(m => m.Severity == Severity.Error).Code;

        Exit(exit);
        return exit;
    }

    /// <summary>
    /// Unloads all extensions and exits the application.
    /// </summary>
    /// <param name="errorCode">The application exit code.</param>
    public static void Exit(int errorCode)
    {
        ExtensionLoader.UnloadAll();
        TextWriterBuildLogDevice.InfoOut?.Dispose();
        TextWriterBuildLogDevice.WarnOut?.Dispose();
        TextWriterBuildLogDevice.ErrorOut?.Dispose();
        Environment.Exit(errorCode);
    }
}