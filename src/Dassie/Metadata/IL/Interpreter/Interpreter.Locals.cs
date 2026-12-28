using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void Ldarg(int i)
    {
        Push(Frame.Arguments[i]);
    }

    private void Ldarga(int i)
    {
        throw new NotImplementedException();
    }

    private void Starg(int i)
    {
        StackValue sv = Pop();
        Frame.Arguments[i] = sv;
    }

    private void Ldloc(int i)
    {
        Push(Frame.Locals[i]);
    }

    private void Ldloca(int i)
    {
        throw new NotImplementedException();
    }

    private void Stloc(int i)
    {
        StackValue sv = Pop();
        Frame.Locals[i] = sv;
    }
}