using Microsoft.Playwright;

namespace Catchy.Sdk
{
    /// <summary>
    /// Names the Playwright calls a check makes after the check: in a Playwright trace they appear in a group titled with the
    /// chain's text (<c>Check.That(locator).IsVisible()</c>) at the line that wrote it, instead of as unrelated calls.
    /// </summary>
    /// <remarks>
    /// The group is Playwright's public <c>Tracing.GroupAsync</c> of the browser context of the checked object. It costs two
    /// calls to the browser per chain; a context that is not tracing ignores them.
    /// </remarks>
    public static class PwTrace
    {
        private static readonly AsyncLocal<bool> Inside = new();

        /// <summary>The browser context whose trace records the calls on <paramref name="target"/>; null when it is not a Playwright object that has one.</summary>
        public static IBrowserContext? ContextOf(object? target)
        {
            try
            {
                return target switch
                {
                    IBrowserContext context => context,
                    IPage page => page.Context,
                    IFrame frame => frame.Page?.Context,
                    ILocator locator => locator.Page?.Context,
                    _ => null,
                };
            }
            catch (Exception e) when (e is NotImplementedException or NotSupportedException or InvalidCastException)
            {
                return null;
            }
        }

        /// <summary>
        /// Runs the chain of <paramref name="pipeline"/> in a trace group titled with its text and located at its source, so
        /// every Playwright call its checks make appears under it in the trace. A target that is not Playwright's own (an
        /// implementation of the interface written for a test) has no trace, so the chain runs as it is.
        /// </summary>
        public static void NameChain(AssertionPipeline pipeline, object? target)
        {
            if (ContextOf(target) is null) return;
            pipeline.AddExecutionWrapper(async (p, next) =>
                await InZoneAsync(target!, ChainRenderer.Render(p.Links, int.MaxValue).chain, p.Source,
                    async () => { await next().ConfigureAwait(false); return true; }).ConfigureAwait(false));
        }

        /// <summary>
        /// Runs <paramref name="action"/> with the Playwright calls it makes on <paramref name="target"/> (a page, frame,
        /// locator or browser context) in a trace group titled <paramref name="title"/> at <paramref name="source"/>. Inside a
        /// group of this method, the outer one stays.
        /// </summary>
        public static async Task<T> InZoneAsync<T>(object target, string title, SourceLocation source, Func<Task<T>> action)
        {
            var context = ContextOf(target) ?? throw new ArgumentException($"PwTrace needs a Playwright object, not {target.GetType().FullName}.", nameof(target));
            if (Inside.Value) return await action().ConfigureAwait(false);

            await context.Tracing.GroupAsync(title, string.IsNullOrEmpty(source.File) ? null : new TracingGroupOptions
            {
                Location = new() { File = source.File, Line = source.Line, Column = 0 },
            }).ConfigureAwait(false);
            Inside.Value = true;
            try
            {
                return await action().ConfigureAwait(false);
            }
            finally
            {
                Inside.Value = false;
                await context.Tracing.GroupEndAsync().ConfigureAwait(false);
            }
        }
    }
}