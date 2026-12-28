using Dassie.Metadata.IL.Interpreter;
using System.Reflection;
using R = System.Reflection;

namespace Dassie.Metadata.IL.Model;

internal static class PEResolver
{
    public static EntryPoint GetEntryPoint(Assembly assembly, string typeName, string methodName)
    {
        MethodInfo info = assembly.GetType(typeName).GetMethod(methodName);
        return GetEntryPoint(assembly, info);
    }

    public static EntryPoint GetEntryPoint(Assembly assembly, MethodInfo info)
    {
        Method method = GetMethod(info);
        ReflectionMetadataResolver resolver = new(assembly);
        return new(method, resolver);
    }

    public static Method GetMethod(MethodInfo info)
    {
        R.MethodBody mb = info.GetMethodBody();
        byte[] body = mb.GetILAsByteArray();

        Method method = new(
            HasReturn: info.ReturnType != typeof(void),
            MaxStack: mb.MaxStackSize,
            NumLocals: mb.LocalVariables.Count,
            NumArgs: info.GetParameters().Length,
            Body: Decoder.GetMethodBody(body));

        return method;
    }
}