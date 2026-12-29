using System;
using System.Collections.Generic;

namespace Dassie.Metadata.IL.Model;

internal abstract class CachedMetadataResolver : IMetadataResolver
{
    private readonly Dictionary<int, Method> _methodCache = [];

    protected abstract Method ResolveMethodCore(int token);

    public Method ResolveMethod(int token)
    {
        if (_methodCache.TryGetValue(token, out Method method))
            return method;

        method = ResolveMethodCore(token);
        _methodCache.Add(token, method);
        return method;
    }

    public StackValue ResolveString(int token)
    {
        throw new NotImplementedException();
    }
}