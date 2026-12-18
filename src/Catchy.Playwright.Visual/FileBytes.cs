namespace Catchy.Sdk
{
    /// <summary>File reads and writes of baselines: asynchronous where the target has the asynchronous API.</summary>
    internal static class FileBytes
    {
        public static Task WriteAsync(string path, byte[] bytes)
        {
#if NETSTANDARD2_0
            File.WriteAllBytes(path, bytes);
            return Task.CompletedTask;
#else
            return File.WriteAllBytesAsync(path, bytes);
#endif
        }

        public static Task<byte[]> ReadAsync(string path)
        {
#if NETSTANDARD2_0
            return Task.FromResult(File.ReadAllBytes(path));
#else
            return File.ReadAllBytesAsync(path);
#endif
        }
    }
}
