using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

namespace Catchy.Sdk
{
    /// <summary>A readable member of a <see cref="TypeShape"/>: its name and a getter.</summary>
    public sealed class ShapeMember
    {
        internal ShapeMember(string name, Func<object, object?> get)
        {
            Name = name;
            Get = get;
        }

        /// <summary>The member's name.</summary>
        public string Name { get; }

        /// <summary>Reads the member from an instance of the shape's type.</summary>
        public Func<object, object?> Get { get; }
    }

    /// <summary>
    /// The public readable members of a type, as deep equality compares them and the formatter prints them. The source
    /// generator registers the shapes of the types it sees in equivalence calls; other types get theirs by reflection,
    /// which NativeAOT does not allow.
    /// </summary>
    public sealed class TypeShape
    {
        private readonly Dictionary<string, ShapeMember> _byName;

        internal TypeShape(Type type, IReadOnlyList<ShapeMember> members, bool printsMembers)
        {
            Type = type;
            Members = members;
            PrintsMembers = printsMembers;
            _byName = new Dictionary<string, ShapeMember>(StringComparer.Ordinal);
            foreach (var member in members) _byName[member.Name] = member;
        }

        /// <summary>The type described.</summary>
        public Type Type { get; }

        /// <summary>The public readable instance members, in declaration order.</summary>
        public IReadOnlyList<ShapeMember> Members { get; }

        /// <summary>
        /// True when the type has no text of its own (a record, an anonymous type, a type without its own
        /// <c>ToString</c>): a message shows its members instead.
        /// </summary>
        public bool PrintsMembers { get; }

        /// <summary>The member <paramref name="name"/>; ignoring case, an exact match still comes first.</summary>
        public ShapeMember? Find(string name, bool ignoreCase)
        {
            if (_byName.TryGetValue(name, out var member) || !ignoreCase) return member;
            return Members.FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// The registry of <see cref="TypeShape"/>s. Called by generated code; tests and extensions read shapes through deep
    /// equality and the formatter.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public static class TypeShapes
    {
        private static readonly ConcurrentDictionary<Type, TypeShape> _registered = new();
        private static readonly ConcurrentDictionary<Type, TypeShape> _reflected = new();

        /// <summary>Starts the shape of <typeparamref name="T"/>.</summary>
        public static ShapeBuilder<T> For<T>(bool printsMembers) => new(printsMembers);

        /// <summary>
        /// Starts the shape of the type of <paramref name="prototype"/>: an anonymous type, which has no name to write.
        /// Anonymous types with the same member names and types, in the same order and assembly, are one type.
        /// </summary>
        public static ShapeBuilder<T> For<T>(T prototype, bool printsMembers)
        {
            _ = prototype;
            return new(printsMembers);
        }

        /// <summary>A sequence typed <c>IEnumerable&lt;T&gt;</c>, to write the type of an anonymous type's member.</summary>
        public static IEnumerable<T> Sequence<T>(T item) => [item];

        /// <summary>A list typed <c>IReadOnlyList&lt;T&gt;</c>, to write the type of an anonymous type's member.</summary>
        public static IReadOnlyList<T> ReadOnlyList<T>(T item) => [item];

        /// <summary>A <c>List&lt;T&gt;</c>, to write the type of an anonymous type's member.</summary>
        public static List<T> List<T>(T item) => [item];

        internal static void Register(TypeShape shape) => _registered[shape.Type] = shape;

        /// <summary>
        /// The shape of <paramref name="type"/>: the generated one, else one read by reflection. Under NativeAOT, where
        /// the members reflection sees depend on what trimming kept, a type without a generated shape has none (null).
        /// </summary>
        public static TypeShape? Get(Type type)
        {
            if (_registered.TryGetValue(type, out var shape)) return shape;
#if NET
            if (!RuntimeFeature.IsDynamicCodeSupported) return null;
#endif
            return _reflected.GetOrAdd(type, ReflectShape);
        }

        [UnconditionalSuppressMessage("Trimming", "IL2067",
            Justification = "Reached only where dynamic code is supported (not NativeAOT); NativeAOT uses generated shapes.")]
        [UnconditionalSuppressMessage("Trimming", "IL2026",
            Justification = "Reached only where dynamic code is supported (not NativeAOT); NativeAOT uses generated shapes.")]
        private static TypeShape ReflectShape(Type type) => Reflect(type);

        [RequiresUnreferencedCode("Reads the type's public members by reflection.")]
        private static TypeShape Reflect(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties
                | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicMethods)]
            Type type)
        {
            var members = new List<ShapeMember>();
            foreach (var p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || p.GetGetMethod() is null) continue;
                members.Add(new ShapeMember(p.Name, o => Unwrapped(() => p.GetValue(o))));
            }
            // A value tuple keeps its items in fields.
            if (IsValueTuple(type))
                foreach (var f in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    members.Add(new ShapeMember(f.Name, f.GetValue));
            return new TypeShape(type, members, PrintsMembers(type));
        }

        private static object? Unwrapped(Func<object?> get)
        {
            try { return get(); }
            catch (TargetInvocationException e) when (e.InnerException is not null)
            {
                ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        private static bool PrintsMembers(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] Type type)
        {
            if (type.IsPrimitive || type.IsEnum || type.IsPointer) return false;
            var toString = type.GetMethod(nameof(ToString), Type.EmptyTypes);
            if (toString is null || toString.DeclaringType == typeof(object) || toString.DeclaringType == typeof(ValueType)) return true;
            // Records (the compiler marks their ToString as generated) and anonymous types.
            return toString.IsDefined(typeof(CompilerGeneratedAttribute), false) || IsAnonymous(type);
        }

        internal static bool IsAnonymous(Type type)
            => type.IsDefined(typeof(CompilerGeneratedAttribute), false) && type.Name.IndexOf("AnonymousType", StringComparison.Ordinal) >= 0;

        private static bool IsValueTuple(Type type)
            => type.IsValueType && type.IsGenericType && type.Namespace == "System"
            && type.Name.StartsWith("ValueTuple`", StringComparison.Ordinal);
    }

    /// <summary>Collects the members of one <see cref="TypeShape"/>; <see cref="Register"/> adds it to the registry.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public sealed class ShapeBuilder<T>
    {
        private readonly bool _printsMembers;
        private readonly List<ShapeMember> _members = [];

        internal ShapeBuilder(bool printsMembers) => _printsMembers = printsMembers;

        /// <summary>Adds a member and its getter.</summary>
        public ShapeBuilder<T> Member(string name, Func<T, object?> get)
        {
            _members.Add(new ShapeMember(name, o => get((T)o)));
            return this;
        }

        /// <summary>Adds the shape to the registry.</summary>
        public void Register() => TypeShapes.Register(new TypeShape(typeof(T), _members, _printsMembers));
    }
}
