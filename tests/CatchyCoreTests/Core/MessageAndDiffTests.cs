using Catchy;
using CatchyCoreTests.Core;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Core
{
    /// <summary>
    /// Verifies that error messages are informative: contain diffs, chain info,
    /// Because() context, and helpful null messages.
    /// </summary>
    public class MessageAndDiffTests
    {
        [Fact]
        public async Task Diff_ShouldShowPropertyName_WhenTopLevelPropDiffers()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);
            var expected = new UserEntity(1, "Alice", "a@b.com", 99); // Age differs

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(expected));

            Assert.NotNull(message);
            Assert.Contains("  Age: 30 != 99", message);
        }

        [Fact]
        public async Task Diff_ShouldShowBothActualAndExpectedValues()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);
            var expected = new UserEntity(1, "Alice", "a@b.com", 99);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(expected));

            Assert.NotNull(message);
            Assert.Contains("  Age: 30 != 99", message);
        }

        [Fact]
        public async Task Diff_ShouldShowMultipleMismatchedProperties()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);
            var expected = new UserEntity(2, "Bob", "b@c.com", 25);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(expected));

            Assert.NotNull(message);
            Assert.Contains("  Name: \"Alice\" != \"Bob\"", message);
            Assert.Contains("  Id: 1 != 2", message);
        }

        [Fact]
        public async Task Diff_ForAnonymousType_ShouldMentionDifferingProp()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(new { Id = 1, Name = "Bob", Email = "a@b.com", Age = 30 }));

            Assert.NotNull(message);
            Assert.Contains("  Name: \"Alice\" != \"Bob\"", message);
        }

        [Fact]
        public async Task Diff_ForTypedRule_ShouldMentionDifferingMappedProp()
        {
            var entity = new UserEntity(1, "Alice", "a@b.com", 30);
            var dto = new UserDto(1, "Alice", "a@b.com", 99);

            var rule = DeepEqualRule.For<UserEntity, UserDto>();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<UserEntity>(entity).IsEquivalentTo(dto).With(rule));

            Assert.NotNull(message);
            Assert.Contains("  Age: 30 != 99", message);
        }

        [Fact]
        public async Task Message_ShouldContainAssertionChain_WithHardAssertAndThat()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);
            var expected = new UserEntity(1, "Bob", "a@b.com", 30);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(expected));

            Assert.NotNull(message);
            // Chain header
            Assert.Contains("Assertion failed:", message);
            Assert.Contains("Check", message);
            Assert.Contains(".That(", message);
            Assert.Contains("IsEquivalentTo", message);
            // Body
            Assert.Contains("but differ:", message);
            Assert.Contains("  Name: \"Alice\" != \"Bob\"", message);
        }

        [Fact]
        public async Task Message_ShouldContainBecauseReason_WhenBecauseIsChained()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);
            var expected = new UserEntity(1, "Bob", "a@b.com", 30);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual)
                    .IsEquivalentTo(expected)
                    .Because("the user name must match the session"));

            Assert.NotNull(message);
            Assert.Contains("Because  : the user name must match the session", message);
            Assert.Contains("  Name: \"Alice\" != \"Bob\"", message);
        }

        [Fact]
        public async Task CountMessage_ShowsTheItemsTheCollectionHad()
        {
            var tags = new List<string> { "a", "b" };

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(tags).HasCount(3));

            Assert.NotNull(message);
            Assert.Contains("Expected 3 item(s), but had 2: [\"a\", \"b\"]", message);
        }

        [Fact]
        public async Task CountMessage_CutsALongCollection()
        {
            var numbers = Enumerable.Range(1, 30).ToList();

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(numbers).IsEmpty());

            Assert.NotNull(message);
            Assert.Contains("but had 30 item(s): [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, …]", message);
        }

        [Fact]
        public async Task Chain_IsShownAsWritten_WithoutTheTypeArgumentTheCompilerInferred()
        {
            var tags = new List<string> { "a", "b" };

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(tags).HasCount(3));

            Assert.NotNull(message);
            Assert.Contains(".That(tags).HasCount(3)", message);
            Assert.DoesNotContain("That<", message);
        }

        [Fact]
        public async Task Chain_ShowsTheTypeArgumentTheCallerWrote()
        {
            var entity = new UserEntity(1, "Alice", "a@b.com", 30);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<UserDto>(entity).IsNotNull());

            Assert.NotNull(message);
            Assert.Contains(".That<UserDto>(entity)", message);
        }

        [Fact]
        public async Task Failure_InAChainOfSeveralChecks_NamesTheCheckThatFailed()
        {
            var tags = new List<string> { "a", "b" };

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(tags).Contains("a").And().HasCount(3));

            Assert.NotNull(message);
            Assert.Contains("Failed   : .And().HasCount(3)", message);
        }

        [Fact]
        public async Task Failure_InAChainOfOneCheck_DoesNotRepeatTheChain()
        {
            var tags = new List<string> { "a", "b" };

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(tags).HasCount(3));

            Assert.NotNull(message);
            Assert.DoesNotContain("Failed   :", message);
        }

        [Fact]
        public async Task Message_WhenActualIsNull_ShouldSayExpectedValue()
        {
            UserEntity? actual = null;
            var expected = new UserEntity(1, "Alice", "a@b.com", 30);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(expected));

            Assert.Contains("Expected a value, but was null", message);
        }

        [Fact]
        public async Task Message_WhenExpectedIsNull_ShouldMentionNull()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo((UserEntity?)null));

            Assert.Contains("Expected equivalent to null, but was", message);
        }

        [Fact]
        public async Task SoftMode_AggregateMessage_ShouldContainAllFailures()
        {
            var verify = new SoftAsserter();

            var actual = new UserEntity(1, "Alice", "a@b.com", 30);

            await verify.That(actual).IsEquivalentTo(new UserEntity(2, "Alice", "a@b.com", 30)); // Id differs
            await verify.That(actual).IsEquivalentTo(new UserEntity(1, "Bob", "a@b.com", 30)); // Name differs

            Assert.Equal(2, verify.ErrorCount);

            var aggEx = await Assert.ThrowsAsync<AggregateAssertionException>(async () => throw verify.SoftState.AggregateException!);
            Assert.NotNull(aggEx);
            Assert.Equal(2, aggEx.InnerExceptions.Count);
        }

        [Fact]
        public async Task Message_ShouldNotContainTarget_Exception_ForCrossTypeComparison()
        {
            var actual = new UserEntity(1, "Alice", "a@b.com", 30);

            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(actual).IsEquivalentTo(new { Id = 1, Name = "Bob", Email = "a@b.com", Age = 30 }));

            Assert.NotNull(message);
            Assert.DoesNotContain("TargetException", message);
            Assert.DoesNotContain("Object does not match target type", message);
        }

        // Is/IsNot: the subject is the value; the expected expression is shown next to the expected value.
        [Fact]
        public async Task Is_Message_NamesTheValue_NotTheExpectedExpression()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(1).Is(2));

            Assert.Contains("Expected value to be 2, but was 1", message);
        }

        [Fact]
        public async Task Is_Message_ShowsAVariableExpectedExpressionInBrackets()
        {
            var limit = 2;
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(1).Is(limit));

            Assert.Contains("Expected value to be 2 [limit], but was 1", message);
        }

        [Fact]
        public async Task IsNot_Message_ShowsTheUnexpectedValue()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(3).IsNot(3));

            Assert.Contains("Expected value not to be 3, but it was", message);
        }

        // The chain in a failure shows the methods as they were called.
        [Fact]
        public async Task Throws_appears_in_the_chain_under_its_own_name()
        {
            var message = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That(async () => await Task.Yield()).Throws<InvalidOperationException>());

            Assert.Contains(".Throws<InvalidOperationException>()", message);
            Assert.DoesNotContain("DoesThrow", message);
        }
    }
}
