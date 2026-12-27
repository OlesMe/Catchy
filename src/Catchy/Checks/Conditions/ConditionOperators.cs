using System.Linq.Expressions;
using System.Reflection;

namespace Catchy.Sdk
{
    /// <summary>
    /// The built-in C# operators over boxed operands, as the compiler leaves them in an expression tree: both operands of
    /// one type (it has inserted the promotions), a shift count of type int, user-defined and decimal operators as methods.
    /// </summary>
    internal static class Arithmetic
    {
        public static object Binary(ExpressionType op, object? left, object? right)
        {
            if (op is ExpressionType.Equal or ExpressionType.NotEqual)
                return AreEqual(left, right) == (op == ExpressionType.Equal);
            if (left is null || right is null) throw new NullReferenceException();

            return left switch
            {
                int a => op is ExpressionType.LeftShift or ExpressionType.RightShift ? Shift(op, a, (int)right) : Int32(op, a, (int)right),
                uint a => op is ExpressionType.LeftShift or ExpressionType.RightShift ? Shift(op, a, (int)right) : UInt32(op, a, (uint)right),
                long a => op is ExpressionType.LeftShift or ExpressionType.RightShift ? Shift(op, a, (int)right) : Int64(op, a, (long)right),
                ulong a => op is ExpressionType.LeftShift or ExpressionType.RightShift ? Shift(op, a, (int)right) : UInt64(op, a, (ulong)right),
                double a => Double(op, a, (double)right),
                float a => Single(op, a, (float)right),
                bool a => Boolean(op, a, (bool)right),
                _ => throw Unsupported(op, left),
            };
        }

        // == without an operator method: numbers by value (NaN is not equal to itself), other value types by Equals,
        // references by reference.
        private static bool AreEqual(object? left, object? right)
        {
            if (left is null || right is null) return left is null && right is null;
            if (left is double d) return d == (double)right;
            if (left is float f) return f == (float)right;
            return left.GetType().IsValueType ? left.Equals(right) : ReferenceEquals(left, right);
        }

        public static object Unary(ExpressionType op, object operand) => (op, operand) switch
        {
            (ExpressionType.UnaryPlus, _) => operand,
            (ExpressionType.Not, bool b) => !b,
            (ExpressionType.Not or ExpressionType.OnesComplement, int i) => ~i,
            (ExpressionType.Not or ExpressionType.OnesComplement, uint i) => ~i,
            (ExpressionType.Not or ExpressionType.OnesComplement, long i) => ~i,
            (ExpressionType.Not or ExpressionType.OnesComplement, ulong i) => ~i,
            (ExpressionType.Negate, int i) => unchecked(-i),
            (ExpressionType.NegateChecked, int i) => checked(-i),
            (ExpressionType.Negate, long i) => unchecked(-i),
            (ExpressionType.NegateChecked, long i) => checked(-i),
            (ExpressionType.Negate or ExpressionType.NegateChecked, double d) => -d,
            (ExpressionType.Negate or ExpressionType.NegateChecked, float f) => -f,
            _ => throw Unsupported(op, operand),
        };

        private static NotSupportedException Unsupported(ExpressionType op, object operand)
            => new($"A condition cannot apply {op} to a {TypeHelper.FriendlyName(operand.GetType())}");

        private static object Shift(ExpressionType op, int a, int b) => op == ExpressionType.LeftShift ? a << b : a >> b;
        private static object Shift(ExpressionType op, uint a, int b) => op == ExpressionType.LeftShift ? a << b : a >> b;
        private static object Shift(ExpressionType op, long a, int b) => op == ExpressionType.LeftShift ? a << b : a >> b;
        private static object Shift(ExpressionType op, ulong a, int b) => op == ExpressionType.LeftShift ? a << b : a >> b;

        private static object Int32(ExpressionType op, int a, int b) => op switch
        {
            ExpressionType.Add => unchecked(a + b),
            ExpressionType.AddChecked => checked(a + b),
            ExpressionType.Subtract => unchecked(a - b),
            ExpressionType.SubtractChecked => checked(a - b),
            ExpressionType.Multiply => unchecked(a * b),
            ExpressionType.MultiplyChecked => checked(a * b),
            ExpressionType.Divide => a / b,
            ExpressionType.Modulo => a % b,
            ExpressionType.And => a & b,
            ExpressionType.Or => a | b,
            ExpressionType.ExclusiveOr => a ^ b,
            ExpressionType.LessThan => a < b,
            ExpressionType.LessThanOrEqual => a <= b,
            ExpressionType.GreaterThan => a > b,
            ExpressionType.GreaterThanOrEqual => a >= b,
            _ => throw Unsupported(op, a),
        };

        private static object UInt32(ExpressionType op, uint a, uint b) => op switch
        {
            ExpressionType.Add => unchecked(a + b),
            ExpressionType.AddChecked => checked(a + b),
            ExpressionType.Subtract => unchecked(a - b),
            ExpressionType.SubtractChecked => checked(a - b),
            ExpressionType.Multiply => unchecked(a * b),
            ExpressionType.MultiplyChecked => checked(a * b),
            ExpressionType.Divide => a / b,
            ExpressionType.Modulo => a % b,
            ExpressionType.And => a & b,
            ExpressionType.Or => a | b,
            ExpressionType.ExclusiveOr => a ^ b,
            ExpressionType.LessThan => a < b,
            ExpressionType.LessThanOrEqual => a <= b,
            ExpressionType.GreaterThan => a > b,
            ExpressionType.GreaterThanOrEqual => a >= b,
            _ => throw Unsupported(op, a),
        };

        private static object Int64(ExpressionType op, long a, long b) => op switch
        {
            ExpressionType.Add => unchecked(a + b),
            ExpressionType.AddChecked => checked(a + b),
            ExpressionType.Subtract => unchecked(a - b),
            ExpressionType.SubtractChecked => checked(a - b),
            ExpressionType.Multiply => unchecked(a * b),
            ExpressionType.MultiplyChecked => checked(a * b),
            ExpressionType.Divide => a / b,
            ExpressionType.Modulo => a % b,
            ExpressionType.And => a & b,
            ExpressionType.Or => a | b,
            ExpressionType.ExclusiveOr => a ^ b,
            ExpressionType.LessThan => a < b,
            ExpressionType.LessThanOrEqual => a <= b,
            ExpressionType.GreaterThan => a > b,
            ExpressionType.GreaterThanOrEqual => a >= b,
            _ => throw Unsupported(op, a),
        };

        private static object UInt64(ExpressionType op, ulong a, ulong b) => op switch
        {
            ExpressionType.Add => unchecked(a + b),
            ExpressionType.AddChecked => checked(a + b),
            ExpressionType.Subtract => unchecked(a - b),
            ExpressionType.SubtractChecked => checked(a - b),
            ExpressionType.Multiply => unchecked(a * b),
            ExpressionType.MultiplyChecked => checked(a * b),
            ExpressionType.Divide => a / b,
            ExpressionType.Modulo => a % b,
            ExpressionType.And => a & b,
            ExpressionType.Or => a | b,
            ExpressionType.ExclusiveOr => a ^ b,
            ExpressionType.LessThan => a < b,
            ExpressionType.LessThanOrEqual => a <= b,
            ExpressionType.GreaterThan => a > b,
            ExpressionType.GreaterThanOrEqual => a >= b,
            _ => throw Unsupported(op, a),
        };

        private static object Double(ExpressionType op, double a, double b) => op switch
        {
            ExpressionType.Add or ExpressionType.AddChecked => a + b,
            ExpressionType.Subtract or ExpressionType.SubtractChecked => a - b,
            ExpressionType.Multiply or ExpressionType.MultiplyChecked => a * b,
            ExpressionType.Divide => a / b,
            ExpressionType.Modulo => a % b,
            ExpressionType.LessThan => a < b,
            ExpressionType.LessThanOrEqual => a <= b,
            ExpressionType.GreaterThan => a > b,
            ExpressionType.GreaterThanOrEqual => a >= b,
            _ => throw Unsupported(op, a),
        };

        private static object Single(ExpressionType op, float a, float b) => op switch
        {
            ExpressionType.Add or ExpressionType.AddChecked => a + b,
            ExpressionType.Subtract or ExpressionType.SubtractChecked => a - b,
            ExpressionType.Multiply or ExpressionType.MultiplyChecked => a * b,
            ExpressionType.Divide => a / b,
            ExpressionType.Modulo => a % b,
            ExpressionType.LessThan => a < b,
            ExpressionType.LessThanOrEqual => a <= b,
            ExpressionType.GreaterThan => a > b,
            ExpressionType.GreaterThanOrEqual => a >= b,
            _ => throw Unsupported(op, a),
        };

        private static bool Boolean(ExpressionType op, bool a, bool b) => op switch
        {
            ExpressionType.And => a & b,
            ExpressionType.Or => a | b,
            ExpressionType.ExclusiveOr => a ^ b,
            _ => throw Unsupported(op, a),
        };
    }

    /// <summary>The conversions of an expression tree, with the semantics of the C# casts they come from.</summary>
    internal static class Conversions
    {
        public static object? Convert(object? value, Type target, bool isChecked, MethodInfo? method)
        {
            var underlying = Nullable.GetUnderlyingType(target);
            if (value is null)
            {
                if (target.IsValueType && underlying is null)
                    throw new InvalidOperationException("Nullable object must have a value.");
                return null;
            }

            // A user-defined conversion, or a decimal one, which the compiler writes as a method call.
            if (method is not null) return ConditionEvaluator.Unwrap(() => method.Invoke(null, [value]));

            var to = underlying ?? target;
            var from = value.GetType();
            if (to == from) return value;
            if (from.IsEnum) value = System.Convert.ChangeType(value, Enum.GetUnderlyingType(from), System.Globalization.CultureInfo.InvariantCulture);
            if (to.IsEnum) return Enum.ToObject(to, Numeric(value, Type.GetTypeCode(Enum.GetUnderlyingType(to)), isChecked));
            if (IsNumeric(to) && IsNumeric(value.GetType())) return Numeric(value, Type.GetTypeCode(to), isChecked);
            if (to.IsInstanceOfType(value)) return value;
            throw new InvalidCastException($"Unable to cast a {TypeHelper.FriendlyName(from)} to {TypeHelper.FriendlyName(to)}");
        }

        private static bool IsNumeric(Type type)
            => Type.GetTypeCode(type) is >= TypeCode.Char and <= TypeCode.Decimal && !type.IsEnum;

        private static object Numeric(object value, TypeCode to, bool isChecked) => value switch
        {
            double d => FromDouble(d, to, isChecked),
            float f => FromDouble(f, to, isChecked),
            decimal m => FromDecimal(m, to),
            ulong u => isChecked ? CheckedFromUInt64(u, to) : UncheckedFromUInt64(u, to),
            _ => isChecked ? CheckedFromInt64(ToInt64(value), to) : UncheckedFromInt64(ToInt64(value), to),
        };

        private static long ToInt64(object value) => value switch
        {
            char c => c,
            sbyte b => b,
            byte b => b,
            short s => s,
            ushort s => s,
            int i => i,
            uint i => i,
            long l => l,
            _ => throw new InvalidCastException($"Unable to convert a {TypeHelper.FriendlyName(value.GetType())}"),
        };

        private static object CheckedFromInt64(long v, TypeCode to) => to switch
        {
            TypeCode.Char => checked((char)v),
            TypeCode.SByte => checked((sbyte)v),
            TypeCode.Byte => checked((byte)v),
            TypeCode.Int16 => checked((short)v),
            TypeCode.UInt16 => checked((ushort)v),
            TypeCode.Int32 => checked((int)v),
            TypeCode.UInt32 => checked((uint)v),
            TypeCode.Int64 => v,
            TypeCode.UInt64 => checked((ulong)v),
            TypeCode.Single => (float)v,
            TypeCode.Double => (double)v,
            _ => (decimal)v,
        };

        private static object UncheckedFromInt64(long v, TypeCode to) => to switch
        {
            TypeCode.Char => unchecked((char)v),
            TypeCode.SByte => unchecked((sbyte)v),
            TypeCode.Byte => unchecked((byte)v),
            TypeCode.Int16 => unchecked((short)v),
            TypeCode.UInt16 => unchecked((ushort)v),
            TypeCode.Int32 => unchecked((int)v),
            TypeCode.UInt32 => unchecked((uint)v),
            TypeCode.Int64 => v,
            TypeCode.UInt64 => unchecked((ulong)v),
            TypeCode.Single => (float)v,
            TypeCode.Double => (double)v,
            _ => (decimal)v,
        };

        private static object CheckedFromUInt64(ulong v, TypeCode to) => to switch
        {
            TypeCode.Char => checked((char)v),
            TypeCode.SByte => checked((sbyte)v),
            TypeCode.Byte => checked((byte)v),
            TypeCode.Int16 => checked((short)v),
            TypeCode.UInt16 => checked((ushort)v),
            TypeCode.Int32 => checked((int)v),
            TypeCode.UInt32 => checked((uint)v),
            TypeCode.Int64 => checked((long)v),
            TypeCode.UInt64 => v,
            TypeCode.Single => (float)v,
            TypeCode.Double => (double)v,
            _ => (decimal)v,
        };

        private static object UncheckedFromUInt64(ulong v, TypeCode to) => to switch
        {
            TypeCode.Char => unchecked((char)v),
            TypeCode.SByte => unchecked((sbyte)v),
            TypeCode.Byte => unchecked((byte)v),
            TypeCode.Int16 => unchecked((short)v),
            TypeCode.UInt16 => unchecked((ushort)v),
            TypeCode.Int32 => unchecked((int)v),
            TypeCode.UInt32 => unchecked((uint)v),
            TypeCode.Int64 => unchecked((long)v),
            TypeCode.UInt64 => v,
            TypeCode.Single => (float)v,
            TypeCode.Double => (double)v,
            _ => (decimal)v,
        };

        private static object FromDouble(double v, TypeCode to, bool isChecked) => to switch
        {
            TypeCode.Single => (float)v,
            TypeCode.Double => v,
            TypeCode.Decimal => (decimal)v,
            _ => isChecked ? CheckedFromDouble(v, to) : UncheckedFromDouble(v, to),
        };

        private static object CheckedFromDouble(double v, TypeCode to) => to switch
        {
            TypeCode.Char => checked((char)v),
            TypeCode.SByte => checked((sbyte)v),
            TypeCode.Byte => checked((byte)v),
            TypeCode.Int16 => checked((short)v),
            TypeCode.UInt16 => checked((ushort)v),
            TypeCode.Int32 => checked((int)v),
            TypeCode.UInt32 => checked((uint)v),
            TypeCode.Int64 => checked((long)v),
            _ => checked((ulong)v),
        };

        private static object UncheckedFromDouble(double v, TypeCode to) => to switch
        {
            TypeCode.Char => unchecked((char)v),
            TypeCode.SByte => unchecked((sbyte)v),
            TypeCode.Byte => unchecked((byte)v),
            TypeCode.Int16 => unchecked((short)v),
            TypeCode.UInt16 => unchecked((ushort)v),
            TypeCode.Int32 => unchecked((int)v),
            TypeCode.UInt32 => unchecked((uint)v),
            TypeCode.Int64 => unchecked((long)v),
            _ => unchecked((ulong)v),
        };

        // A decimal conversion always checks its range, as the C# cast does.
        private static object FromDecimal(decimal v, TypeCode to) => to switch
        {
            TypeCode.Char => (char)v,
            TypeCode.SByte => (sbyte)v,
            TypeCode.Byte => (byte)v,
            TypeCode.Int16 => (short)v,
            TypeCode.UInt16 => (ushort)v,
            TypeCode.Int32 => (int)v,
            TypeCode.UInt32 => (uint)v,
            TypeCode.Int64 => (long)v,
            TypeCode.UInt64 => (ulong)v,
            TypeCode.Single => (float)v,
            TypeCode.Double => (double)v,
            _ => v,
        };
    }
}
