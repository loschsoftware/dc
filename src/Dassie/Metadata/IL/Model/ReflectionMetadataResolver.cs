using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace Dassie.Metadata.IL.Model;

internal sealed class ReflectionMetadataResolver(Assembly assembly) : CachedMetadataResolver
{
    protected override Method ResolveMethodCore(int token)
    {
        EntityHandle handle = MetadataTokens.EntityHandle(token);

        switch (handle.Kind)
        {
            case HandleKind.MethodDefinition:
                MethodInfo info = (MethodInfo)assembly.ManifestModule.ResolveMethod(token);
                return PEResolver.GetMethod(info);

            default:
                throw new NotImplementedException("Handle kind not implemented");
        }
    }
}