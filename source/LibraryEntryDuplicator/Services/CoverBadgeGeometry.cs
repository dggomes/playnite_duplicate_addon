using LibraryEntryDuplicator.Models;

namespace LibraryEntryDuplicator.Services
{
    /// <summary>
    /// Where the badge goes on a cover, or why it can't.
    /// </summary>
    public class BadgePlacement
    {
        public bool IsEligible { get; set; }

        /// <summary>Human-readable reason when <see cref="IsEligible"/> is false.</summary>
        public string Reason { get; set; }

        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }

        /// <summary>True when the badge is drawn at its native size — no resampling.</summary>
        public bool IsNativeSize { get; set; }
    }

    /// <summary>
    /// Badge placement maths against the reference cover canvas.
    /// </summary>
    /// <remarks>
    /// Pure and unit-tested. The reference numbers come from the validated poster assets:
    /// an 810x1080 cover with a 261x282 badge at (518, 768), which leaves a 31px right margin
    /// and a 30px bottom margin.
    /// </remarks>
    public static class CoverBadgeGeometry
    {
        public const int ReferenceCoverWidth = 810;
        public const int ReferenceCoverHeight = 1080;
        public const int ReferenceBadgeWidth = 261;
        public const int ReferenceBadgeHeight = 282;
        public const int ReferenceBadgeX = 518;
        public const int ReferenceBadgeY = 768;

        public const int ReferenceRightMargin = ReferenceCoverWidth - (ReferenceBadgeX + ReferenceBadgeWidth);
        public const int ReferenceBottomMargin = ReferenceCoverHeight - (ReferenceBadgeY + ReferenceBadgeHeight);

        /// <summary>
        /// Resolves where the badge belongs on a cover of the given size.
        /// </summary>
        /// <remarks>
        /// Under <see cref="BadgeFitPolicy.Strict"/> anything other than the exact reference
        /// canvas is rejected rather than guessed at — covers arrive from arbitrary metadata
        /// providers and silently cropping or stretching one would be worse than skipping it.
        /// <see cref="BadgeFitPolicy.Proportional"/> is the documented opt-in alternative:
        /// scale everything by the cover's width relative to the reference, which preserves
        /// the badge's aspect ratio and its bottom-right anchoring.
        /// </remarks>
        public static BadgePlacement Resolve(int coverWidth, int coverHeight, BadgeFitPolicy policy)
        {
            if (coverWidth <= 0 || coverHeight <= 0)
            {
                return Rejected($"cover has no usable dimensions ({coverWidth}x{coverHeight})");
            }

            var isReference = coverWidth == ReferenceCoverWidth && coverHeight == ReferenceCoverHeight;
            if (isReference)
            {
                return new BadgePlacement
                {
                    IsEligible = true,
                    X = ReferenceBadgeX,
                    Y = ReferenceBadgeY,
                    Width = ReferenceBadgeWidth,
                    Height = ReferenceBadgeHeight,
                    IsNativeSize = true
                };
            }

            if (policy == BadgeFitPolicy.Strict)
            {
                return Rejected(
                    $"cover is {coverWidth}x{coverHeight}, expected " +
                    $"{ReferenceCoverWidth}x{ReferenceCoverHeight} " +
                    "(enable the proportional fit policy to badge other sizes)");
            }

            var scale = (double)coverWidth / ReferenceCoverWidth;
            var width = Round(ReferenceBadgeWidth * scale);
            var height = Round(ReferenceBadgeHeight * scale);
            var rightMargin = Round(ReferenceRightMargin * scale);
            var bottomMargin = Round(ReferenceBottomMargin * scale);

            if (width <= 0 || height <= 0)
            {
                return Rejected($"cover {coverWidth}x{coverHeight} is too small to badge");
            }

            if (width > coverWidth || height > coverHeight)
            {
                return Rejected(
                    $"scaled badge {width}x{height} does not fit cover {coverWidth}x{coverHeight}");
            }

            return new BadgePlacement
            {
                IsEligible = true,
                X = coverWidth - rightMargin - width,
                Y = coverHeight - bottomMargin - height,
                Width = width,
                Height = height,
                IsNativeSize = width == ReferenceBadgeWidth && height == ReferenceBadgeHeight
            };
        }

        private static int Round(double value)
        {
            return (int)System.Math.Round(value, System.MidpointRounding.AwayFromZero);
        }

        private static BadgePlacement Rejected(string reason)
        {
            return new BadgePlacement { IsEligible = false, Reason = reason };
        }
    }
}
