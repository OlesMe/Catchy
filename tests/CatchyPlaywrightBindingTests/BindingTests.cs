using System.Reflection;
using Catchy.Sdk;
using Microsoft.Playwright;
using Xunit;

namespace CatchyPlaywrightBindingTests;

public class BindingTests
{
    // Every internal member PwExpect uses (Locator.ExpectAsync, Frame.ExpectAsync, FrameExpectOptions,
    // ExpectedTextValue, FrameExpectResult, ScriptsHelper.SerializedArgument) is bound here, or the message names the
    // one Playwright no longer has.
    [Fact]
    public void Playwright_has_the_internal_Expect_api()
        => PwExpect.EnsureAvailable();

    // An accessor does not check the type of the object it gets, so PwExpect refuses an object Playwright did not
    // create before any accessor sees it.
    [Fact]
    public async Task An_object_that_Playwright_did_not_create_is_refused()
    {
        var locator = DispatchProxy.Create<ILocator, Stub>();
        var frame = DispatchProxy.Create<IFrame, Stub>();
        var context = DispatchProxy.Create<IBrowserContext, Stub>();

        await Assert.ThrowsAsync<ArgumentException>(() => PwExpect.OnLocatorAsync(locator, "to.be.visible", new PwExpectOptions()));
        await Assert.ThrowsAsync<ArgumentException>(() => PwExpect.OnFrameAsync(frame, null, "to.have.title", new PwExpectOptions()));
        Assert.Throws<ArgumentException>(() => PwExpect.BaseUrlOf(context));
    }

    public class Stub : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => null;
    }

    // ChannelOwner._connection, Connection.ApiZone, ApiZone and StackFrame, which PwTrace uses to name a check's
    // Playwright calls in the trace.
    [Fact]
    public void Playwright_has_the_internal_api_zone()
        => PwTrace.EnsureAvailable();
}
