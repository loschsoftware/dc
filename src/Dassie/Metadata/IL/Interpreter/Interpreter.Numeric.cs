using Dassie.Metadata.IL.Model;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void LdcI4(ulong operand)
    {
        Push(new(StackKind.Int32, operand));
    }

    private void LdcI8(ulong operand)
    {
        Push(new(StackKind.Int64, operand));
    }

    private void LdcR4(ulong operand)
    {
        Push(new(StackKind.F, operand));
    }

    private void LdcR8(ulong operand)
    {
        Push(new(StackKind.F, operand));
    }
}