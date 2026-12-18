using Catchy;
using Catchy.Sdk;
using CatchyCoreTests.Helpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Core
{
    public class ChainTruncationTests
    {
        [Fact]
        public async Task Long_expression_is_truncated_in_chain()
        {
            // Create a very long variable expression by using a long local
            var veryLongVariableName_thatExceedsTheMaxLengthForChainLinksTruncation_definitelyOver60Chars = 42;
            var msg = await Catch.FailureOf(async ()
                => await Check.That(veryLongVariableName_thatExceedsTheMaxLengthForChainLinksTruncation_definitelyOver60Chars)
                    .Is(99));

            Assert.Contains("…[t1]", msg);
            Assert.Contains("t1 =>", msg); // truncation legend line
        }

        [Fact]
        public async Task Short_expression_is_not_truncated()
        {
            int x = 42;
            var msg = await Catch.FailureOf(async () => await Check.That(x).Is(99));
            Assert.DoesNotContain("[t1]", msg);
        }

        [Fact]
        public void A_long_lambda_keeps_its_signature_and_the_call_around_it()
        {
            const string lambda = "async () => { await Task.Delay(1); throw new ArgumentException(\"bad id\"); }";
            var (chain, trunc) = ChainRenderer.Render(["Assert.That(" + lambda + ")", ".Throws<InvalidOperationException>()"], 60);

            Assert.Equal("Assert.That(async () => { …[t1] }).Throws<InvalidOperationException>()", chain);
            Assert.Equal("t1", trunc.Single().ph);
            Assert.Equal("Assert.That(" + lambda + ")", trunc.Single().full);
        }

        [Fact]
        public void A_long_argument_is_cut_inside_its_parentheses()
        {
            const string name = "veryLongVariableName_thatExceedsTheMaxLengthForChainLinksTruncation_definitelyOver60Chars";
            var (chain, trunc) = ChainRenderer.Render(["Check.That(" + name + ")"], 60);

            Assert.StartsWith("Check.That(veryLong", chain);
            Assert.EndsWith("Over60Chars)", chain);
            Assert.Contains("…[t1]", chain);
            Assert.True(chain.Length <= 60 + "…[t1]".Length);
            Assert.Single(trunc);
        }

        [Fact]
        public void Brackets_inside_string_literals_do_not_confuse_the_cut()
        {
            const string link = ".Is(\"a literal with an opening ( and a { that is far longer than the limit\")";
            var (chain, _) = ChainRenderer.Render([link], 40);

            Assert.StartsWith(".Is(\"a lit", chain);
            Assert.EndsWith("limit\")", chain);
            Assert.Contains("…[t1]", chain);
        }

        [Fact]
        public void A_long_link_without_brackets_is_cut_as_text()
        {
            var link = new string('x', 100);
            var (chain, trunc) = ChainRenderer.Render([link], 40);

            Assert.Contains("…[t1]", chain);
            Assert.StartsWith("xxxxxx", chain);
            Assert.EndsWith("xxxxxx", chain);
            Assert.Equal(link, trunc.Single().full);
        }

        [Fact]
        public void Unbalanced_brackets_fall_back_to_the_text_cut()
        {
            var (chain, _) = ChainRenderer.Render([".Is(" + new string('y', 100)], 40);

            Assert.Contains("…[t1]", chain);
        }

        [Fact]
        public void A_link_within_the_limit_is_left_alone()
        {
            var (chain, trunc) = ChainRenderer.Render(["Assert.That(x)", ".Is(1)"], 60);

            Assert.Equal("Assert.That(x).Is(1)", chain);
            Assert.Empty(trunc);
        }

        [Fact]
        public async Task The_failure_message_shows_a_long_lambda_as_readable_code()
        {
            var msg = await Catch.FailureOf(async ()
                => await Check.That(async () => { await Task.Delay(1); throw new ArgumentException("bad id"); })
                    .Throws<InvalidOperationException>());

            Assert.Contains("Check.That(async () => { …[t1] }).Throws<InvalidOperationException>()", msg);
            Assert.Contains("t1 => \"async () => { await Task.Delay(1); throw new ArgumentException(\"bad id\"); }\"", msg);
        }
    }
}
