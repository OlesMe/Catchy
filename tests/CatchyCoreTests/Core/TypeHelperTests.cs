using Catchy.Sdk;

namespace CatchyCoreTests.Core
{
    public class TypeHelperTests
    {
        [Fact]
        public void Names_are_made_on_many_threads_at_once()
        {
            // Types that no other test names, so that each thread adds them to the cache.
            var types = typeof(object).Assembly.GetExportedTypes().Where(t => !t.IsGenericTypeDefinition && !t.IsByRefLike && t != typeof(void) && !t.IsPointer)
                .Select(t => typeof(Tuple<,>).MakeGenericType(typeof(TypeHelperTests), t)).ToArray();
            var expected = types.Select(t => $"Tuple<TypeHelperTests, {TypeHelper.FriendlyName(t.GetGenericArguments()[1])}>").ToArray();

            var names = new string[8][];
            using var start = new Barrier(names.Length);
            var threads = Enumerable.Range(0, names.Length).Select(i => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                names[i] = [.. types.Select(TypeHelper.FriendlyName)];
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
            Task.WaitAll(threads);

            Assert.All(names, n => Assert.Equal(expected, n));
        }
    }
}
