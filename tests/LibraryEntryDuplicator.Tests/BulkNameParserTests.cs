using System.Linq;
using LibraryEntryDuplicator.Services;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class BulkNameParserTests
    {
        [Fact]
        public void TrimsSurroundingWhitespace()
        {
            var result = BulkNameParser.Parse("  Halo Infinite  \n\tGears 5\t", null);

            Assert.Equal(new[] { "Halo Infinite", "Gears 5" }, result.Names.Select(n => n.Name));
        }

        [Fact]
        public void SkipsBlankLines()
        {
            var result = BulkNameParser.Parse("Halo Infinite\n\n   \n\nGears 5\n", null);

            Assert.Equal(2, result.Names.Count);
            Assert.Equal(4, result.SkippedLines);
        }

        [Fact]
        public void SkipsCommentLines()
        {
            var result = BulkNameParser.Parse("# xbox games\nHalo Infinite\n#Gears 5", null);

            Assert.Single(result.Names);
            Assert.Equal("Halo Infinite", result.Names[0].Name);
            Assert.Equal(2, result.SkippedLines);
        }

        [Theory]
        [InlineData("\n")]
        [InlineData("\r\n")]
        [InlineData("\r")]
        public void HandlesEveryLineEnding(string newline)
        {
            var result = BulkNameParser.Parse($"Halo Infinite{newline}Gears 5", null);

            Assert.Equal(2, result.Names.Count);
        }

        [Fact]
        public void PreservesPunctuation()
        {
            // Metadata providers match official titles far better with punctuation intact.
            var result = BulkNameParser.Parse("Halo 3: ODST\nTom Clancy's The Division 2", null);

            Assert.Equal("Halo 3: ODST", result.Names[0].Name);
            Assert.Equal("Tom Clancy's The Division 2", result.Names[1].Name);
        }

        [Fact]
        public void FlagsDuplicatesWithinInputButKeepsThem()
        {
            var result = BulkNameParser.Parse("Halo Infinite\nGears 5\nhalo infinite", null);

            Assert.Equal(3, result.Names.Count);
            Assert.Equal(1, result.DuplicateInInputCount);
            Assert.False(result.Names[0].IsDuplicateInInput);
            Assert.True(result.Names[2].IsDuplicateInInput);
        }

        [Fact]
        public void FlagsNamesAlreadyInLibraryCaseInsensitively()
        {
            var result = BulkNameParser.Parse("Halo Infinite\nGears 5", new[] { "HALO INFINITE" });

            Assert.True(result.Names[0].ExistsInLibrary);
            Assert.False(result.Names[1].ExistsInLibrary);
            Assert.Equal(1, result.ExistingInLibraryCount);
        }

        [Fact]
        public void ASingleLineOfCommasSplitsIntoSeveralNames()
        {
            var result = BulkNameParser.Parse("Halo Infinite, Gears 5, Forza Horizon 5", null);

            Assert.Equal(
                new[] { "Halo Infinite", "Gears 5", "Forza Horizon 5" },
                result.Names.Select(n => n.Name));
        }

        [Fact]
        public void CommasInsideAMultiLinePasteAreKept()
        {
            // "Papers, Please" is a real title. Splitting a multi-line paste on commas would
            // quietly turn one game into two.
            var result = BulkNameParser.Parse("Papers, Please\nHalo Infinite", null);

            Assert.Equal(
                new[] { "Papers, Please", "Halo Infinite" },
                result.Names.Select(n => n.Name));
        }

        [Fact]
        public void ASingleNameContainingACommaIsAmbiguousAndSplits()
        {
            // The one case the heuristic can't win: a lone "Papers, Please" on its own line is
            // indistinguishable from two comma-separated names. Splitting is the useful
            // reading, and adding a second line disambiguates it.
            var split = BulkNameParser.Parse("Papers, Please", null);
            Assert.Equal(2, split.Names.Count);

            var kept = BulkNameParser.Parse("Papers, Please\n", null);
            Assert.Equal("Papers, Please", Assert.Single(kept.Names).Name);
        }

        [Theory]
        [InlineData("A,B,C", 3)]
        [InlineData("A, B , C ", 3)]
        [InlineData("A,,B", 2)]
        [InlineData("A", 1)]
        public void CommaSplittingTrimsAndSkipsBlanks(string input, int expected)
        {
            Assert.Equal(expected, BulkNameParser.Parse(input, null).Names.Count);
        }

        [Fact]
        public void ReportsOneBasedLineNumbers()
        {
            var result = BulkNameParser.Parse("\n\nHalo Infinite", null);

            Assert.Equal(3, result.Names[0].LineNumber);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   \n\n  ")]
        public void ReturnsNothingForEmptyInput(string input)
        {
            Assert.Empty(BulkNameParser.Parse(input, null).Names);
        }
    }
}
