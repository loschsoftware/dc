using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void Ldarg(int i)
    {
        Push(_frame.Arguments[i]);
    }

    private void Ldarga(int i)
    {
        throw new NotImplementedException();
    }

    private void Starg(int i)
    {
        StackValue sv = Pop();
        _frame.Arguments[i] = sv;
    }

    private void Ldloc(int i)
    {
        Push(_frame.Locals[i]);
    }

    private void Ldloca(int i)
    {
        throw new NotImplementedException();
    }

    private void Stloc(int i)
    {
        StackValue sv = Pop();
        _frame.Locals[i] = sv;
    }
}