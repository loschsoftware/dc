namespace Dassie.Metadata.IL.Model;

internal interface IMetadataResolver
{
    public StackValue ResolveString(int token);

    public Method ResolveMethod(int token);
}