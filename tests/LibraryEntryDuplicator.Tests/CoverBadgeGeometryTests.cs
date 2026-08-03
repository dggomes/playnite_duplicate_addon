using LibraryEntryDuplicator.Models;
using LibraryEntryDuplicator.Services;
using Xunit;

namespace LibraryEntryDuplicator.Tests
{
    public class CoverBadgeGeometryTests
    {
        [Fact]
        public void ReferenceCoverUsesTheValidatedPosterCoordinates()
        {
            var placement = CoverBadgeGeometry.Resolve(810, 1080, BadgeFitPolicy.Strict);

            Assert.True(placement.IsEligible);
            Assert.Equal(518, placement.X);
            Assert.Equal(768, placement.Y);
            Assert.Equal(261, placement.Width);
            Assert.Equal(282, placement.Height);
            Assert.True(placement.IsNativeSize);
        }

        [Fact]
        public void ReferencePlacementLeavesTheDocumentedMargins()
        {
            var placement = CoverBadgeGeometry.Resolve(810, 1080, BadgeFitPolicy.Strict);

            Assert.Equal(31, 810 - (placement.X + placement.Width));
            Assert.Equal(30, 1080 - (placement.Y + placement.Height));
        }

        [Fact]
        public void MarginConstantsMatchTheSpec()
        {
            Assert.Equal(31, CoverBadgeGeometry.ReferenceRightMargin);
            Assert.Equal(30, CoverBadgeGeometry.ReferenceBottomMargin);
        }

        [Theory]
        [InlineData(600, 900)]
        [InlineData(1620, 2160)]
        [InlineData(811, 1080)]
        [InlineData(810, 1081)]
        public void StrictPolicyRefusesAnythingButTheReferenceCanvas(int width, int height)
        {
            var placement = CoverBadgeGeometry.Resolve(width, height, BadgeFitPolicy.Strict);

            Assert.False(placement.IsEligible);
            Assert.Contains("expected", placement.Reason);
            Assert.Contains($"{width}x{height}", placement.Reason);
        }

        [Fact]
        public void StrictRejectionExplainsHowToOptIn()
        {
            var placement = CoverBadgeGeometry.Resolve(600, 900, BadgeFitPolicy.Strict);

            Assert.Contains("proportional", placement.Reason);
        }

        [Fact]
        public void ProportionalPolicyScalesADoubleSizeCoverExactly()
        {
            var placement = CoverBadgeGeometry.Resolve(1620, 2160, BadgeFitPolicy.Proportional);

            Assert.True(placement.IsEligible);
            Assert.Equal(522, placement.Width);
            Assert.Equal(564, placement.Height);
            Assert.Equal(62, 1620 - (placement.X + placement.Width));
            Assert.False(placement.IsNativeSize);
        }

        [Fact]
        public void ProportionalPolicyPreservesTheBadgeAspectRatio()
        {
            var placement = CoverBadgeGeometry.Resolve(1215, 1620, BadgeFitPolicy.Proportional);

            var referenceRatio = (double)CoverBadgeGeometry.ReferenceBadgeWidth / CoverBadgeGeometry.ReferenceBadgeHeight;
            var actualRatio = (double)placement.Width / placement.Height;

            Assert.True(placement.IsEligible);
            Assert.InRange(actualRatio, referenceRatio - 0.01, referenceRatio + 0.01);
        }

        [Fact]
        public void ProportionalPolicyKeepsTheBadgeAnchoredBottomRightAndOnCanvas()
        {
            var placement = CoverBadgeGeometry.Resolve(400, 600, BadgeFitPolicy.Proportional);

            Assert.True(placement.IsEligible);
            Assert.True(placement.X >= 0);
            Assert.True(placement.Y >= 0);
            Assert.True(placement.X + placement.Width <= 400);
            Assert.True(placement.Y + placement.Height <= 600);
        }

        [Fact]
        public void ProportionalPolicyStillUsesNativeSizeForTheReferenceCanvas()
        {
            var placement = CoverBadgeGeometry.Resolve(810, 1080, BadgeFitPolicy.Proportional);

            Assert.True(placement.IsNativeSize);
            Assert.Equal(261, placement.Width);
        }

        [Theory]
        [InlineData(BadgeFitPolicy.Strict)]
        [InlineData(BadgeFitPolicy.Proportional)]
        public void RejectsNonsenseDimensions(BadgeFitPolicy policy)
        {
            Assert.False(CoverBadgeGeometry.Resolve(0, 1080, policy).IsEligible);
            Assert.False(CoverBadgeGeometry.Resolve(810, 0, policy).IsEligible);
            Assert.False(CoverBadgeGeometry.Resolve(-5, -5, policy).IsEligible);
        }

        [Fact]
        public void ProportionalPolicyRejectsACoverTooSmallToBadge()
        {
            // Scaled badge would be taller than the cover itself.
            var placement = CoverBadgeGeometry.Resolve(800, 100, BadgeFitPolicy.Proportional);

            Assert.False(placement.IsEligible);
            Assert.Contains("does not fit", placement.Reason);
        }

        [Fact]
        public void EveryRejectionCarriesAReason()
        {
            foreach (var policy in new[] { BadgeFitPolicy.Strict, BadgeFitPolicy.Proportional })
            {
                foreach (var (w, h) in new[] { (0, 0), (100, 100), (800, 100) })
                {
                    var placement = CoverBadgeGeometry.Resolve(w, h, policy);
                    if (!placement.IsEligible)
                    {
                        Assert.False(string.IsNullOrWhiteSpace(placement.Reason));
                    }
                }
            }
        }
    }
}
