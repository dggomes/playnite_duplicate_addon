using LibraryEntryDuplicator.Models;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class CopyRulesTests
    {
        [Fact]
        public void SingleDuplicateKeepsArtworkAndTitleMetadata()
        {
            // Duplicating one game usually means "another variant of this same game".
            var rules = CopyRules.ExactCopyDefaults();

            Assert.Equal(MediaMode.Reuse, rules.Media);
            Assert.True(rules.CopyDescription);
            Assert.True(rules.CopyTitleProperties);
            Assert.True(rules.CopyReleaseInfo);
            Assert.True(rules.CopyNotes);
        }

        [Fact]
        public void BulkClearsArtworkAndTitleMetadata()
        {
            // Bulk entries are different games, so they must be able to receive their own.
            var rules = CopyRules.DistinctEntryDefaults();

            Assert.Equal(MediaMode.Clear, rules.Media);
            Assert.False(rules.CopyDescription);
            Assert.False(rules.CopyTitleProperties);
            Assert.False(rules.CopyReleaseInfo);
            Assert.False(rules.CopyNotes);
        }

        [Fact]
        public void BothPresetsKeepWhatMakesTheEntryLaunchable()
        {
            foreach (var rules in new[] { CopyRules.ExactCopyDefaults(), CopyRules.DistinctEntryDefaults() })
            {
                Assert.True(rules.CopyLaunchActions);
                Assert.True(rules.CopyLaunchContext);
            }
        }

        [Fact]
        public void DistinctEntriesInheritOnlyWhatMakesThemLaunchable()
        {
            // Everything else describes the template's own title, not the games being created
            // from it — a metadata download fills those in per entry.
            var rules = CopyRules.DistinctEntryDefaults();

            Assert.True(rules.CopyLaunchActions);
            Assert.True(rules.CopyLaunchContext);

            Assert.False(rules.CopyScripts);
            Assert.False(rules.CopyLinks);
            Assert.False(rules.CopyOrganization);
            Assert.False(rules.CopySortingName);
            Assert.False(rules.CopyDescription);
            Assert.False(rules.CopyTitleProperties);
            Assert.False(rules.CopyReleaseInfo);
            Assert.False(rules.CopyUserState);
            Assert.False(rules.CopyNotes);
            Assert.False(rules.CopyRoms);
            Assert.Equal(MediaMode.Clear, rules.Media);
        }

        [Fact]
        public void ExactCopiesStillInheritTheTemplatesSupportingFields()
        {
            var rules = CopyRules.ExactCopyDefaults();

            Assert.True(rules.CopyScripts);
            Assert.True(rules.CopyLinks);
            Assert.True(rules.CopyOrganization);
        }

        [Fact]
        public void NeitherPresetInheritsUserStateOrRoms()
        {
            foreach (var rules in new[] { CopyRules.ExactCopyDefaults(), CopyRules.DistinctEntryDefaults() })
            {
                Assert.False(rules.CopyUserState);
                Assert.False(rules.CopyRoms);
            }
        }

        [Fact]
        public void NeitherPresetTagsEntriesByDefault()
        {
            // Tagging is opt-in. A general-purpose duplicator shouldn't assume the copies are
            // cloud-gaming entries, or anything else in particular.
            Assert.Null(CopyRules.DistinctEntryDefaults().AddTag);
            Assert.Null(CopyRules.ExactCopyDefaults().AddTag);
        }

        [Fact]
        public void NeitherPresetOverridesSourceOrPlatform()
        {
            foreach (var rules in new[] { CopyRules.ExactCopyDefaults(), CopyRules.DistinctEntryDefaults() })
            {
                Assert.Null(rules.OverrideSource);
                Assert.Null(rules.OverridePlatform);
            }
        }

        [Fact]
        public void NeitherPresetRequestsACoverBadge()
        {
            // Badging is an opt-in extra for remote-play entries, not a default behaviour.
            foreach (var rules in new[] { CopyRules.ExactCopyDefaults(), CopyRules.DistinctEntryDefaults() })
            {
                Assert.Equal(RemotePlayPlatform.None, rules.RemotePlayPlatform);
            }
        }

        [Theory]
        [InlineData("Remote Play, Cloud", new[] { "Remote Play", "Cloud" })]
        [InlineData("Remote Play;Cloud", new[] { "Remote Play", "Cloud" })]
        [InlineData("  Remote Play ,  Cloud  ", new[] { "Remote Play", "Cloud" })]
        [InlineData("Cloud,,Cloud , cloud", new[] { "Cloud" })]
        [InlineData("Remote Play", new[] { "Remote Play" })]
        public void TheTagBoxAcceptsSeveralTags(string typed, string[] expected)
        {
            // One text box beats a tag editor, and Playnite tag names don't contain commas.
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = typed;

            Assert.Equal(expected, rules.AddTags);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(" , ; ")]
        public void AnEmptyTagBoxMeansNoTags(string typed)
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = typed;

            Assert.Empty(rules.AddTags);
            Assert.Null(rules.AddTag);
        }

        [Fact]
        public void TheTagBoxRoundTripsWhatItShows()
        {
            // What the dialog displays on reopen has to parse back to the same tags.
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Remote Play, Cloud, Xbox";

            var shown = rules.AddTag;
            var reparsed = CopyRules.DistinctEntryDefaults();
            reparsed.AddTag = shown;

            Assert.Equal(rules.AddTags, reparsed.AddTags);
        }

        [Fact]
        public void MultipleTagsCanBeAdded()
        {
            // The dialog's tag and the automatic Remote Play tag both feed this list.
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Cloud";
            rules.AddTags.Add("Remote Play");

            Assert.Equal(new[] { "Cloud", "Remote Play" }, rules.AddTags);
            Assert.Equal("Cloud, Remote Play", rules.AddTag);
        }

        [Fact]
        public void ClearingTheDialogTagClearsTheList()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Cloud";
            rules.AddTag = "   ";

            Assert.Empty(rules.AddTags);
            Assert.Null(rules.AddTag);
        }

        [Fact]
        public void CloningDoesNotShareTheTagList()
        {
            // MemberwiseClone is shallow — without an explicit copy, adding the Remote Play
            // tag to one entry's rules would leak into every other entry in the batch.
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Cloud";

            var copy = rules.Clone();
            copy.AddTags.Add("Remote Play");

            Assert.Single(rules.AddTags);
            Assert.Equal(2, copy.AddTags.Count);
        }

        [Fact]
        public void CloneIsIndependentOfTheOriginal()
        {
            var rules = CopyRules.DistinctEntryDefaults();
            rules.AddTag = "Cloud";
            var copy = rules.Clone();

            copy.CopyLaunchActions = false;
            copy.Media = MediaMode.Reuse;
            copy.AddTag = "Changed";
            copy.RemotePlayPlatform = RemotePlayPlatform.Xbox;

            Assert.True(rules.CopyLaunchActions);
            Assert.Equal(MediaMode.Clear, rules.Media);
            Assert.Equal("Cloud", rules.AddTag);
            Assert.Equal(RemotePlayPlatform.None, rules.RemotePlayPlatform);
        }

        [Fact]
        public void PresetsAreFreshInstances()
        {
            var first = CopyRules.DistinctEntryDefaults();
            first.CopyLaunchActions = false;

            Assert.True(CopyRules.DistinctEntryDefaults().CopyLaunchActions);
        }
    }
}
