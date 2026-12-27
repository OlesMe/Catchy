namespace Catchy.Sdk.Checks.Actions
{
    public static class ExecutionModes
    {
        public static async Task RunWithMode(
            Func<Task> execute, TaskExecutionOptions opts, AssertionSettings settings,
            Action? onBeforeRetry = null)
        {
            var mode = opts.Mode == TaskExecutionMode.Default
                ? settings.DefaultFuncMode : opts.Mode;
            switch (mode)
            {
                case TaskExecutionMode.Polling: await RunPolling(execute, opts, settings, onBeforeRetry); break;
                case TaskExecutionMode.Retry: await RunRetry(execute, opts, onBeforeRetry); break;
                case TaskExecutionMode.During: await RunDuring(execute, opts, settings, onBeforeRetry); break;
                default: await execute(); break;
            }
        }

        public static async Task RunPolling(
            Func<Task> execute, TaskExecutionOptions opts, AssertionSettings settings,
            Action? onBeforeRetry = null)
        {
            var timeout = opts.Timeout ?? settings.DefaultPollingTimeout;
            var deadline = DateTime.UtcNow + timeout;
            AssertionException? last = null;
            while (true)
            {
                onBeforeRetry?.Invoke();
                last = null;
                try { await execute().ConfigureAwait(false); return; }
                catch (AssertionException ex) { last = ex; }
                var rem = deadline - DateTime.UtcNow;
                if (rem <= TimeSpan.Zero) break;
                await Task.Delay(opts.Interval < rem ? opts.Interval : rem).ConfigureAwait(false);
                if (DateTime.UtcNow >= deadline) break;
            }
            if (last is not null) throw last;
        }

        /// <summary>
        /// Runs <paramref name="execute"/> again and again for <see cref="TaskExecutionOptions.Timeout"/> (the default
        /// polling timeout when unset), once more when the time is up, and stops at the first failure.
        /// </summary>
        public static async Task RunDuring(
            Func<Task> execute, TaskExecutionOptions opts, AssertionSettings settings,
            Action? onBeforeRetry = null)
        {
            var length = opts.Timeout ?? settings.DefaultPollingTimeout;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                onBeforeRetry?.Invoke();
                await execute().ConfigureAwait(false);
                var rem = length - clock.Elapsed;
                if (rem <= TimeSpan.Zero) return;
                await Task.Delay(opts.Interval < rem ? opts.Interval : rem).ConfigureAwait(false);
            }
        }

        public static async Task RunRetry(
            Func<Task> execute, TaskExecutionOptions opts,
            Action? onBeforeRetry = null)
        {
            AssertionException? last = null;
            for (int i = 0; i <= opts.MaxRetries; i++)
            {
                if (i > 0) await Task.Delay(opts.Interval).ConfigureAwait(false);
                onBeforeRetry?.Invoke();
                last = null;
                try { await execute().ConfigureAwait(false); return; }
                catch (AssertionException ex) { last = ex; }
            }
            if (last is not null) throw last;
        }
    }
}
