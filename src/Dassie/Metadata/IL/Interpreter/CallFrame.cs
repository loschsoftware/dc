using Dassie.Metadata.IL.Model;

namespace Dassie.Metadata.IL.Interpreter;

internal sealed class CallFrame
{
    public readonly Method Method;
    public readonly Instruction[] Instructions;
    public readonly byte[] JumpTableData;
    public readonly StackValue[] Stack;

    public readonly StackValue[] Locals;
    public readonly StackValue[] Arguments;

    public int IP = 0;
    public int SP = -1;

    public bool MustReturnValue =>
        Method.HasReturn;

    public CallFrame(Method method, StackValue[] arguments)
    {
        Method = method;
        Instructions = method.Body.Instructions;
        JumpTableData = method.Body.JumpTableData;

        Stack = new StackValue[method.MaxStack];
        Locals = new StackValue[method.NumLocals];
        Arguments = arguments;
    }
}