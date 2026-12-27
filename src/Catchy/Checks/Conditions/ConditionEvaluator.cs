using System.Linq.Expressions;
using System.Reflection;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.ExceptionServices;

namespace Catchy.Sdk
{
    /// <summary>
    /// Evaluates the body of a condition the compiler built as an expression tree, node by node and each node once,
    /// recording the value of every node it evaluates. The operators and conversions follow C#: lifted nullable operators,
    /// short-circuit <c>&amp;&amp;</c>, <c>||</c>, <c>?:</c> and <c>??</c>, checked and unchecked arithmetic. A lambda passed to
    /// a method (<c>items.Any(x =&gt; x &gt; 3)</c>) is compiled into its delegate and not taken apart.
    /// </summary>
    internal sealed class ConditionEvaluator
    {
        private readonly List<(Expression Node, object? Value)> _values = [];
        private readonly IReadOnlyDictionary<ParameterExpression, object?> _parameters;

        /// <summary>An evaluator; <paramref name="parameters"/> are the values of the condition's lambda parameters.</summary>
        public ConditionEvaluator(IReadOnlyDictionary<ParameterExpression, object?>? parameters = null)
            => _parameters = parameters ?? new Dictionary<ParameterExpression, object?>();

        /// <summary>The nodes evaluated, in the order their evaluation ended, with their values.</summary>
        public IReadOnlyList<(Expression Node, object? Value)> Values => _values;

        /// <summary>The node whose evaluation threw, when one did.</summary>
        public Expression? Failed { get; private set; }

        public object? Evaluate(Expression node)
        {
            object? value;
            try
            {
                value = EvaluateCore(node);
            }
            catch when (Failed is null)
            {
                Failed = node;
                throw;
            }
            _values.Add((node, value));
            return value;
        }

        private object? EvaluateCore(Expression node) => node switch
        {
            ConstantExpression constant => constant.Value,
            MemberExpression member => Member(member),
            MethodCallExpression call => Call(call),
            InvocationExpression invocation => Unwrap(() => ((Delegate)Required(invocation.Expression)).DynamicInvoke(Arguments(invocation.Arguments))),
            ParameterExpression parameter => _parameters.TryGetValue(parameter, out var bound)
                ? bound
                : throw new NotSupportedException($"A condition cannot use the parameter {parameter.Name} of a lambda it does not bind."),
            LambdaExpression lambda => Bind(lambda).Compile(),
            ConditionalExpression conditional => (bool)Evaluate(conditional.Test)! ? Evaluate(conditional.IfTrue) : Evaluate(conditional.IfFalse),
            TypeBinaryExpression typeIs => TypeTest(typeIs),
            NewExpression create => Create(create),
            MemberInitExpression init => Initialize(Create(init.NewExpression), init.Bindings),
            ListInitExpression list => AddItems(Create(list.NewExpression), list.Initializers),
            NewArrayExpression array => NewArray(array),
            UnaryExpression unary => Unary(unary),
            BinaryExpression binary => Binary(binary),
            _ => throw new NotSupportedException($"A condition cannot contain a {node.NodeType} expression: {node}"),
        };

        // A nested lambda that uses the condition's parameters gets their values as constants, so it compiles on its own.
        private LambdaExpression Bind(LambdaExpression lambda)
            => _parameters.Count == 0 ? lambda : (LambdaExpression)new ParameterBinder(_parameters).Visit(lambda);

        private sealed class ParameterBinder(IReadOnlyDictionary<ParameterExpression, object?> parameters) : ExpressionVisitor
        {
            protected override Expression VisitParameter(ParameterExpression node)
                => parameters.TryGetValue(node, out var value) ? Expression.Constant(value, node.Type) : node;
        }

        // A member or method of null throws as it would in C#.
        private object Required(Expression node)
            => Evaluate(node) ?? throw new NullReferenceException($"{ConditionText.Of(node)} is null");

        private object?[] Arguments(System.Collections.ObjectModel.ReadOnlyCollection<Expression> arguments)
        {
            var values = new object?[arguments.Count];
            for (var i = 0; i < values.Length; i++) values[i] = Evaluate(arguments[i]);
            return values;
        }

        private object? Call(MethodCallExpression call)
        {
            if (SpanContains(call) is { } array) return Array.IndexOf((Array)Required(array), Evaluate(call.Arguments[1])) >= 0;
            if (TakesSpan(call.Method))
                throw new NotSupportedException($"A condition cannot call {TypeHelper.FriendlyName(call.Method.DeclaringType!)}.{call.Method.Name}: it takes or returns a span; call it outside the condition");
            return Invoke(call.Method, call.Object is null ? null : Required(call.Object), Arguments(call.Arguments));
        }

        /// <summary>
        /// The array of <c>array.Contains(x)</c>, which C# 14 binds to <c>MemoryExtensions.Contains</c> over a span made
        /// from the array, also in an expression tree. The evaluator asks the array instead.
        /// </summary>
        internal static Expression? SpanContains(MethodCallExpression call)
            => call.Method.DeclaringType == typeof(MemoryExtensions) && call.Method.Name == "Contains" && call.Arguments.Count == 2
               && SpanSource(call.Arguments[0]) is { Type.IsArray: true } array
                ? array
                : null;

        /// <summary>The value a span was made from: <c>op_Implicit(array)</c> or a conversion of it.</summary>
        internal static Expression? SpanSource(Expression node) => node switch
        {
            MethodCallExpression { Method.Name: "op_Implicit", Arguments.Count: 1 } toSpan when IsSpan(toSpan.Type) => toSpan.Arguments[0],
            UnaryExpression { NodeType: ExpressionType.Convert } convert when IsSpan(convert.Type) => convert.Operand,
            _ => null,
        };

        private static bool IsSpan(Type type)
            => type.IsGenericType && type.Namespace == "System" && type.Name is "Span`1" or "ReadOnlySpan`1";

        // Reflection cannot box a span or pass one.
        private static bool TakesSpan(MethodInfo method)
            => IsByRefLike(method.ReturnType) || method.GetParameters().Any(p => IsByRefLike(p.ParameterType));

        private static bool IsByRefLike(Type type)
#if NET
            => type.IsByRefLike;
#else
            => type.GetCustomAttributes(false).Any(a => a.GetType().FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
#endif

        private object? Member(MemberExpression member)
        {
            var target = member.Expression is null ? null : Required(member.Expression);
            return member.Member switch
            {
                FieldInfo field => field.GetValue(target),
                PropertyInfo property => Unwrap(() => property.GetValue(target)),
                _ => throw new NotSupportedException($"A condition cannot read the {member.Member.MemberType} {member.Member.Name}"),
            };
        }

        private static object? Invoke(MethodBase method, object? target, object?[] arguments)
            => Unwrap(() => method.Invoke(target, arguments));

        // Reflection wraps what the member threw; the condition reports the exception itself.
        internal static object? Unwrap(Func<object?> call)
        {
            try
            {
                return call();
            }
            catch (TargetInvocationException ex) when (ex.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
        }

        private bool TypeTest(TypeBinaryExpression test)
        {
            var value = Evaluate(test.Expression);
            return test.NodeType == ExpressionType.TypeEqual
                ? value?.GetType() == test.TypeOperand
                : value is not null && test.TypeOperand.IsInstanceOfType(value);
        }

        private object Create(NewExpression create)
        {
            var arguments = Arguments(create.Arguments);
            if (create.Constructor is null)
                throw new NotSupportedException($"A condition cannot create a {TypeHelper.FriendlyName(create.Type)} without a constructor; pass it in as a value");
            return Unwrap(() => create.Constructor.Invoke(arguments))!;
        }

        private object Initialize(object target, IEnumerable<MemberBinding> bindings)
        {
            foreach (var binding in bindings)
            {
                switch (binding)
                {
                    case MemberAssignment assignment:
                        Set(target, assignment.Member, Evaluate(assignment.Expression));
                        break;
                    case MemberListBinding list:
                        AddItems(Get(target, list.Member)!, list.Initializers);
                        break;
                    case MemberMemberBinding nested:
                        Initialize(Get(target, nested.Member)!, nested.Bindings);
                        break;
                }
            }
            return target;
        }

        private object AddItems(object target, IEnumerable<ElementInit> initializers)
        {
            foreach (var item in initializers) Invoke(item.AddMethod, target, Arguments(item.Arguments));
            return target;
        }

        private static object? Get(object target, MemberInfo member)
            => member is FieldInfo field ? field.GetValue(target) : ((PropertyInfo)member).GetValue(target);

        private static void Set(object target, MemberInfo member, object? value)
        {
            if (member is FieldInfo field) field.SetValue(target, value);
            else ((PropertyInfo)member).SetValue(target, value);
        }

        private Array NewArray(NewArrayExpression array)
        {
            if (array.NodeType == ExpressionType.NewArrayBounds)
            {
                var lengths = array.Expressions.Select(e => Convert.ToInt32(Evaluate(e), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                return CreateArray(array.Type, lengths);
            }

            var items = Arguments(array.Expressions);
            var result = CreateArray(array.Type, [items.Length]);
            for (var i = 0; i < items.Length; i++) result.SetValue(items[i], i);
            return result;
        }

#if NET9_0_OR_GREATER
        private static Array CreateArray(Type arrayType, int[] lengths) => Array.CreateInstanceFromArrayType(arrayType, lengths);
#else
        // Without code generation, an array of a value type exists only if the app creates one elsewhere.
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Value-type arrays are refused when dynamic code is not supported.")]
        private static Array CreateArray(Type arrayType, int[] lengths)
        {
            var element = arrayType.GetElementType()!;
#if NET
            if (element.IsValueType && !System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported)
                throw new NotSupportedException($"Under NativeAOT before .NET 9 a condition cannot create an array of {TypeHelper.FriendlyName(element)}; create it outside the condition");
#endif
            return Array.CreateInstance(element, lengths);
        }
#endif

        // ---- unary ----

        private object? Unary(UnaryExpression unary)
        {
            if (unary.NodeType == ExpressionType.Quote) return unary.Operand;
            var operand = Evaluate(unary.Operand);
            switch (unary.NodeType)
            {
                case ExpressionType.Convert:
                case ExpressionType.ConvertChecked:
                    return Conversions.Convert(operand, unary.Type, unary.NodeType == ExpressionType.ConvertChecked, unary.Method);
                case ExpressionType.TypeAs:
                    return operand is not null && unary.Type.IsInstanceOfType(operand) ? operand : null;
                case ExpressionType.ArrayLength:
                    return ((Array)operand!).Length;
            }

            if (operand is null) return null; // lifted: an operator over a null nullable is null
            if (unary.Method is not null) return Invoke(unary.Method, null, [operand]);
            return Arithmetic.Unary(unary.NodeType, operand);
        }

        // ---- binary ----

        private object? Binary(BinaryExpression binary)
        {
            switch (binary.NodeType)
            {
                case ExpressionType.AndAlso when binary.Method is null:
                    return (bool)Evaluate(binary.Left)! && (bool)Evaluate(binary.Right)!;
                case ExpressionType.OrElse when binary.Method is null:
                    return (bool)Evaluate(binary.Left)! || (bool)Evaluate(binary.Right)!;
                case ExpressionType.AndAlso:
                case ExpressionType.OrElse:
                    throw new NotSupportedException($"A condition cannot use a user-defined {binary.NodeType} operator: {binary}");
                case ExpressionType.Coalesce:
                    if (binary.Conversion is not null)
                        throw new NotSupportedException($"A condition cannot use ?? with a conversion: {binary}");
                    return Evaluate(binary.Left) ?? Evaluate(binary.Right);
                case ExpressionType.ArrayIndex:
                    {
                        var array = (Array)Required(binary.Left);
                        return array.GetValue(Convert.ToInt64(Evaluate(binary.Right), System.Globalization.CultureInfo.InvariantCulture));
                    }
            }

            var left = Evaluate(binary.Left);
            var right = Evaluate(binary.Right);
            if (binary.IsLifted && (left is null || right is null))
                return Lifted(binary, left, right);
            if (binary.Method is not null) return Invoke(binary.Method, null, [left, right]);
            return Arithmetic.Binary(binary.NodeType, left, right);
        }

        // An operator over a null nullable: == and != compare the nulls, comparisons are false, the rest are null, except
        // the logic of bool?.
        private static object? Lifted(BinaryExpression binary, object? left, object? right) => binary.NodeType switch
        {
            ExpressionType.Equal => left is null && right is null,
            ExpressionType.NotEqual => !(left is null && right is null),
            // bool? & and |: false & null is false, true | null is true.
            ExpressionType.And when Equals(left, false) || Equals(right, false) => false,
            ExpressionType.Or when Equals(left, true) || Equals(right, true) => true,
            _ when binary.IsLiftedToNull => null,
            _ => false,
        };
    }
}
