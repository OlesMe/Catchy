namespace Catchy
{
    /// <summary>
    /// Marks the values deep equality compares member by member, so the source generator registers the members of their
    /// types (and of the types those members hold) at compile time; NativeAOT has no other source for them.
    /// <list type="bullet">
    /// <item>On a parameter or a type parameter of an assertion: the type of the argument at each call site.</item>
    /// <item>On the assembly, with a type: a type the call sites do not name, such as a subtype or an interface
    /// implementation seen only at run time: <c>[assembly: ComparedByMembers(typeof(Circle))]</c>.</item>
    /// </list>
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Parameter | AttributeTargets.GenericParameter,
        AllowMultiple = true, Inherited = false)]
    public sealed class ComparedByMembersAttribute : Attribute
    {
        /// <summary>Marks a parameter or a type parameter.</summary>
        public ComparedByMembersAttribute() { }

        /// <summary>Registers <paramref name="type"/> for the assembly.</summary>
        public ComparedByMembersAttribute(Type type) => Type = type;

        /// <summary>The type registered by an assembly attribute; null on a parameter.</summary>
        public Type? Type { get; }
    }
}
