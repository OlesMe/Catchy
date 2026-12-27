using System.Diagnostics;
using System.Text;
using Catchy.Sdk.Checks.Actions;

namespace Catchy.Sdk
{
    public static partial class PipelineExtensions
    {
        /// <summary>
        /// Creates an assertion pipeline and builds the entry-point chain link.
        /// All parameters are named — pass only what applies to your entry point.
        /// </summary>
        /// <param name="asserterExpr">
        ///   CAE-captured name of the asserter variable (e.g. "Stateless.Verify", "softAssert").
        ///   Defaults to "Stateless.Verify" when null.
        /// </param>
        /// <param name="methodName">Entry-point method name ("That", "ThatEachOf", etc.).</param>
        /// <param name="file">Pass your [CallerFilePath] value.</param>
        /// <param name="line">Pass your [CallerLineNumber] value.</param>
        /// <param name="member">Pass your [CallerMemberName] value.</param>
        /// <param name="valueExpr">Single CAE-captured value expression (most entry points).</param>
        /// <param name="valueExprs">
        ///   Multiple CAE-captured expressions (arity-N generated overloads).
        ///   Mutually exclusive with <paramref name="valueExpr"/>.
        /// </param>
        /// <param name="genericType">
        ///   The type argument the caller wrote (<c>ThatType&lt;T&gt;</c>). Entry points whose type argument the
        ///   compiler infers leave it out: the chain is shown as written.
        /// </param>
        public static AssertionPipeline NewPipeline(
            this Asserter a,
            string? asserterExpr = null,
            string methodName = "That",
            string? file = null,
            int line = 0,
            string? member = null,
            string? valueExpr = null,
            string?[]? valueExprs = null,
            Type? genericType = null)
        {
            var p = new AssertionPipeline(
                a._settings,
                new SourceLocation(file, line, member),
                a._softState,
                a._isNoOp);

            BuildEntryLink(
                p.Links,
                asserterExpr,
                methodName,
                type: genericType,
                exprs: valueExpr is not null ? [valueExpr] : valueExprs);

            p.EntryLinkCount = p.Links.Count;
            return p;
        }

        private static void BuildEntryLink(
            List<string> links,
            string? asserterExpr,
            string methodName,
            Type? type,
            string?[]? exprs)
        {
            links.Add(asserterExpr ?? "");

            if (type is not null)
            {
                links.Add($".{methodName}<");
                links.Add(TypeHelper.FriendlyName(type));
                links.Add(">(");
            }
            else
            {
                links.Add($".{methodName}(");
            }

            if (exprs is not null)
            {
                bool first = true;
                foreach (var e in exprs)
                {
                    if (string.IsNullOrEmpty(e)) continue;
                    if (!first) links.Add(", ");
                    links.Add(e!);
                    first = false;
                }
            }

            links.Add(")");
        }
    }

    public sealed class AssertionPipeline
    {
        public AssertionSettings Settings { get; set; }
        public SoftState? SoftState { get; set; }
        internal bool _isNoOp;
        public readonly List<string> Links = [];
        public readonly List<CheckOperation> Ops = [];

        public readonly SourceLocation Source;
        public bool IsSkipped { get; set; } = false;
        public string? BecauseMessage { get; set; } = null;

        private SlotContainer? _container;
        private Dictionary<Type, object>? _orderingRuleOverrides;
        private DeepEqualRuleContainer? _deepEqualRuleContainer;
        private IDeepEqualRule? _deepEqualRule;
        private readonly bool _bypassExecutionWrappersAndHooks;
        private bool _stopSoftChain;

        public SlotContainer Slots { get { _container ??= new(); return _container; } }
        public bool IsSoft => SoftState is not null;
        public bool HasFailures => SoftState?.HasFailures ?? false;

        internal AssertionPipeline(AssertionSettings settings, SourceLocation source, SoftState? softState = null, bool isNoOp = false, bool bypassExecutionWrappersAndHooks = false)
        {
            Settings = settings;
            SoftState = softState;
            _isNoOp = isNoOp;
            _bypassExecutionWrappersAndHooks = bypassExecutionWrappersAndHooks;
            Source = source;
        }

        public void SetOrderingRule<T>(IOrderingRule<T> rule)
        {
            _orderingRuleOverrides ??= [];
            _orderingRuleOverrides[typeof(T)] = rule;
        }

        public IOrderingRule<T>? GetOrderingRule<T>()
        {
            if (_orderingRuleOverrides?.TryGetValue(typeof(T), out var obj) == true)
                return obj as IOrderingRule<T>;
            return null;
        }

        public IOrderingRule<T>? GetEffectiveOrderingRule<T>()
            => GetOrderingRule<T>() ?? Settings.OrderingRules?.TryGet<T>();

        public DeepEqualRuleContainer GetDeepEqualRuleContainer()
        {
            _deepEqualRuleContainer ??= new();
            return _deepEqualRuleContainer;
        }

        public DeepEqualRuleContainer? GetEffectiveDeepEqualRuleContainer()
        {
            var chainRules = _deepEqualRuleContainer;
            var settingsRules = Settings.DeepEqualRules;

            if (chainRules is null) return settingsRules;
            if (settingsRules is null) return chainRules;

            var merged = settingsRules.Clone();
            merged.MergeFrom(chainRules);
            return merged;
        }

        public void SetDeepEqualRule(IDeepEqualRule? rule)
        {
            _deepEqualRule = rule;
        }

        public IDeepEqualRule? GetDeepEqualRule()
        {
            return _deepEqualRule;
        }

        public IDeepEqualRule? GetEffectiveDeepEqualRule()
            => GetDeepEqualRule();

        // Links.Count when each check was added, and when the entry call ended: they say which links belong to a check.
        private readonly List<int> _opLinkEnd = [];
        internal int EntryLinkCount { get; set; }
        private int _currentOp = -1;

        public void AddOp(CheckOperation op)
        {
            Ops.Add(op);
            _opLinkEnd.Add(Links.Count);
        }

        // The links of the check that is running, when the chain has several checks; null when they cannot be told.
        private string? FailedLinks(IReadOnlyList<string> links)
        {
            int i = _currentOp;
            if (Ops.Count < 2 || _opLinkEnd.Count != Ops.Count || i < 0 || i >= Ops.Count) return null;
            int start = i == 0 ? EntryLinkCount : _opLinkEnd[i - 1];
            int end = _opLinkEnd[i];
            if (start <= 0 || end <= start || end > links.Count) return null;
            var text = string.Concat(links.Skip(start).Take(end - start));
            return text.Length > 80 ? text.Substring(0, 77) + "..." : text;
        }

        // Asynchronously provided values of this chain, in the order they were created. A check added after one of them
        // awaits it (and those before it) when it runs; a check added earlier does not, so a value read later in the
        // chain is read after the earlier checks.
        private List<Func<Task>>? _resolvers;

        internal void AddResolver(Func<Task> resolve) => (_resolvers ??= []).Add(resolve);

        private List<Func<AssertionPipeline, Func<ValueTask>, ValueTask>>? _chainWrappers;

        /// <summary>
        /// Adds a wrapper around this chain's run, with the contract of <see cref="AssertionSettings.OnExecution"/> (call
        /// <c>next</c> to run the checks) but for this chain only: an integration's entry can run its chains in a scope
        /// of the library it integrates (Catchy.Playwright names them in the Playwright trace). Runs inside the
        /// settings' wrappers.
        /// </summary>
        public void AddExecutionWrapper(Func<AssertionPipeline, Func<ValueTask>, ValueTask> wrapper)
            => (_chainWrappers ??= []).Add(wrapper);

        private Func<ValueTask> Wrap(Func<ValueTask> inner, IReadOnlyList<Func<AssertionPipeline, Func<ValueTask>, ValueTask>> wrappers)
        {
            var next = inner;
            for (int w = wrappers.Count - 1; w >= 0; w--)
            {
                var wrapper = wrappers[w];
                var curNext = next;
                next = () => wrapper(this, curNext);
            }
            return next;
        }

        internal int ResolverCount => _resolvers?.Count ?? 0;

        internal async Task ResolveAsync(int count)
        {
            for (int i = 0; i < count; i++)
                await _resolvers![i]().ConfigureAwait(false);
        }

        [DebuggerHidden, StackTraceHidden]
        internal async Task RunAsync()
        {
            if (Ops.Count == 0 || IsSkipped || _isNoOp) return;

            var wrappers = _bypassExecutionWrappersAndHooks ? [] : Settings.OnExecution;

            [DebuggerHidden, StackTraceHidden]
            async ValueTask core()
            {
                IReadOnlyList<string> links = Links;

                int i = 0;
                while (i < Ops.Count)
                {
                    _stopSoftChain = false;
                    _currentOp = i;
                    await ExecuteAsync(Ops[i], links).ConfigureAwait(false);
                    i++;
                    // In soft mode a failed precondition (a guard, or a value that could not be computed) ends the
                    // chain: the checks after it would only fail again for the same reason.
                    if (_stopSoftChain)
                    {
                        for (; i < Ops.Count; i++)
                            await NotifyAsync(BuildInfo(Ops[i], links, AssertionStatus.Skipped, null, default)).ConfigureAwait(false);
                    }
                }
            }

            Func<ValueTask> next = core;
            // The chain's own wrappers run closest to the checks, the settings' wrappers around them; in each list the
            // first added runs outermost.
            if (!_bypassExecutionWrappersAndHooks && _chainWrappers is { Count: > 0 })
                next = Wrap(next, _chainWrappers);
            if (wrappers.Count > 0)
                next = Wrap(next, wrappers);

            try
            {
                await next().ConfigureAwait(false);
            }
            catch (AssertionException)
            {
                throw;
            }
            catch (HookException)
            {
                throw; // already reports the hook errors and the assertion's own failure; the hooks must not run again
            }
            catch (Exception ex)
            {
                // Final guardrail: never leak raw exceptions out of assertion await path.
                var (chain, message) = FormatFailure(Links, $"{ex.GetType().Name}: {ex.Message}", null, default);

                var wrapped = new AssertionException(message, ex)
                {
                    Chain = chain,
                    Body = ex.Message,
                    AssertionSource = Source
                };

                var info = new AssertionInfo(Links, Source, null, null, BecauseMessage, AssertionStatus.Failed, default, wrapped);
                await NotifyAsync(info).ConfigureAwait(false);
                throw wrapped;
            }
        }

        public AssertionPipeline NewPipeline()
            => new(Settings, Source, SoftState, _isNoOp, _bypassExecutionWrappersAndHooks);

        internal AssertionPipeline NewPipeline(bool bypassExecutionWrappersAndHooks)
            => new(Settings, Source, SoftState, _isNoOp, bypassExecutionWrappersAndHooks);

        public bool GetIsSkipped() => IsSkipped;
        public AssertionSettings GetSettings() => Settings;
        public List<string> GetLinks() => Links;

        // True while a polled or retried chain makes an attempt: a failure must reach the loop as an exception, also in
        // soft mode, where only the last attempt's failure is collected. The results of an attempt are held back from
        // OnAssertion until the attempts end, so the hooks see the chain's outcome once.
        private bool _probing;
        private CheckOperation? _failedAttempt;
        private List<AssertionInfo>? _attemptResults;
        // The attempts of a polled, retried or held chain: the mode, a clock from the first attempt, the attempts so far
        // with the time the current one started, and how to build the current attempt's failure again with a first line
        // that tells how the attempts went. Only the last attempt's failure gets that line, and only the loop knows which
        // attempt was the last.
        private TaskExecutionMode _attemptMode;
        private TimeSpan _attemptLength;
        private Stopwatch? _attemptClock;
        private int _attempts;
        private TimeSpan _attemptStarted;
        private Func<string, (AssertionException Exception, AssertionInfo Info)>? _rebuildFailure;

        /// <summary>
        /// Runs the chain once, or polled or retried as <paramref name="options"/> say. A failed attempt goes to
        /// <see cref="AssertionSettings.OnInterimError"/>; <see cref="AssertionSettings.OnAssertion"/> sees the results of
        /// the last attempt only. In soft mode the attempts are not collected: when they run out, the last failure is, once.
        /// A chain run <see cref="TaskExecutionMode.During"/> a time stops at its first failed attempt. The failure starts
        /// with how the attempts went: how many, in how long, or how long the chain held.
        /// </summary>
        [DebuggerHidden, StackTraceHidden]
        internal async Task RunAsync(TaskExecutionOptions options)
        {
            var mode = options.Mode == TaskExecutionMode.Default ? Settings.DefaultFuncMode : options.Mode;
            if (mode is not (TaskExecutionMode.Polling or TaskExecutionMode.Retry or TaskExecutionMode.During))
            {
                await RunAsync().ConfigureAwait(false);
                return;
            }

            _probing = true;
            _attempts = 0;
            _attemptMode = mode;
            _attemptLength = options.Timeout ?? Settings.DefaultPollingTimeout;
            _attemptClock = Stopwatch.StartNew();
            AssertionException? failure = null;
            try
            {
                await ExecutionModes.RunWithMode(AttemptAsync, options, Settings).ConfigureAwait(false);
            }
            catch (AssertionException ex) when (!IsSoft || ShouldCatch(ex))
            {
                failure = ex;
                if (_rebuildFailure is not null)
                {
                    var (rebuilt, info) = _rebuildFailure(AttemptsLine());
                    failure = rebuilt;
                    if (_attemptResults is { } results)
                    {
                        var index = results.FindIndex(r => ReferenceEquals(r.Exception, ex));
                        if (index >= 0) results[index] = info;
                    }
                }
            }
            finally
            {
                _probing = false;
                _attemptClock = null;
                _rebuildFailure = null;
            }

            foreach (var result in _attemptResults ?? [])
                await NotifyAsync(result).ConfigureAwait(false);
            _attemptResults = null;

            if (failure is null) return;
            if (!IsSoft) throw failure;
            SoftState!.Capture(failure);
            await NotifySoftFailAsync(_failedAttempt!, Links, failure).ConfigureAwait(false);
        }

        /// <summary>
        /// Runs this chain once as part of an attempt of another chain (the check of <c>Returns</c>): a failure is thrown to
        /// that chain, and neither hooks nor soft collection see this one.
        /// </summary>
        [DebuggerHidden, StackTraceHidden]
        internal async Task RunAsProbeAsync()
        {
            if (TaskExecutionOptionsSlots.TryGet(this, out _))
                throw new InvalidOperationException("A chain checked on each attempt of another cannot be polled, retried or held "
                    + "itself: put Within, WithRetry or During on the outer chain.");
            var probing = _probing;
            var results = _attemptResults;
            _probing = true;
            _attemptResults = [];
            try
            {
                await RunAsync().ConfigureAwait(false);
            }
            finally
            {
                _probing = probing;
                _attemptResults = results;
            }
        }

        [DebuggerHidden, StackTraceHidden]
        private async Task AttemptAsync()
        {
            _attemptResults = [];
            _rebuildFailure = null;
            _attempts++;
            _attemptStarted = _attemptClock?.Elapsed ?? default;
            try
            {
                await RunAsync().ConfigureAwait(false);
            }
            // A failure during a held chain ends it: it is the outcome, not an interim error.
            catch (AssertionException ex) when (_attemptMode != TaskExecutionMode.During)
            {
                await Polling.ReportInterimAsync(ex, this).ConfigureAwait(false);
                throw;
            }
        }

        [DebuggerHidden, StackTraceHidden]
        public Task ExecuteAsync(CheckOperation op, IReadOnlyList<string> links)
        {
            if (_isNoOp) return Task.CompletedTask;
            if (IsSkipped)
            {
                var info = BuildInfo(op, links, AssertionStatus.Skipped, null, default);
                return NotifyAsync(info);
            }
            if (_probing)
            {
                _failedAttempt = op;
                return CheckAsync(op, links);
            }
            return IsSoft ? ExecuteSoftAsync(op, links) : CheckAsync(op, links);
        }

        [DebuggerHidden, StackTraceHidden]
        public async Task CheckAsync(CheckOperation op, IReadOnlyList<string> links)
        {
            var sw = Stopwatch.StartNew();
            bool passes;
            try
            {
                try
                {
                    // A check on a projected value is created now, so a failing projection is handled like a failing check.
                    if (op.CreateAtRun is { } create) op = create();
                    else if (op.CreateAtRunAsync is { } createAsync) op = await createAsync().ConfigureAwait(false);
                    passes = op.IsAsync
                        ? await op.PassesAsync!().ConfigureAwait(false)
                        : op.PassesSync!();
                }
                catch (AssertionException)
                {
                    sw.Stop();
                    throw;
                }
                catch (Exception originalEx)
                {
                    sw.Stop();
                    _stopSoftChain = true; // the value (or the check) could not be evaluated; later checks would hit the same
                    await ThrowWrappedAsync(originalEx, op, links, ShouldShowDuration(op) ? sw.Elapsed : default).ConfigureAwait(false);
                    return;
                }
                sw.Stop();

                bool showDur = ShouldShowDuration(op);

                if (!passes)
                {
                    _stopSoftChain = op.IsGuard;
                    await ThrowAsync(op, links, showDur ? sw.Elapsed : default).ConfigureAwait(false);
                }
                else
                {
                    var info = BuildInfo(op, links, AssertionStatus.Passed, null, showDur ? sw.Elapsed : default);
                    await NotifyAsync(info).ConfigureAwait(false);
                }
            }
            catch (AssertionException)
            {
                throw;
            }
        }

        [DebuggerHidden, StackTraceHidden]
        public async Task ExecuteSoftAsync(CheckOperation op, IReadOnlyList<string> links)
        {
            try { await CheckAsync(op, links).ConfigureAwait(false); }
            catch (AssertionException ex) when (ShouldCatch(ex)) { SoftState!.Capture(ex); await NotifySoftFailAsync(op, links, ex).ConfigureAwait(false); }
            catch (Exception ex) when (ShouldCatch(ex)) { SoftState!.Capture(ex); await NotifySoftFailAsync(op, links, ex).ConfigureAwait(false); }
        }

        public bool ShouldCatch(Exception ex)
        {
            var s = Settings;
            if (s.CatchAll) return true;
            var types = s.CaughtExceptionTypes;
            if (types.Count == 0) return ex is AssertionException;
            foreach (var t in types) if (t.IsInstanceOfType(ex)) return true;
            return false;
        }

        // The one place that lays out a failure message: chain, Because, body, hints, truncated links, duration, source.
        private (string chain, string message) FormatFailure(IReadOnlyList<string> links, string body, string? hints, TimeSpan duration)
            => MessageCulture.Invariant(() => FormatFailureCore(links, body, hints, duration));

        private (string chain, string message) FormatFailureCore(IReadOnlyList<string> links, string body, string? hints, TimeSpan duration)
        {
            var (chain, trunc) = ChainRenderer.Render(links, Settings.MaxChainLinkLength);
            var sb = new StringBuilder();

            if (!string.IsNullOrEmpty(chain))
            {
                sb.AppendLine("Assertion failed:");
                sb.Append("  ");
                sb.AppendLine(chain);
                sb.AppendLine();
            }

            if (!string.IsNullOrEmpty(BecauseMessage)) sb.AppendLine($"Because  : {BecauseMessage}");
            if (FailedLinks(links) is { } failedLinks) sb.AppendLine($"Failed   : {failedLinks}");
            sb.Append(body);
            if (hints is not null) { sb.AppendLine(); sb.Append(hints); }

            AppendTruncations(sb, trunc);
            AppendDuration(sb, duration);
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine($"Source   : {Path.GetFileName(Source.File)}:{Source.Line} ({Source.Member})");

            return (chain, sb.ToString().TrimEnd());
        }

        [DebuggerHidden, StackTraceHidden]
        public async Task ThrowAsync(CheckOperation op, IReadOnlyList<string> links, TimeSpan duration)
        {
            var failBody = op.FailBecause();
            var hints = MessageCulture.Invariant(() => BuildHints(op.HintsFactory?.Invoke()));
            var innerExceptions = op.InnerExceptionsFactory?.Invoke();

            AssertionException Build(string firstLine)
            {
                var body = firstLine + failBody;
                var (chain, message) = FormatFailure(links, body, hints, duration);
                return innerExceptions is { Count: > 0 }
                    ? new AggregateAssertionException(innerExceptions, message)
                    {
                        Chain = chain,
                        Body = body,
                        AssertionSource = Source
                    }
                    : new AssertionException(message)
                    {
                        Chain = chain,
                        Body = body,
                        AssertionSource = Source
                    };
            }

            var ex = Build("");
            if (_probing) _rebuildFailure = line => Rebuilt(Build(line), op, links, duration);
            await NotifyAsync(BuildInfo(op, links, AssertionStatus.Failed, ex, duration)).ConfigureAwait(false);
            throw ex;
        }

        private (AssertionException, AssertionInfo) Rebuilt(AssertionException ex, CheckOperation op, IReadOnlyList<string> links, TimeSpan duration)
            => (ex, BuildInfo(op, links, AssertionStatus.Failed, ex, duration));

        // The first line of the failure of a polled, retried or held chain's last attempt.
        private string AttemptsLine() => MessageCulture.Invariant(() =>
        {
            if (_attemptMode == TaskExecutionMode.During)
                return $"Held for {_attemptStarted.TotalMilliseconds:0} ms of {_attemptLength.TotalMilliseconds:0} ms, then attempt {_attempts} failed:\n";
            var elapsed = _attemptClock!.Elapsed.TotalMilliseconds;
            return _attempts == 1
                ? $"The only attempt failed, after {elapsed:0} ms:\n"
                : $"Failed {_attempts} attempts in {elapsed:0} ms, the last one:\n";
        });

        [DebuggerHidden, StackTraceHidden]
        private async Task ThrowWrappedAsync(Exception originalEx, CheckOperation op, IReadOnlyList<string> links, TimeSpan duration)
        {
            AssertionException Build(string firstLine)
            {
                var (chain, message) = FormatFailure(links, firstLine + $"{originalEx.GetType().Name}: {originalEx.Message}", null, duration);
                return new AssertionException(message, originalEx)
                {
                    Chain = chain,
                    Body = originalEx.Message,
                    AssertionSource = Source
                };
            }

            var ex = Build("");
            if (_probing) _rebuildFailure = line => Rebuilt(Build(line), op, links, duration);
            await NotifyAsync(BuildInfo(op, links, AssertionStatus.Failed, ex, duration)).ConfigureAwait(false);
            throw ex;
        }

        public async Task NotifyAsync(AssertionInfo info)
        {
            if (_isNoOp || _bypassExecutionWrappersAndHooks) return;
            if (_probing && _attemptResults is not null)
            {
                _attemptResults.Add(info);
                return;
            }
            await InvokeHooksAsync("OnAssertion", AssertionObservers.Current, Settings.OnAssertion, info).ConfigureAwait(false);
        }

        public async Task NotifySoftFailAsync(CheckOperation op, IReadOnlyList<string> links, Exception ex)
        {
            if (_bypassExecutionWrappersAndHooks) return;
            var handlers = Settings.OnSoftFailure;
            if (handlers.Count == 0) return;
            var info = BuildInfo(op, links, AssertionStatus.Failed, ex, default);
            await InvokeHooksAsync("OnSoftFailure", [], handlers, info).ConfigureAwait(false);
        }

        // Every hook runs. Their errors go to the OnHookError handlers; without handlers they are thrown as one
        // HookException that also carries the assertion's own failure, so neither is lost.
        private async Task InvokeHooksAsync(string hook, Func<AssertionInfo, ValueTask>[] observers,
            IReadOnlyList<Func<AssertionInfo, ValueTask>> hooks, AssertionInfo info)
        {
            List<Exception>? errors = null;
            for (int i = 0; i < observers.Length + hooks.Count; i++)
            {
                try { await (i < observers.Length ? observers[i] : hooks[i - observers.Length])(info).ConfigureAwait(false); }
                catch (Exception ex) { (errors ??= []).Add(ex); }
            }
            if (errors is null) return;

            var errorHandlers = Settings.OnHookError;
            if (errorHandlers.Count == 0)
                throw new HookException(hook, errors, info.Exception as AssertionException);

            foreach (var error in errors)
                for (int i = 0; i < errorHandlers.Count; i++)
                    await errorHandlers[i](new HookError(hook, error, info)).ConfigureAwait(false);
        }

        private AssertionInfo BuildInfo(CheckOperation op, IReadOnlyList<string> links,
            AssertionStatus status, Exception? ex, TimeSpan dur)
            => new(links, Source, op?.ActualObject, op?.ExpectedObject, BecauseMessage, status, dur, ex);

        private bool ShouldShowDuration(CheckOperation op)
            => Settings.ShowDuration == ShowDurationMode.Always
            || (Settings.ShowDuration == ShowDurationMode.AsyncOnly && op.IsAsync);

        private static void AppendTruncations(StringBuilder sb, IReadOnlyList<(string ph, string full)> trunc)
        {
            if (trunc.Count == 0) return;
            sb.AppendLine();
            sb.AppendLine(trunc.Count == 1 ? "One chain link was truncated:" : $"{trunc.Count} chain links were truncated:");
            foreach (var (ph, full) in trunc) sb.AppendLine($"  {ph} => \"{full}\"");
        }

        private static void AppendDuration(StringBuilder sb, TimeSpan duration)
        {
            if (duration == default) return;
            var durMs = duration.TotalMilliseconds;
            if (durMs > 0) { sb.AppendLine(); sb.AppendLine($"Duration : {durMs} ms"); }
        }

        private static string? BuildHints((string label, object? value, string? expr)[]? hints)
        {
            if (hints is null || hints.Length == 0) return null;
            var lines = new List<string>();
            foreach (var h in hints)
            {
                var v = ValueFormatter.Format(h.value);
                bool vL = v.Length > 50;
                bool eL = h.expr is { Length: > 20 } && !ExprFormat.IsLiteral(h.expr);
                if (!vL && !eL) continue;
                var vT = v.Length <= 200 ? v : v.Substring(0, 200) + "…";
                lines.Add(eL && !vL ? $"  ↳ {h.label}: {h.expr!}" : $"  ↳ {h.label}: {vT}{(eL ? $" [{h.expr}]" : "")}");
            }
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }
    }
}
