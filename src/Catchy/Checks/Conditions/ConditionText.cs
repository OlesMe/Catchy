using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Catchy.Sdk
{
    /// <summary>
    /// The C# text of a node of a condition, close to how it was written: a captured local is shown by its name, an
    /// extension method as a call on its first argument, an implicit conversion not at all.
    /// </summary>
    internal static class ConditionText
    {
        public static string Of(Expression node) => Write(node, 0);

        /// <summary>
        /// The failure message: the condition, then each part the evaluator reached with its value, aligned, in the order
        /// the parts were evaluated. Literals, lambdas, delegates and the condition itself are left out.
        /// </summary>
        public static string Message(string condition, Expression root, ConditionEvaluator evaluation, Exception? thrown)
        {
            var lines = new List<(string Text, string Value)>();
            var seen = new HashSet<(string, string)>();
            foreach (var (node, value) in evaluation.Values)
            {
                // A delegate's value says nothing a reader needs; the line of its call shows what it returned.
                if (ReferenceEquals(node, root) || !Shows(node) || value is Delegate) continue;
                var text = Of(node);
                var formatted = ValueFormatter.Format(value);
                if (text == formatted || !seen.Add((text, formatted))) continue;
                lines.Add((text, formatted));
            }

            var sb = new StringBuilder();
            if (thrown is null)
            {
                sb.Append("Expected ").Append(condition).Append(" to be true, but it was false");
            }
            else
            {
                sb.Append("Expected ").Append(condition).Append(" to be true, but ")
                    .Append(evaluation.Failed is { } failed ? Of(failed) : condition)
                    .Append(" threw ").Append(TypeHelper.FriendlyName(thrown.GetType())).Append(": ").Append(thrown.Message);
            }

            var width = lines.Count == 0 ? 0 : lines.Max(l => l.Text.Length);
            foreach (var (text, value) in lines)
                sb.Append('\n').Append("  ").Append(text.PadRight(width)).Append(" = ").Append(value);
            return sb.ToString();
        }

        private static bool Shows(Expression node) => node switch
        {
            ConstantExpression => false,
            LambdaExpression => false,
            UnaryExpression { NodeType: ExpressionType.Quote } => false,
            UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } convert
                => ConditionEvaluator.SpanSource(convert) is null && ShowsCast(convert),
            MethodCallExpression call => ConditionEvaluator.SpanSource(call) is null,
            _ => true,
        };

        // ---- writing ----

        // Precedence of C# operators, higher binds tighter.
        private const int Lambda = 1, ConditionalLevel = 2, CoalesceLevel = 3, OrElseLevel = 4, AndAlsoLevel = 5, OrLevel = 6,
            XorLevel = 7, AndLevel = 8, EqualityLevel = 9, RelationalLevel = 10, ShiftLevel = 11, AdditiveLevel = 12,
            MultiplicativeLevel = 13, UnaryLevel = 14, Primary = 15;

        private static string Write(Expression node, int outer)
        {
            var (text, level) = WriteCore(node);
            return level < outer ? "(" + text + ")" : text;
        }

        private static (string Text, int Level) WriteCore(Expression node)
        {
            switch (node)
            {
                case ConstantExpression constant:
                    return (Literal(constant.Value), Primary);
                case ParameterExpression parameter:
                    return (parameter.Name ?? "_", Primary);
                case MemberExpression member:
                    return (MemberText(member), Primary);
                case MethodCallExpression call:
                    return (CallText(call), Primary);
                case InvocationExpression invocation:
                    return ($"{Write(invocation.Expression, Primary)}({List(invocation.Arguments)})", Primary);
                case LambdaExpression lambda:
                    var parameters = lambda.Parameters.Count == 1
                        ? lambda.Parameters[0].Name ?? "_"
                        : "(" + string.Join(", ", lambda.Parameters.Select(p => p.Name)) + ")";
                    return ($"{parameters} => {Write(lambda.Body, Lambda)}", Lambda);
                case ConditionalExpression conditional:
                    return ($"{Write(conditional.Test, CoalesceLevel)} ? {Write(conditional.IfTrue, ConditionalLevel)} : {Write(conditional.IfFalse, ConditionalLevel)}", ConditionalLevel);
                case TypeBinaryExpression typeIs:
                    return ($"{Write(typeIs.Expression, RelationalLevel)} is {TypeHelper.FriendlyName(typeIs.TypeOperand)}", RelationalLevel);
                case NewExpression create:
                    return ($"new {TypeHelper.FriendlyName(create.Type)}({List(create.Arguments)})", Primary);
                case MemberInitExpression init:
                    return ($"new {TypeHelper.FriendlyName(init.Type)} {{ ... }}", Primary);
                case ListInitExpression list:
                    return ($"new {TypeHelper.FriendlyName(list.Type)} {{ ... }}", Primary);
                case NewArrayExpression array:
                    return (array.NodeType == ExpressionType.NewArrayInit
                        ? $"new[] {{ {List(array.Expressions)} }}"
                        : $"new {TypeHelper.FriendlyName(array.Type.GetElementType()!)}[{List(array.Expressions)}]", Primary);
                case UnaryExpression unary:
                    return UnaryText(unary);
                case BinaryExpression binary:
                    return BinaryText(binary);
                default:
                    return (node.ToString(), Primary);
            }
        }

        private static string List(IEnumerable<Expression> nodes) => string.Join(", ", nodes.Select(n => Write(n, Lambda)));

        // A captured local is a field of the closure object the compiler made: it reads as the local itself.
        private static string MemberText(MemberExpression member)
        {
            if (member.Expression is null) return $"{TypeHelper.FriendlyName(member.Member.DeclaringType!)}.{member.Member.Name}";
            if (member.Expression is ConstantExpression { Value: { } closure } && IsCompilerGenerated(closure.GetType()))
                return member.Member.Name;
            return $"{Write(member.Expression, Primary)}.{member.Member.Name}";
        }

        private static bool IsCompilerGenerated(Type type) => type.IsDefined(typeof(CompilerGeneratedAttribute), false);

        private static string CallText(MethodCallExpression call)
        {
            var method = call.Method;
            if (ConditionEvaluator.SpanSource(call) is { } source) return Write(source, Primary);
            if (ConditionEvaluator.SpanContains(call) is { } array)
                return $"{Write(array, Primary)}.Contains({Write(call.Arguments[1], Lambda)})";
            if (method.IsSpecialName && method.Name == "get_Item" && call.Object is not null)
                return $"{Write(call.Object, Primary)}[{List(call.Arguments)}]";
            if (call.Object is not null)
                return $"{Write(call.Object, Primary)}.{method.Name}({List(call.Arguments)})";
            if (method.IsDefined(typeof(ExtensionAttribute), false) && call.Arguments.Count > 0)
                return $"{Write(call.Arguments[0], Primary)}.{method.Name}({List(call.Arguments.Skip(1))})";
            return $"{TypeHelper.FriendlyName(method.DeclaringType!)}.{method.Name}({List(call.Arguments)})";
        }

        private static (string, int) UnaryText(UnaryExpression unary) => unary.NodeType switch
        {
            ExpressionType.Convert or ExpressionType.ConvertChecked => ConditionEvaluator.SpanSource(unary) is null && ShowsCast(unary)
                ? ($"({TypeHelper.FriendlyName(unary.Type)}){Write(unary.Operand, UnaryLevel)}", UnaryLevel)
                : WriteCore(unary.Operand),
            ExpressionType.Quote => WriteCore(unary.Operand),
            ExpressionType.Not => ((unary.Type == typeof(bool) || unary.Type == typeof(bool?) ? "!" : "~") + Write(unary.Operand, UnaryLevel), UnaryLevel),
            ExpressionType.OnesComplement => ("~" + Write(unary.Operand, UnaryLevel), UnaryLevel),
            ExpressionType.Negate or ExpressionType.NegateChecked => ("-" + Write(unary.Operand, UnaryLevel), UnaryLevel),
            ExpressionType.UnaryPlus => ("+" + Write(unary.Operand, UnaryLevel), UnaryLevel),
            ExpressionType.TypeAs => ($"{Write(unary.Operand, RelationalLevel)} as {TypeHelper.FriendlyName(unary.Type)}", RelationalLevel),
            ExpressionType.ArrayLength => ($"{Write(unary.Operand, Primary)}.Length", Primary),
            _ => (unary.ToString(), Primary),
        };

        // A conversion the compiler inserted (to object, to a nullable, a widening one) is not in the source; a narrowing
        // or a user-defined one was written as a cast.
        private static bool ShowsCast(UnaryExpression convert)
        {
            var from = convert.Operand.Type;
            var to = convert.Type;
            if (to == typeof(object) || to.IsAssignableFrom(from) || Nullable.GetUnderlyingType(to) == from) return false;
            if (convert.Method is not null) return !IsImplicitOperator(convert.Method);
            if (from.IsEnum || to.IsEnum) return false; // the compiler compares enums through their underlying type
            return !IsWidening(Type.GetTypeCode(Nullable.GetUnderlyingType(from) ?? from), Type.GetTypeCode(Nullable.GetUnderlyingType(to) ?? to));
        }

        private static bool IsImplicitOperator(MethodInfo method) => method.Name == "op_Implicit";

        private static bool IsWidening(TypeCode from, TypeCode to) => from switch
        {
            TypeCode.SByte => to is TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Byte => to is TypeCode.Int16 or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int16 => to is TypeCode.Int32 or TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.UInt16 or TypeCode.Char => to is TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int32 => to is TypeCode.Int64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.UInt32 => to is TypeCode.Int64 or TypeCode.UInt64 or TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Int64 or TypeCode.UInt64 => to is TypeCode.Single or TypeCode.Double or TypeCode.Decimal,
            TypeCode.Single => to is TypeCode.Double,
            _ => false,
        };

        private static (string, int) BinaryText(BinaryExpression binary)
        {
            if (binary.NodeType == ExpressionType.ArrayIndex)
                return ($"{Write(binary.Left, Primary)}[{Write(binary.Right, Lambda)}]", Primary);

            var (symbol, level) = binary.NodeType switch
            {
                ExpressionType.Coalesce => ("??", CoalesceLevel),
                ExpressionType.OrElse => ("||", OrElseLevel),
                ExpressionType.AndAlso => ("&&", AndAlsoLevel),
                ExpressionType.Or => ("|", OrLevel),
                ExpressionType.ExclusiveOr => ("^", XorLevel),
                ExpressionType.And => ("&", AndLevel),
                ExpressionType.Equal => ("==", EqualityLevel),
                ExpressionType.NotEqual => ("!=", EqualityLevel),
                ExpressionType.LessThan => ("<", RelationalLevel),
                ExpressionType.LessThanOrEqual => ("<=", RelationalLevel),
                ExpressionType.GreaterThan => (">", RelationalLevel),
                ExpressionType.GreaterThanOrEqual => (">=", RelationalLevel),
                ExpressionType.LeftShift => ("<<", ShiftLevel),
                ExpressionType.RightShift => (">>", ShiftLevel),
                ExpressionType.Add or ExpressionType.AddChecked => ("+", AdditiveLevel),
                ExpressionType.Subtract or ExpressionType.SubtractChecked => ("-", AdditiveLevel),
                ExpressionType.Multiply or ExpressionType.MultiplyChecked => ("*", MultiplicativeLevel),
                ExpressionType.Divide => ("/", MultiplicativeLevel),
                ExpressionType.Modulo => ("%", MultiplicativeLevel),
                _ => (binary.NodeType.ToString(), Primary),
            };

            // Left-associative, except ??: the right operand needs parentheses at the same level.
            var right = binary.NodeType == ExpressionType.Coalesce ? level : level + 1;
            var left = binary.NodeType == ExpressionType.Coalesce ? level + 1 : level;
            return ($"{Write(binary.Left, left)} {symbol} {Write(binary.Right, right)}", level);
        }

        private static string Literal(object? value) => value switch
        {
            null => "null",
            string s => "\"" + s + "\"",
            char c => "'" + c + "'",
            bool b => b ? "true" : "false",
            Enum e => $"{TypeHelper.FriendlyName(e.GetType())}.{e}",
            Type t => $"typeof({TypeHelper.FriendlyName(t)})",
            _ => ValueFormatter.Format(value),
        };
    }
}
