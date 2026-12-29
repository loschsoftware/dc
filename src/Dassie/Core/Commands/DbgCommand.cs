using Antlr4.Runtime;
using Antlr4.Runtime.Tree;
using Dassie.Configuration;
using Dassie.Data;
using Dassie.Debugging;
using Dassie.Extensions;
using Dassie.Meta;
using Dassie.Metadata.IL.Binary;
using Dassie.Metadata.IL.Interpreter;
using Dassie.Metadata.IL.Model;
using Dassie.Parser;
using Dassie.Syntax;
using Dassie.Text;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using static Dassie.Helpers.TreeExportHelper;
using A = Dassie.Metadata.IL.Assembler;
using AntlrParser = Antlr4.Runtime.Parser;
using I = Dassie.Metadata.IL.Interpreter;
using Lexer = Antlr4.Runtime.Lexer;
using NewParser = Dassie.Parser.New;

namespace Dassie.Core.Commands;

internal class DebugException(string message) : Exception(message);

internal class DbgCommand : CompilerCommand
{
    private enum TreeKind
    {
        Tokens,
        ParseTree,
        SyntaxTree,
        BoundTree
    }

    internal class TreePrinter
    {
        public static string PrintMermaid(IParseTree tree, Lexer lexer, DassieParser parser)
        {
            Node GetNode(IParseTree tree)
            {
                if (tree is TerminalNodeImpl terminalNode)
                    return new(terminalNode.GetText(), [], [], NodeStyle.Terminal);
                else if (tree is ParserRuleContext ruleContext)
                {
                    List<(string, IReadOnlyList<Node>)> children = [];
                    for (int i = 0; i < tree.ChildCount; i++)
                    {
                        IParseTree child = tree.GetChild(i);
                        string label = $"[{i + 1}]";
                        if (child is ParserRuleContext cr)
                            label = parser.RuleNames[cr.RuleIndex];
                        else if (child is TerminalNodeImpl ct)
                            label = lexer.Vocabulary.GetSymbolicName(ct.Symbol.Type);

                        children.Add((label, [GetNode(child)]));
                    }

                    return new(tree.GetType().Name, Data: [], children);
                }

                return null;
            }

            return ExportMermaid(GetNode(tree));
        }

        public static Node GetNode(SyntaxNode node)
        {
            if (node == null)
                return new("<NULL>", [], [], NodeStyle.Special);

            if (node is SyntaxToken token)
            {
                string text = token.Text;

                if (token.TokenKind == SyntaxKind.EndOfFileToken)
                    text = "<EOF>";

                if (string.IsNullOrEmpty(text))
                    text = " ";

                return new(text, [], [], NodeStyle.Terminal);
            }

            IEnumerable<PropertyInfo> props = node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance);

            List<(string, IReadOnlyList<Node>)> children = [];
            PropertyInfo[] childProperties = props
                .Where(p => p.PropertyType.IsAssignableTo(typeof(SyntaxNode)))
                .Where(p => p.DeclaringType != typeof(SyntaxNode))
                .ToArray();

            foreach (PropertyInfo prop in childProperties)
                children.Add((prop.Name, [GetNode((SyntaxNode)prop.GetValue(node))]));

            PropertyInfo[] arrayProperties = props
                .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition().IsAssignableTo(typeof(IReadOnlyList<>)))
                .Where(p => p.PropertyType.GetGenericArguments()[0].IsAssignableTo(typeof(SyntaxNode)))
                .Where(p => p.DeclaringType != typeof(SyntaxNode) && p.DeclaringType != typeof(SyntaxToken))
                .ToArray();

            foreach (PropertyInfo arrayProp in arrayProperties)
            {
                IReadOnlyList<SyntaxNode> syntaxNodes = (IReadOnlyList<SyntaxNode>)arrayProp.GetValue(node) ?? [];
                IReadOnlyList<Node> nodes = syntaxNodes.Select(n => GetNode(n)).ToList();
                children.Add((arrayProp.Name, nodes));
            }

            PropertyInfo[] syntaxListProperties = props
                .Where(p => p.PropertyType.IsGenericType && p.PropertyType.BaseType == typeof(SeparatedSyntaxList))
                .ToArray();

            foreach (PropertyInfo syntaxListProp in syntaxListProperties)
            {
                IReadOnlyList<SyntaxNode> syntaxNodes = ((SeparatedSyntaxList)syntaxListProp.GetValue(node)).GetChildren().ToList();
                IReadOnlyList<Node> nodes = syntaxNodes.Select(n => GetNode(n)).ToList();
                children.Add((syntaxListProp.Name, nodes));
            }

            return new(node.GetType().Name, Data: [], children);
        }

        public static string PrintMermaid(SyntaxNode node)
        {
            return ExportMermaid(GetNode(node));
        }

        public static string PrintParseTree(IParseTree tree, AntlrParser parser, int indentLevel = 0)
        {
            StringBuilder sb = new();
            PrintNode(tree, parser, indentLevel, sb);
            return sb.ToString();
        }

        private static void PrintNode(IParseTree node, AntlrParser parser, int indentLevel, StringBuilder sb)
        {
            string indent = new(' ', indentLevel * 2);

            if (node is TerminalNodeImpl terminalNode)
                sb.AppendLine($"{indent}\"{terminalNode.GetText()}\"");
            else if (node is ParserRuleContext ruleContext)
            {
                string ruleName = parser.RuleNames[ruleContext.RuleIndex];
                sb.AppendLine($"{indent}{ruleName}");

                for (int i = 0; i < node.ChildCount; i++)
                    PrintNode(node.GetChild(i), parser, indentLevel + 1, sb);
            }
        }

        public static string PrintSyntaxNode(SyntaxNode node, int indentLevel = 0)
        {
            StringBuilder sb = new();
            PrintNode(node, indentLevel, sb);
            return sb.ToString();
        }

        private static void PrintNode(SyntaxNode node, int indentLevel, StringBuilder sb)
        {
            string indent = new(' ', indentLevel * 2);

            if (node is SyntaxToken token)
                sb.AppendLine($"{indent}\"{token.Value}\"");
            else
            {
                sb.AppendLine($"{indent}{node.GetType().Name}");

                foreach (SyntaxNode child in node.GetChildren())
                    PrintNode(child, indentLevel + 1, sb);
            }
        }
    }

    private static DbgCommand _instance;
    public static DbgCommand Instance => _instance ??= new();

    public override string Command => "dbg";

    public override string Description => StringHelper.DbgCommand_Description;
    public override CommandOptions Options => CommandOptions.Hidden | CommandOptions.NoHelpRouting;

    private static readonly Dictionary<string, Func<string[], int>> _commands = new()
    {
        ["fail"] = _ => Fail(),
        ["parse-tree"] = PrintParseTree,
        ["syntax-tree"] = PrintSyntaxTree,
        ["bound-tree"] = PrintBoundTree,
        ["tokens"] = PrintTokens,
        ["fragments"] = PrintFragments,
        ["clear-cache"] = _ => ClearPackageCache(),
        ["clear-temp"] = _ => ClearTempDir(),
        ["print"] = PrintText,
        ["serialize"] = SerializeTree,
        ["cil"] = InterpretCil,
        ["--help"] = _ => PrintCommandList()
    };

    private static int PrintCommandList()
    {
        LogOut.WriteLine(StringHelper.Format(nameof(StringHelper.DbgCommand_AvailableCommands), string.Join($"{Environment.NewLine}    ", ["", .. _commands.Keys])));
        return 0;
    }

    public override int Invoke(string[] args)
    {
        if (args == null || args.Length == 0)
        {
            PrintCommandList();
            return -1;
        }

        if (_commands.TryGetValue(args[0], out Func<string[], int> cmd))
            return cmd(args[1..]);

        LogOut.WriteLine(StringHelper.Format(nameof(StringHelper.DbgCommand_InvalidCommand), args[0]));
        return -1;
    }

    private static int PrintFragments(string[] args)
    {
        if (args.Any(p => !File.Exists(p)))
        {
            foreach (string path in args.Where(p => !File.Exists(p)))
            {
                EmitErrorMessageFormatted(
                    0, 0, 0,
                    DS0049_SourceFileNotFound,
                    nameof(StringHelper.DbgCommand_SourceFileNotFound), [path],
                    CompilerExecutableName);
            }
        }

        CompileCommand.Instance.Invoke([.. args.Where(File.Exists)]);

        foreach (FileContext file in Context.Files)
        {
            Console.WriteLine($"{file.Path}:");

            foreach (Fragment fragment in file.Fragments)
            {
                Console.Write($"    {fragment.Color} ({fragment.Line},{fragment.Column})+{fragment.Length}: ");
                ConsoleOut.WriteLine(fragment.ToolTip);
            }
        }

        return 0;
    }

    private static int Fail()
    {
        throw new DebugException("Exception thrown due to call of 'dbg fail'");
    }

    private static (CommonTokenStream, Lexer, dynamic) GetParser(string source, bool useOldParser)
    {
        ICharStream charStream = CharStreams.fromString(source);

        if (useOldParser)
        {
            DassieLexer lexer = new(charStream);
            CommonTokenStream tokens = new(lexer);
            DassieParser parser = new(tokens);
            return (tokens, lexer, parser);
        }

        NewParser.DassieLexer newLexer = new(charStream);
        CommonTokenStream tokenStream = new(newLexer);
        NewParser.DassieParser newParser = new(tokenStream);
        return (tokenStream, newLexer, newParser);
    }

    private static int Print(TreeKind kind, string[] args)
    {
        if (args == null || args.Length == 0)
        {
            LogOut.WriteLine(StringHelper.DbgCommand_NoFileSpecified);
            return -1;
        }

        bool hasParserArg = args.Any(a => a.StartsWith("--parser:"));
        bool useOldParser = hasParserArg && ((string[])["old", "legacy", "v2"]).Contains(args.First(a => a.StartsWith("--parser:")).Split(':')[1]);

        string text;

        if (args.Contains("-c") && args.Length > args.IndexOf("-c") + 1)
            text = string.Join(" ", args[(args.IndexOf("-c") + 1)..]);
        else
        {
            if (!File.Exists(args[0]))
            {
                LogOut.WriteLine(StringHelper.DbgCommand_FileDoesNotExist);
                return -1;
            }

            text = File.ReadAllText(args[0]);
        }

        (CommonTokenStream stream, Lexer lexer, dynamic parser) = GetParser(text, useOldParser);

        if (kind == TreeKind.ParseTree)
        {
            if (args.Contains("-s") || args.Contains("--string"))
                LogOut.WriteLine(parser.ParseCompilationUnit().ToStringTree(parser));
            else if (args.Contains("-m") || args.Contains("--mermaid"))
                LogOut.WriteLine(TreePrinter.PrintMermaid(parser.ParseCompilationUnit(), lexer, parser));
            else
                LogOut.WriteLine(TreePrinter.PrintParseTree(parser.ParseCompilationUnit(), parser));

            return 0;
        }

        if (kind == TreeKind.SyntaxTree)
        {
            SyntaxTreeGenerator generator = new(stream);
            SyntaxNode node = generator.Visit(parser.ParseCompilationUnit());

            if (args.Contains("-m") || args.Contains("--mermaid"))
                LogOut.WriteLine(TreePrinter.PrintMermaid(node));
            else if (args.Contains("-h") || args.Contains("--html"))
            {
                string outPath = Path.Combine(Path.GetTempPath(), "Dassie", $"{Guid.NewGuid():N}.html");
                File.WriteAllText(outPath, TreeHtmlGenerator.Generate(TreePrinter.GetNode(node)));
                System.Diagnostics.Process.Start(new ProcessStartInfo()
                {
                    UseShellExecute = true,
                    FileName = outPath
                });
            }
            else
                LogOut.WriteLine(TreePrinter.PrintSyntaxNode(node));

            return 0;
        }

        if (kind == TreeKind.BoundTree)
        {
            throw new NotSupportedException();
        }

        // Print tokens
        foreach ((int i, IToken token) in lexer.GetAllTokens().Index())
            LogOut.WriteLine($"#{i + 1} [{token.StartIndex}-{token.StopIndex}] {lexer.Vocabulary.GetSymbolicName(token.Type)}: \"{token.Text}\"");

        return 0;
    }

    private static int PrintParseTree(string[] args)
    {
        return Print(TreeKind.ParseTree, args);
    }

    private static int PrintSyntaxTree(string[] args)
    {
        return Print(TreeKind.SyntaxTree, args);
    }

    private static int PrintBoundTree(string[] args)
    {
        return Print(TreeKind.BoundTree, args);
    }

    private static int PrintTokens(string[] args)
    {
        return Print(TreeKind.Tokens, args);
    }

    private static int ClearPackageCache()
    {
        string packageDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dassie", "Packages");
        if (!Directory.Exists(packageDir))
            return 0;

        Directory.Delete(packageDir, true);
        return 0;
    }

    private static int ClearTempDir()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "Dassie");
        if (!Directory.Exists(tempDir))
            return 0;

        Directory.Delete(tempDir, true);
        return 0;
    }

    private static int PrintText(string[] args)
    {
        string text = string.Join(' ', args);
        _ = ProjectFileSerializer.DassieConfig;

        if (ProjectFileSerializer.MacroParser == null)
        {
            Console.WriteLine(text);
            return 0;
        }

        Console.WriteLine(ProjectFileSerializer.MacroParser.Expand(text).Value);
        return 0;
    }

    private static int SerializeTree(string[] args)
    {
        Document document;

        if (args[0] == "-c" && args[1..] is { } codeArgs)
            document = new("InlineSourceText", string.Join(" ", codeArgs), DocumentKind.SourceText);
        else
            document = Document.FromFile(args[0]);

        SourceText text = SourceText.FromDocument(document);
        SyntaxTree tree = SyntaxTree.Parse(text);
        Console.WriteLine(tree.GetFullText());
        return 0;
    }

    private static readonly Dictionary<string, Func<string[], int>> _cilSubcommands = new()
    {
        ["pe"] = RunILFromPE,
        ["bin"] = RunILFromBinary,
        ["compile"] = CompileIL
    };

    private static int InterpretCil(string[] args)
    {
        if (args?.Length < 1)
        {
            Console.WriteLine($"Subcommand expected.");
            return -1;
        }

        if (!_cilSubcommands.TryGetValue(args[0], out Func<string[], int> cmd))
        {
            Console.WriteLine($"Invalid command '{args[0]}'. Available commands: [{string.Join(", ", _cilSubcommands.Keys)}]");
            return -1;
        }

        return cmd(args[1..]);
    }

    private static int RunILFromPE(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("File path expected.");
            return -1;
        }

        string path = args[0];
        if (!File.Exists(path))
        {
            Console.WriteLine("Specified file does not exist.");
            return -1;
        }

        string entryPoint = null;
        if (args.Length >= 2)
            entryPoint = args[1];

        Assembly asm = Assembly.LoadFile(Path.GetFullPath(path));
        EntryPoint entry;

        if (entryPoint == null)
            entry = PEResolver.GetEntryPoint(asm, asm.EntryPoint);
        else
        {
            string[] parts = entryPoint.Split('.');
            string type = string.Join('.', parts[..^1]);
            entry = PEResolver.GetEntryPoint(asm, type, parts[^1]);
        }

        Run(entry);
        return 0;
    }

    private static int RunILFromBinary(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("File path expected.");
            return -1;
        }

        string path = args[0];
        if (!File.Exists(path))
        {
            Console.WriteLine("Specified file does not exist.");
            return -1;
        }

        StandaloneBinaryFile sbf = SbinReader.ReadFull(File.ReadAllBytes(path));
        if (!sbf.HasEntryPoint)
        {
            Console.WriteLine("Binary specifies no entry point.");
            return -1;
        }

        SbinMetadataResolver resolver = new(sbf);
        Method entry = I.Decoder.DecodeMethod(sbf.Methods.Single(m => m.Index == sbf.EntryPoint).Data);
        Run(new(entry, resolver));
        return 0;
    }

    private static void Run(EntryPoint entry)
    {
        Interpreter interpreter = new(entry.Resolver, entry.Method, null);
        StackValue? result = interpreter.Execute();

        if (result is StackValue v)
        {
            string value;
            if (v.Kind == StackKind.F)
                value = v.AsDouble().ToString();
            else
                value = unchecked((long)v.Value).ToString();

            Console.WriteLine(value);
        }
    }

    private static int CompileIL(string[] args)
    {
        if (args.Length < 1)
        {
            Console.WriteLine("File path expected.");
            return -1;
        }

        string path = args[0];
        if (!File.Exists(path))
        {
            Console.WriteLine("Specified file does not exist.");
            return -1;
        }

        string outPath = Path.ChangeExtension(path, "bin");
        if (args.Length >= 2)
            outPath = args[1];

        string outDir = Path.GetDirectoryName(Path.GetFullPath(outPath));
        Directory.CreateDirectory(outDir);

        List<(ushort Index, Method Method)> defs = [];
        foreach (string line in File.ReadLines(path))
        {
            string[] parts = line.Split(':');
            ushort index = ushort.Parse(parts[0]);
            string defPath = string.Join(':', parts[1..]);

            Method m = A.Encoder.Parse(File.ReadAllText(defPath));
            defs.Add((index, m));
        }

        StandaloneBinaryFile sbf = SbinWriter.MakeBinary(defs.ToArray(), true, defs[0].Index);
        File.WriteAllBytes(outPath, SbinWriter.Write(sbf));
        return 0;
    }
}