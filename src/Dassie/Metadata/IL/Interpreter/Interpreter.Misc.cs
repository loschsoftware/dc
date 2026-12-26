using Dassie.Metadata.IL.Model;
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
}