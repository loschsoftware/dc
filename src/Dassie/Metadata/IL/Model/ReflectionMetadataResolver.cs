using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace Dassie.Metadata.IL.Model;

internal class ReflectionMetadataResolver(Assembly assembly) : IMetadataResolver
{
    private readonly Dictionary<int, Method> _methodCache = [];

    public Method ResolveMethod(int token)
    {
        if (_methodCache.TryGetValue(token, out Method method))
            return method;

        EntityHandle handle = MetadataTokens.EntityHandle(token);

        switch (handle.Kind)
        {
            case HandleKind.MethodDefinition:
                MethodInfo info = (MethodInfo)assembly.ManifestModule.ResolveMethod(token);
                method = PEResolver.GetMethod(info);
                _methodCache.Add(token, method);
                return method;

            default:
                throw new NotImplementedException("Handle kind not implemented");
        }
    }

    public StackValue ResolveString(int token)
    {
        throw new NotImplementedException();
    }
}