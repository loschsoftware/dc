using Dassie.Metadata.IL.Model;
using System;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private void Br(int offset)
    {
        int target = _frame.Instructions[_frame.IP].Offset + offset;

        int index = Array.FindIndex(
            _frame.Instructions,
            inst => inst.Offset == target);

        if (index == -1)
            throw new InvalidProgramException($"Invalid branch target '{target:x4}'.");

        _frame.IP = index;
    }

    private void Brtrue(int offset)
    {
        StackValue v = Pop();
        if (v.Value != 0)
            Br(offset);
    }

    private void Brfalse(int offset)
    {
        StackValue v = Pop();
        if (v.Value == 0)
            Br(offset);
    }

    private void Beq(int offset)
    {
        Ceq();
        Brtrue(offset);
    }

    private void Bge(int offset, bool unordered)
    {
        if (unordered)
            Clt_Un();
        else
            Clt();

        LdcI4(0);
        Ceq();
        Brtrue(offset);
    }

    private void Bgt(int offset, bool unordered)
    {
        if (unordered)
            Cgt_Un();
        else
            Cgt();

        Brtrue(offset);
    }

    private void Ble(int offset, bool unordered)
    {
        if (unordered)
            Cgt_Un();
        else
            Cgt();

        LdcI4(0);
        Ceq();
        Brtrue(offset);
    }

    private void Blt(int offset, bool unordered)
    {
        if (unordered)
            Clt_Un();
        else
            Clt();

        Brtrue(offset);
    }

    private void Bne_un(int offset)
    {
        // TODO: Handle unordered
        Ceq();
        LdcI4(0);
        Ceq();
        Brtrue(offset);
    }
}