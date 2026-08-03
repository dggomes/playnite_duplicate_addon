using RemotePlayDuplicator.Models;
using Xunit;

namespace RemotePlayDuplicator.Tests
{
    public class CopyRulesTests
    {
        [Fact]
        public void SingleDuplicateKeepsArtworkAndTitleMetadata()
        {
            // Duplicating one game usually means "another variant of this same game".
            var rules = CopyRules.SingleDuplicateDefaults();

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
            var rules = CopyRules.BulkRemoteDefaults();

            Assert.Equal(MediaMode.Clear, rules.Media);
            Assert.False(rules.CopyDescription);
            Assert.False(rules.CopyTitleProperties);
            Assert.False(rules.CopyReleaseInfo);
            Assert.False(rules.CopyNotes);
        }

        [Fact]
        public void BothPresetsKeepWhatMakesTheEntryLaunchable()
        {
            foreach (var rules in new[] { CopyRules.SingleDuplicateDefaults(), CopyRules.BulkRemoteDefaults() })
            {
                Assert.True(rules.CopyLaunchActions);
                Assert.True(rules.CopyLaunchContext);
                Assert.True(rules.CopyScripts);
                Assert.True(rules.CopyOrganization);
            }
        }

        [Fact]
        public void NeitherPresetInheritsUserStateOrRoms()
        {
            foreach (var rules in new[] { CopyRules.SingleDuplicateDefaults(), CopyRules.BulkRemoteDefaults() })
            {
                Assert.False(rules.CopyUserState);
                Assert.False(rules.CopyRoms);
            }
        }

        [Fact]
        public void OnlyBulkTagsEntriesByDefault()
        {
            Assert.Equal("Remote Play", CopyRules.BulkRemoteDefaults().AddTag);
            Assert.Null(CopyRules.SingleDuplicateDefaults().AddTag);
        }

        [Fact]
        public void CloneIsIndependentOfTheOriginal()
        {
            var rules = CopyRules.BulkRemoteDefaults();
            var copy = rules.Clone();

            copy.CopyLaunchActions = false;
            copy.Media = MediaMode.Reuse;
            copy.AddTag = "Changed";

            Assert.True(rules.CopyLaunchActions);
            Assert.Equal(MediaMode.Clear, rules.Media);
            Assert.Equal("Remote Play", rules.AddTag);
        }

        [Fact]
        public void PresetsAreFreshInstances()
        {
            var first = CopyRules.BulkRemoteDefaults();
            first.CopyLaunchActions = false;

            Assert.True(CopyRules.BulkRemoteDefaults().CopyLaunchActions);
        }
    }
}
