using Dassie.Metadata.IL.Interpreter;
using Dassie.Metadata.IL.Model;
using System.Linq;

namespace Dassie.Metadata.IL.Binary;

internal sealed class SbinMetadataResolver(StandaloneBinaryFile sbf) : CachedMetadataResolver
{
    protected override Method ResolveMethodCore(int token)
    {
        Method method = Decoder.DecodeMethod(sbf.Methods.Single(m => m.Index == token).Data);
        return method;
    }
}