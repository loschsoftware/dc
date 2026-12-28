using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void Call(int token)
    {
        Method method = _resolver.ResolveMethod(token);

        StackValue[] args = new StackValue[method.NumArgs];
        for (int i = method.NumArgs - 1; i >= 0; i--)
            args[i] = Pop();

        _callStack.Push(new(method, args));
        _frame = _callStack.Peek();
    }

    private void Callvirt(int token)
    {
        throw new NotImplementedException();
    }

    private void Calli(int token)
    {
        throw new NotImplementedException();
    }

    private void Jmp(int token)
    {
        throw new NotImplementedException();
    }
}