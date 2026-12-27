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
        _ret = true;

        if (!_mustReturnValue)
        {
            if (_sp >= 0)
                throw new InvalidProgramException($"Expected empty stack");
            return;
        }

        _retValue = Pop();

        if (_sp > -1)
            throw new InvalidProgramException($"Stack must be empty apart from return value");
    }

    private void Switch(int index)
    {
        throw new NotImplementedException("switch instruction is not implemented");
    }
}