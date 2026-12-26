using Catchy;
using CatchyTestHelpers;
using static Catchy.StatelessAlias;

namespace CatchyCoreTests.Assertions.Objects
{
    /// <summary>Members paired across types: by name, by name ignoring case, and by Match aliases.</summary>
    public class EquivalenceRuleTests
    {
        public record Person(int Id, string FullName, int Age);
        public record PersonDto(int Id, string Name, int Age);
        public record Upper(int ID, string Name);
        public record Lower(int Id, string Name);

        [Fact]
        public async Task For_rule_pairs_an_alias_and_compares_the_rest_by_name()
        {
            var rule = DeepEqualRule.For<Person, PersonDto>().Match(p => p.FullName, d => d.Name);

            await Check.That<Person>(new Person(1, "Ann", 30)).IsEquivalentTo(new PersonDto(1, "Ann", 30)).With(rule);
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<Person>(new Person(1, "Ann", 30)).IsEquivalentTo(new PersonDto(1, "Ann", 31)).With(rule));
            AssertionFailureAsserts.ContainsAll(msg, "Age: 30 != 31");
            Assert.DoesNotContain("missing on", msg);
        }

        [Fact]
        public async Task For_rule_reports_an_alias_by_both_names()
        {
            var rule = DeepEqualRule.For<Person, PersonDto>().Match(p => p.FullName, d => d.Name);

            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That<Person>(new Person(1, "Ann", 30)).IsEquivalentTo(new PersonDto(1, "Anne", 30)).With(rule));
            AssertionFailureAsserts.ContainsAll(msg, "FullName → Name: \"Ann\" != \"Anne\"");
        }

        [Fact]
        public async Task Explicit_rule_compares_only_its_matches()
        {
            var rule = DeepEqualRule.Explicit<Person, PersonDto>().Match(p => p.FullName, d => d.Name);

            await Check.That<Person>(new Person(1, "Ann", 30)).IsEquivalentTo(new PersonDto(2, "Ann", 99)).With(rule);
        }

        [Fact]
        public async Task Explicit_rule_without_a_match_is_refused()
        {
            var rule = DeepEqualRule.Explicit<Person, PersonDto>();

            var ex = await Assert.ThrowsAnyAsync<Exception>(async () =>
                await Check.That<Person>(new Person(1, "Ann", 30)).IsEquivalentTo(new PersonDto(1, "Ann", 30)).With(rule));
            Assert.Contains("has no Match", ex.ToString());
        }

        [Fact]
        public void Explicit_rule_has_nothing_to_exclude()
        {
            Assert.Throws<InvalidOperationException>(() => DeepEqualRule.Explicit<Person, PersonDto>().Exclude(p => p.Age));
        }

        [Fact]
        public async Task Member_names_pair_ignoring_case_when_asked()
        {
            await Check.That((object)new Upper(1, "a")).IsEquivalentTo(new Lower(1, "a"))
                .With((EqualsOptions o) => o.IgnoreMemberNameCase = true);

            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((object)new Upper(1, "a")).IsEquivalentTo(new Lower(1, "a")));
            AssertionFailureAsserts.ContainsAll(msg, "ID: present on actual, missing on expected");
        }

        [Fact]
        public async Task Excluded_member_is_left_out_of_every_item()
        {
            Lower[] actual = [new(1, "a"), new(2, "b")];
            Lower[] expected = [new(7, "a"), new(8, "b")];

            await Check.That(actual).IsEquivalentTo(expected)
                .With((EqualsOptions o) => o.ExcludedProperties.Add("Id"));
        }

        [Fact]
        public async Task Excluded_member_is_not_reported_as_missing()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((object)new Upper(1, "a")).IsEquivalentTo(new Lower(1, "b"))
                    .With((EqualsOptions o) => o.ExcludedProperties.AddRange(["ID", "Id"])));
            AssertionFailureAsserts.ContainsAll(msg, "Name: \"a\" != \"b\"");
            Assert.DoesNotContain("missing on", msg);
        }

        [Fact]
        public async Task Failure_says_how_the_values_were_compared()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((object)new Lower(1, "a")).IsEquivalentTo(new Lower(2, "B"))
                    .With((EqualsOptions o) =>
                    {
                        o.StringComparison = StringComparison.OrdinalIgnoreCase;
                        o.ExcludedProperties.Add("Name");
                    }));
            AssertionFailureAsserts.ContainsAll(msg, "Id: 1 != 2", "compared with: strings by OrdinalIgnoreCase; excluding Name");
        }

        [Fact]
        public async Task Failure_names_the_rules_of_the_chain()
        {
            var rule = DeepEqualRule.For<Person, PersonDto>().Match(p => p.FullName, d => d.Name);

            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((object)new[] { new Person(1, "Ann", 30) }).IsEquivalentTo(new[] { new PersonDto(1, "Ann", 31) })
                    .With(rule));
            AssertionFailureAsserts.ContainsAll(msg, "compared with: rules for Person → PersonDto");
        }

        [Fact]
        public async Task Default_comparison_adds_no_line()
        {
            var msg = await TestHelpers.ShouldFailWithMessageAsync(async () =>
                await Check.That((object)new Lower(1, "a")).IsEquivalentTo(new Lower(2, "a")));
            Assert.DoesNotContain("compared with", msg);
        }
    }
}
