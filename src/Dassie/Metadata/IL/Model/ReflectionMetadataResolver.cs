using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace Dassie.Metadata.IL.Model;

internal class ReflectionMetadataResolver(Assembly assembly) : IMetadataResolver
{
    public Method ResolveMethod(int token)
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

    public StackValue ResolveString(int token)
    {
        throw new NotImplementedException();
    }
}