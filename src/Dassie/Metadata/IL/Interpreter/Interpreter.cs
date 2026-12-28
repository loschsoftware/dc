using Dassie.Cli;
using Dassie.Metadata.IL.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;

namespace Dassie.Metadata.IL.Interpreter;

internal partial class Interpreter
{
    private readonly bool _debug;
    private readonly IMetadataResolver _resolver;

    private readonly Stack<CallFrame> _callStack = [];
    private CallFrame _frame; 
    private StackValue? _result;

    public Interpreter(IMetadataResolver resolver, Method method, StackValue[] arguments)
    {
        _debug = EnvironmentVariableHelpers.GetBoolEnvVar("INTERP_DEBUG");
        _resolver = resolver;

        _callStack.Push(new(method, arguments));
        _frame = _callStack.Peek();
    }

    private void PrintDebug(string message)
    {
        if (!_debug)
            return;

        EmitBuildLogMessage($"[Interpreter] {message}", 1);
    }
    
    public StackValue? Execute()
    {
        try
        {
            while (_callStack.Count > 0)
            {
                if (_frame.IP < 0 || _frame.IP >= _frame.Instructions.Length)
                    break;

                Instruction current = _frame.Instructions[_frame.IP++];
                Execute(current);
            }

            return _result;
        }
        catch (InvalidProgramException ipex)
        {
            PrintDebug($"Execution failed. {ipex}");
            throw;
        }
    }

    private bool CanPeek() => _frame.SP >= 0 && _frame.SP < _frame.Stack.Length;

    private StackValue Peek()
    {
        return _frame.Stack[_frame.SP];
    }

    private StackValue Pop()
    {
        if (_frame.SP < 0)
            throw new InvalidProgramException("Stack underflow");

        return _frame.Stack[_frame.SP--];
    }

    private void Push(StackValue value)
    {
        if (++_frame.SP >= _frame.Stack.Length)
            throw new InvalidProgramException("Stack overflow");

        _frame.Stack[_frame.SP] = value;
    }

    private void Push(StackKind kind, ulong value) => Push(new(kind, value));

    private void Execute(Instruction inst)
    {
        if (_debug)
        {
            PrintDebug($"""
            Executing instruction '{inst}'.
            Stack contents before execution:{string.Join("", _frame.Stack.Take(_frame.SP + 1).Select(s => $"{Environment.NewLine}  - {s}"))}
            """);
        }

        switch (inst.OpCode)
        {
            // Unassigned, used for internal debugging

            case (ILOpCode)0xE1: // Print
                Print();
                break;

            // Prefix instructions
            // TODO: Handle prefix instructions

            case ILOpCode.Constrained:
                break;
            case ILOpCode.Readonly:
                break;
            case ILOpCode.Tail:
                break;
            case ILOpCode.Unaligned:
                break;
            case ILOpCode.Volatile:
                break;
            case (ILOpCode)0xFE19: // no.
                break;

            // Numeric constants

            case ILOpCode.Ldc_i4:
                LdcI4(inst.Operand);
                break;
            case ILOpCode.Ldc_i4_0:
                LdcI4(0);
                break;
            case ILOpCode.Ldc_i4_1:
                LdcI4(1);
                break;
            case ILOpCode.Ldc_i4_2:
                LdcI4(2);
                break;
            case ILOpCode.Ldc_i4_3:
                LdcI4(3);
                break;
            case ILOpCode.Ldc_i4_4:
                LdcI4(4);
                break;
            case ILOpCode.Ldc_i4_5:
                LdcI4(5);
                break;
            case ILOpCode.Ldc_i4_6:
                LdcI4(6);
                break;
            case ILOpCode.Ldc_i4_7:
                LdcI4(7);
                break;
            case ILOpCode.Ldc_i4_8:
                LdcI4(8);
                break;
            case ILOpCode.Ldc_i4_m1:
                LdcI4(unchecked((ulong)-1));
                break;
            case ILOpCode.Ldc_i4_s:
                LdcI4((ulong)(sbyte)inst.Operand);
                break;
            case ILOpCode.Ldc_i8:
                LdcI8(inst.Operand);
                break;
            case ILOpCode.Ldc_r4:
                LdcR4(inst.Operand);
                break;
            case ILOpCode.Ldc_r8:
                LdcR8(inst.Operand);
                break;

            // Arithmetic

            case ILOpCode.Add:
                Add();
                break;
            case ILOpCode.Add_ovf:
                Add_Ovf();
                break;
            case ILOpCode.Add_ovf_un:
                Add_Ovf_Un();
                break;
            case ILOpCode.Sub:
                Sub();
                break;
            case ILOpCode.Sub_ovf:
                Sub_Ovf();
                break;
            case ILOpCode.Sub_ovf_un:
                Sub_Ovf_Un();
                break;
            case ILOpCode.Mul:
                Mul();
                break;
            case ILOpCode.Mul_ovf:
                Mul_Ovf();
                break;
            case ILOpCode.Mul_ovf_un:
                Mul_Ovf_Un();
                break;
            case ILOpCode.Div:
                Div();
                break;
            case ILOpCode.Div_un:
                Div_Un();
                break;
            case ILOpCode.Rem:
                Rem();
                break;
            case ILOpCode.Rem_un:
                Rem_Un();
                break;
            case ILOpCode.Neg:
                Neg();
                break;
            case ILOpCode.Shl:
                Shl();
                break;
            case ILOpCode.Shr:
                Shr();
                break;
            case ILOpCode.Shr_un:
                Shr_Un();
                break;

            // Logic

            case ILOpCode.And:
                And();
                break;
            case ILOpCode.Or:
                Or();
                break;
            case ILOpCode.Xor:
                Xor();
                break;
            case ILOpCode.Not:
                Not();
                break;

            // Comparison

            case ILOpCode.Ceq:
                Ceq();
                break;
            case ILOpCode.Cgt:
                Cgt();
                break;
            case ILOpCode.Cgt_un:
                Cgt_Un();
                break;
            case ILOpCode.Ckfinite:
                Ckfinite();
                break;
            case ILOpCode.Clt:
                Clt();
                break;
            case ILOpCode.Clt_un:
                Clt_Un();
                break;

            // Branching

            case ILOpCode.Br:
                Br((int)inst.Operand);
                break;
            case ILOpCode.Br_s:
                Br((sbyte)inst.Operand);
                break;
            case ILOpCode.Brtrue:
                Brtrue((int)inst.Operand);
                break;
            case ILOpCode.Brtrue_s:
                Brtrue((sbyte)inst.Operand);
                break;
            case ILOpCode.Brfalse:
                Brfalse((int)inst.Operand);
                break;
            case ILOpCode.Brfalse_s:
                Brfalse((sbyte)inst.Operand);
                break;
            case ILOpCode.Beq:
                Beq((int)inst.Operand);
                break;
            case ILOpCode.Beq_s:
                Beq((sbyte)inst.Operand);
                break;
            case ILOpCode.Bge:
                Bge((int)inst.Operand, false);
                break;
            case ILOpCode.Bge_s:
                Bge((sbyte)inst.Operand, false);
                break;
            case ILOpCode.Bge_un:
                Bge((int)inst.Operand, true);
                break;
            case ILOpCode.Bge_un_s:
                Bge((sbyte)inst.Operand, true);
                break;
            case ILOpCode.Bgt:
                Bgt((int)inst.Operand, false);
                break;
            case ILOpCode.Bgt_s:
                Bgt((sbyte)inst.Operand, false);
                break;
            case ILOpCode.Bgt_un:
                Bgt((int)inst.Operand, true);
                break;
            case ILOpCode.Bgt_un_s:
                Bgt((sbyte)inst.Operand, true);
                break;
            case ILOpCode.Ble:
                Ble((int)inst.Operand, false);
                break;
            case ILOpCode.Ble_s:
                Ble((sbyte)inst.Operand, false);
                break;
            case ILOpCode.Ble_un:
                Ble((int)inst.Operand, true);
                break;
            case ILOpCode.Ble_un_s:
                Ble((sbyte)inst.Operand, true);
                break;
            case ILOpCode.Blt:
                Blt((int)inst.Operand, false);
                break;
            case ILOpCode.Blt_s:
                Blt((sbyte)inst.Operand, false);
                break;
            case ILOpCode.Blt_un:
                Blt((int)inst.Operand, true);
                break;
            case ILOpCode.Blt_un_s:
                Blt((sbyte)inst.Operand, true);
                break;
            case ILOpCode.Bne_un:
                Bne_un((int)inst.Operand);
                break;
            case ILOpCode.Bne_un_s:
                Bne_un((sbyte)inst.Operand);
                break;

            // Conversions

            case ILOpCode.Conv_i:
                Conv(ConversionTarget.I, false, false);
                break;
            case ILOpCode.Conv_i1:
                Conv(ConversionTarget.I1, false, false);
                break;
            case ILOpCode.Conv_i2:
                Conv(ConversionTarget.I2, false, false);
                break;
            case ILOpCode.Conv_i4:
                Conv(ConversionTarget.I4, false, false);
                break;
            case ILOpCode.Conv_i8:
                Conv(ConversionTarget.I8, false, false);
                break;
            case ILOpCode.Conv_ovf_i:
                Conv(ConversionTarget.I, true, false);
                break;
            case ILOpCode.Conv_ovf_i1:
                Conv(ConversionTarget.I1, true, false);
                break;
            case ILOpCode.Conv_ovf_i2:
                Conv(ConversionTarget.I2, true, false);
                break;
            case ILOpCode.Conv_ovf_i4:
                Conv(ConversionTarget.I4, true, false);
                break;
            case ILOpCode.Conv_ovf_i8:
                Conv(ConversionTarget.I8, true, false);
                break;
            case ILOpCode.Conv_ovf_i_un:
                Conv(ConversionTarget.I, true, true);
                break;
            case ILOpCode.Conv_ovf_i1_un:
                Conv(ConversionTarget.I1, true, true);
                break;
            case ILOpCode.Conv_ovf_i2_un:
                Conv(ConversionTarget.I2, true, true);
                break;
            case ILOpCode.Conv_ovf_i4_un:
                Conv(ConversionTarget.I4, true, true);
                break;
            case ILOpCode.Conv_ovf_i8_un:
                Conv(ConversionTarget.I8, true, true);
                break;
            case ILOpCode.Conv_r4:
                Conv(ConversionTarget.R4, false, false);
                break;
            case ILOpCode.Conv_r8:
                Conv(ConversionTarget.R8, false, false);
                break;
            case ILOpCode.Conv_u:
                Conv(ConversionTarget.U, false, false);
                break;
            case ILOpCode.Conv_u1:
                Conv(ConversionTarget.U1, false, false);
                break;
            case ILOpCode.Conv_u2:
                Conv(ConversionTarget.U2, false, false);
                break;
            case ILOpCode.Conv_u4:
                Conv(ConversionTarget.U4, false, false);
                break;
            case ILOpCode.Conv_u8:
                Conv(ConversionTarget.U8, false, false);
                break;
            case ILOpCode.Conv_ovf_u:
                Conv(ConversionTarget.U, true, false);
                break;
            case ILOpCode.Conv_ovf_u1:
                Conv(ConversionTarget.U1, true, false);
                break;
            case ILOpCode.Conv_ovf_u2:
                Conv(ConversionTarget.U2, true, false);
                break;
            case ILOpCode.Conv_ovf_u4:
                Conv(ConversionTarget.U4, true, false);
                break;
            case ILOpCode.Conv_ovf_u8:
                Conv(ConversionTarget.U8, true, false);
                break;
            case ILOpCode.Conv_ovf_u_un:
                Conv(ConversionTarget.U, true, true);
                break;
            case ILOpCode.Conv_ovf_u1_un:
                Conv(ConversionTarget.U1, true, true);
                break;
            case ILOpCode.Conv_ovf_u2_un:
                Conv(ConversionTarget.U2, true, true);
                break;
            case ILOpCode.Conv_ovf_u4_un:
                Conv(ConversionTarget.U4, true, true);
                break;
            case ILOpCode.Conv_ovf_u8_un:
                Conv(ConversionTarget.U8, true, true);
                break;
            case ILOpCode.Conv_r_un:
                Conv(ConversionTarget.R, false, true);
                break;

            // Arguments/Locals

            case ILOpCode.Ldarg:
                Ldarg((int)inst.Operand);
                break;
            case ILOpCode.Ldarg_s:
                Ldarg((byte)inst.Operand);
                break;
            case ILOpCode.Ldarga:
                Ldarga((int)inst.Operand);
                break;
            case ILOpCode.Ldarga_s:
                Ldarga((byte)inst.Operand);
                break;
            case ILOpCode.Ldarg_0:
                Ldarg(0);
                break;
            case ILOpCode.Ldarg_1:
                Ldarg(1);
                break;
            case ILOpCode.Ldarg_2:
                Ldarg(2);
                break;
            case ILOpCode.Ldarg_3:
                Ldarg(3);
                break;
            case ILOpCode.Starg:
                Starg((int)inst.Operand);
                break;
            case ILOpCode.Starg_s:
                Starg((byte)inst.Operand);
                break;
            case ILOpCode.Ldloc:
                Ldloc((int)inst.Operand);
                break;
            case ILOpCode.Ldloc_s:
                Ldloc((byte)inst.Operand);
                break;
            case ILOpCode.Ldloca:
                Ldloca((int)inst.Operand);
                break;
            case ILOpCode.Ldloca_s:
                Ldloca((byte)inst.Operand);
                break;
            case ILOpCode.Ldloc_0:
                Ldloc(0);
                break;
            case ILOpCode.Ldloc_1:
                Ldloc(1);
                break;
            case ILOpCode.Ldloc_2:
                Ldloc(2);
                break;
            case ILOpCode.Ldloc_3:
                Ldloc(3);
                break;
            case ILOpCode.Stloc:
                Stloc((int)inst.Operand);
                break;
            case ILOpCode.Stloc_s:
                Stloc((byte)inst.Operand);
                break;
            case ILOpCode.Stloc_0:
                Stloc(0);
                break;
            case ILOpCode.Stloc_1:
                Stloc(1);
                break;
            case ILOpCode.Stloc_2:
                Stloc(2);
                break;
            case ILOpCode.Stloc_3:
                Stloc(3);
                break;

            // Calls

            case ILOpCode.Call:
                Call((int)inst.Operand);
                break;
            case ILOpCode.Callvirt:
                Callvirt((int)inst.Operand);
                break;
            case ILOpCode.Calli:
                Calli((int)inst.Operand);
                break;
            case ILOpCode.Jmp:
                Jmp((int)inst.Operand);
                break;

            // Misc

            case ILOpCode.Nop:
                Nop();
                break;
            case ILOpCode.Pop:
                Pop();
                break;
            case ILOpCode.Dup:
                Dup();
                break;
            case ILOpCode.Break:
                Break();
                break;
            case ILOpCode.Ldnull:
                Ldnull();
                break;
            case ILOpCode.Ldstr:
                Ldstr(inst.Operand);
                break;
            case ILOpCode.Ret:
                Ret();
                break;
            case ILOpCode.Switch:
                Switch((int)inst.Operand);
                break;

            default:
                throw new InvalidProgramException($"Unsupported opcode '{inst.OpCode}'");
        }

        if (_debug)
            PrintDebug($"Stack contents after execution:{string.Join("", _frame.Stack.Take(_frame.SP + 1).Select(s => $"{Environment.NewLine}  - {s}"))}");
    }
}