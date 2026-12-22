using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using Colossal.Mono.Cecil;
using Colossal.Mono.Cecil.Cil;

namespace FasterStartup
{
    /// <summary>A hash of what a method does, by names rather than by metadata tokens, so it survives a rebuild of the game but not a change of the code.</summary>
    internal static class Fingerprint
    {
        public static string Of(string assemblyPath, string typeName, string methodName)
        {
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(assemblyPath, new ReaderParameters(ReadingMode.Deferred)))
            {
                TypeDefinition type = assembly.MainModule.GetType(typeName);
                MethodDefinition method = type?.Methods.SingleOrDefault(m => m.Name == methodName && m.HasBody);
                if (method == null)
                {
                    return "missing";
                }
                var text = new StringBuilder();
                var code = method.Body.Instructions;
                foreach (Instruction instruction in code)
                {
                    text.Append(instruction.OpCode.Name).Append(' ');
                    switch (instruction.Operand)
                    {
                        case null: break;
                        case Instruction target: text.Append(code.IndexOf(target)); break;
                        case Instruction[] targets: text.Append(string.Join(",", targets.Select(t => code.IndexOf(t)))); break;
                        case VariableDefinition variable: text.Append(variable.Index); break;
                        case ParameterDefinition parameter: text.Append(parameter.Index); break;
                        case MemberReference member: text.Append(member.FullName); break;
                        default: text.Append(Convert.ToString(instruction.Operand, System.Globalization.CultureInfo.InvariantCulture)); break;
                    }
                    text.Append('\n');
                }
                using (SHA256 sha = SHA256.Create())
                {
                    return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString())), 0, 8).Replace("-", "").ToLowerInvariant();
                }
            }
        }
    }
}
