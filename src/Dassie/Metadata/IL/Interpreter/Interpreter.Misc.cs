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

    private void PopCallStack()
    {
        _callStack.Pop();

        if (_callStack.Count > 0)
            _frame = _callStack.Peek();
    }

    private void Ret()
    {
        if (!_frame.MustReturnValue)
        {
            if (_frame.SP >= 0)
                throw new InvalidProgramException($"Expected empty stack");

            PopCallStack();
            return;
        }

        StackValue result = Pop();

        if (_frame.SP > -1)
            throw new InvalidProgramException($"Stack must be empty apart from return value");

        PopCallStack();

        if (_callStack.Count > 0)
            Push(result);
        else
            _result = result;
    }

    private void Switch(int index)
    {
        throw new NotImplementedException("switch instruction is not implemented");
    }

    private void Print()
    {
        StackValue sv = Pop();
        Console.WriteLine(sv.Value);
    }
}