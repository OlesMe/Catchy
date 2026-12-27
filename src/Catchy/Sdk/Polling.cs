namespace Catchy.Sdk
{
    /// <summary>Pipeline slots for waiting checks.</summary>
    public static class PollingSlots
    {
        /// <summary>
        /// How long the waiting checks of this chain poll; <see cref="AssertionSettings.DefaultPollingTimeout"/> when not
        /// set. An integration's <c>WithTimeout(...)</c> sets it.
        /// </summary>
        public static readonly SlotKey<TimeSpan?> Timeout = new();
    }

    /// <summary>
    /// Waiting by polling from the test side: read, check, wait <see cref="AssertionSettings.DefaultPollingInterval"/>,
    /// read again, until the condition holds or the timeout passes. For values that change outside the test (a page, a
    /// queue, a file). A library with its own waiting (Playwright's <c>Expect</c>) uses that instead.
    /// </summary>
    /// <remarks>
    /// <paramref name="retryOn"/> decides which exceptions mean "not yet" (an element that is stale or not there yet);
    /// they go to <see cref="AssertionSettings.OnInterimError"/> and the last one is part of the failure. Any other
    /// exception ends the wait at once.
    /// </remarks>
    public static class Polling
    {
        /// <summary>The timeout for <paramref name="pipeline"/>: its <see cref="PollingSlots.Timeout"/>, else the settings' default.</summary>
        public static TimeSpan GetTimeout(AssertionPipeline pipeline)
            => pipeline.Slots.TryGet(PollingSlots.Timeout, out TimeSpan? timeout) && timeout is { } t
                ? t
                : pipeline.Settings.DefaultPollingTimeout;

        /// <summary>
        /// A check that polls <paramref name="read"/> until <paramref name="holds"/> accepts what it returns. On timeout the
        /// failure is <paramref name="describe"/> of the last value read (default when none was), the time waited and the
        /// last error <paramref name="retryOn"/> accepted.
        /// </summary>
        /// <example>
        /// <code>
        /// a.Op(x => Polling.Check(() => queue.Count, n => n == 0, n => $"Expected an empty queue, but it had {n} items",
        ///     x.GetPipeline(), x.IsSkipped()));
        /// </code>
        /// </example>
        public static CheckOperation Check<T>(Func<T> read, Func<T, bool> holds, Func<T?, string> describe,
            AssertionPipeline pipeline, bool isSkipped, Func<Exception, bool>? retryOn = null)
        {
            T? last = default;
            Exception? lastError = null;
            var timeout = TimeSpan.Zero;

            return CheckOperation.Async(
                async () =>
                {
                    timeout = GetTimeout(pipeline);
                    var deadline = DateTime.UtcNow + timeout;
                    while (true)
                    {
                        try
                        {
                            last = read();
                            lastError = null;
                            if (holds(last)) return true;
                        }
                        catch (Exception ex) when (retryOn?.Invoke(ex) == true)
                        {
                            lastError = ex;
                            await ReportInterimAsync(ex, pipeline).ConfigureAwait(false);
                        }

                        var remaining = deadline - DateTime.UtcNow;
                        if (remaining <= TimeSpan.Zero) return false;
                        await Task.Delay(Shorter(remaining, pipeline.Settings.DefaultPollingInterval)).ConfigureAwait(false);
                    }
                },
                () => describe(last) + Within(timeout)
                    + (lastError is null ? "" : $" (last error: {lastError.GetType().Name}: {FirstLine(lastError.Message)})"),
                isSkipped);
        }

        /// <summary>
        /// Waits for <paramref name="read"/> to return without an exception <paramref name="retryOn"/> accepts, and returns
        /// its value; on timeout the last such exception is thrown. For a value a chain continues from, read while the
        /// checks run (an element that has to appear first), where the pipeline reports the exception as the failure.
        /// </summary>
        public static T Until<T>(Func<T> read, AssertionPipeline pipeline, Func<Exception, bool> retryOn)
        {
            var deadline = DateTime.UtcNow + GetTimeout(pipeline);
            while (true)
            {
                try { return read(); }
                catch (Exception ex) when (retryOn(ex) && DateTime.UtcNow < deadline)
                {
                    ReportInterimAsync(ex, pipeline).AsTask().GetAwaiter().GetResult();
                }
                Thread.Sleep(Shorter(deadline - DateTime.UtcNow, pipeline.Settings.DefaultPollingInterval));
            }
        }

        /// <summary><c>" within 300 ms"</c> for a failure message; empty for no wait.</summary>
        public static string Within(TimeSpan timeout)
            => timeout > TimeSpan.Zero ? $" within {timeout.TotalMilliseconds:0} ms" : "";

        private static TimeSpan Shorter(TimeSpan remaining, TimeSpan interval)
            => remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining < interval ? remaining : interval;

        private static string FirstLine(string message)
        {
            var end = message.IndexOfAny(['\r', '\n']);
            return end < 0 ? message : message.Substring(0, end);
        }

        internal static async ValueTask ReportInterimAsync(Exception ex, AssertionPipeline pipeline)
        {
            foreach (var callback in pipeline.Settings.OnInterimError)
            {
                try { await callback(ex, pipeline).ConfigureAwait(false); }
                catch { /* a failing diagnostics callback must not change the outcome of the wait */ }
            }
        }
    }
}
