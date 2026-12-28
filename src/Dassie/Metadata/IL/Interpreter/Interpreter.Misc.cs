using Dassie.Metadata.IL.Model;
using System;
using System.Diagnostics;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void Nop() { }

    private void Dup()
    {
        Push(Peek());
    }

    private void Break()
    {
        Debugger.Break();
    }

    private void Ldnull()
    {
        Push(new(StackKind.O, 0));
    }

    private void Ldstr(ulong operand)
    {
        // TODO
        Push(new(StackKind.O, 0));
    }

    private void Ret()
    {
        if (!Frame.MustReturnValue)
        {
            if (Frame.SP >= 0)
                throw new InvalidProgramException($"Expected empty stack");
            return;
        }

        _result = Pop();

        if (Frame.SP > -1)
            throw new InvalidProgramException($"Stack must be empty apart from return value");

        _callStack.Pop();
    }

    private void Switch(int index)
    {
        throw new NotImplementedException("switch instruction is not implemented");
    }
}