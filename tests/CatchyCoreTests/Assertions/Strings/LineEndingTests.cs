using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Strings
{
    /// <summary>IgnoringLineEndings: \r\n, \r and \n compare as the same line ending in the string comparisons.</summary>
    public class LineEndingTests
    {
        private const string Windows = "first\r\nsecond\r\nthird";
        private const string Unix = "first\nsecond\nthird";
        private const string OldMac = "first\rsecond\rthird";

        [Fact]
        public async Task Line_endings_count_by_default()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(Windows).Is(Unix));

            AssertionFailureAsserts.ContainsAll(message, "(Ordinal)");
        }

        [Fact]
        public async Task Equality_ignores_them()
        {
            await Check.That(Windows).Is(Unix).IgnoringLineEndings();
            await Check.That(OldMac).Is(Windows).IgnoringLineEndings();
            await Check.That(Windows).IsOneOf("other", Unix).IgnoringLineEndings();
        }

        [Fact]
        public async Task Containment_and_affixes_ignore_them()
        {
            await Check.That(Windows).Contains("first\nsecond").And().StartsWith("first\n").And().EndsWith("second\nthird")
                .And().ContainsAll("first\nsecond", "second\rthird").And().ContainsAny("none", "second\nthird")
                .IgnoringLineEndings();
        }

        [Fact]
        public async Task Negated_checks_ignore_them()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(Windows).DoesNotContain("first\nsecond").IgnoringLineEndings());

            AssertionFailureAsserts.ContainsAll(message, "not to contain");
            await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(Windows).IsNot(Unix).IgnoringLineEndings());
            await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(Windows).DoesNotStartWith("first\n").IgnoringLineEndings());
            await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That(Windows).DoesNotEndWith("\nthird").IgnoringLineEndings());
        }

        [Fact]
        public async Task It_combines_with_the_case_modifier()
        {
            await Check.That(Windows).Is("FIRST\nSECOND\nTHIRD").IgnoringLineEndings().IgnoringCase();
        }

        [Fact]
        public async Task A_failure_names_the_mode_and_points_at_the_real_difference()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That("first\r\nsecond\r\nthird").Is("first\nsecond\nTHIRD").IgnoringLineEndings());

            AssertionFailureAsserts.ContainsAll(message, "(Ordinal, ignoring line endings)", "index 13");
        }

        [Fact]
        public async Task RespectingLineEndings_undoes_a_wider_setting()
        {
            var asserter = new StatefulAsserter(new AssertionSettings { IgnoreLineEndings = true });
            await asserter.That(Windows).Is(Unix);

            await TestHelpers.ShouldFailWithMessageAsync(async () => await asserter.That(Windows).Is(Unix).RespectingLineEndings());
        }

        // These checks read the comparison when the chain was built, before a trailing modifier could set it.
        [Fact]
        public async Task Every_string_comparison_reads_a_trailing_case_modifier()
        {
            await Check.That(Windows).ContainsLine("SECOND").IgnoringCase();
            await Check.That(Windows).ContainsAll("FIRST", "THIRD").IgnoringCase();
            await Check.That(Windows).ContainsAny("NONE", "THIRD").IgnoringCase();
            await Check.That("abc").IsOneOf("x", "ABC").IgnoringCase();
            await TestHelpers.ShouldFailWithMessageAsync(async () => await Check.That("abc").IsNot("ABC").IgnoringCase());
        }
    }
}
