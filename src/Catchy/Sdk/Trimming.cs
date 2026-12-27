namespace Catchy.Sdk
{
    /// <summary>The messages of the trimming and NativeAOT annotations on APIs that need reflection.</summary>
    internal static class Trimming
    {
        public const string JsonSerialization =
            "Serializes the value with System.Text.Json reflection, which trimming and NativeAOT do not support; "
            + "compare with JSON text instead.";

        public const string TypeMembers =
            "Reads the members of a type given at run time by reflection; trimming can remove them.";

        public const string AssemblyTypes =
            "Reads all types of an assembly by reflection; trimming can remove them.";
    }
}
