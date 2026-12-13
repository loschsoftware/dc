namespace Dassie.Data;

/// <summary>
/// Represents the type of a document.
/// </summary>
public enum DocumentKind
{
    /// <summary>
    /// Dassie source code.
    /// </summary>
    SourceText,
    /// <summary>
    /// A Dassie script.
    /// </summary>
    Script,
    /// <summary>
    /// An embedded resource.
    /// </summary>
    Resource,
    /// <summary>
    /// An auxiliary document used during the compilation.
    /// </summary>
    Auxiliary,
    /// <summary>
    /// Raw data not otherwise classified.
    /// </summary>
    Data
}

/// <summary>
/// Represents a logical document of data, such as Dassie source code.
/// Most commonly, this corresponds to a file in a file system.
/// </summary>
public sealed record Document
{
    internal readonly union DocumentData(string, byte[]);
    private readonly DocumentData _data;

    /// <summary>
    /// The identifier of the document, most commonly a file name.
    /// </summary>
    public string SymbolicName { get; }

    /// <summary>
    /// The type of the document.
    /// </summary>
    public DocumentKind Kind { get; }

    /// <summary>
    /// The text of the document.
    /// </summary>
    public string Text => _data.Value as string;

    /// <summary>
    /// The data of the document.
    /// </summary>
    public byte[] Data => _data.Value as byte[];

    internal Document(string name, DocumentData text, DocumentKind kind)
    {
        SymbolicName = name;
        _data = text;
        Kind = kind;
    }

    /// <summary>
    /// Initializes a new <see cref="Document"/> based on the specified file.
    /// </summary>
    /// <param name="path">The path to the file.</param>
    /// <returns>A new instance of <see cref="Document"/> with <see cref="Kind"/> set to <see cref="DocumentKind.SourceText"/>, based on the specified file.</returns>
    public static Document FromFile(string path) => new(path, File.ReadAllText(path), DocumentKind.SourceText);
}